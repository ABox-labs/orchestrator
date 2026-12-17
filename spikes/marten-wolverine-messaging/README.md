# Spike: messaging on Marten and Wolverine

Actors send messages to each other in threads. Each message is one `MessagePosted` event on the thread stream, and the event body holds the full message. Four read views show the messages, and each view uses one native Marten read.

This spike is separate from the main code. It has no templates, no blocks, no validation and no scalability work.

## Flow: one message

```mermaid
flowchart LR
    B[IMessageBus] -->|InvokeAsync| H[PostMessageHandler]
    H -->|returns event| E[(mt_events)]
    E -->|inline| T[Thread doc]
    E -->|stream, raw query| G[Thread and global views]
    E -->|tag query| I[Inbox view]
```

1. The caller makes a command with `PostMessage.New` or `PostMessage.Reply`, and sends it with `IMessageBus.InvokeAsync`.
2. Wolverine runs the aggregate handler workflow (`[WriteAggregate]`) on the `Thread` stream.
3. The handler returns one `MessagePosted` event with one `Recipient` tag for each receiver.
4. Wolverine appends the event. Marten writes the event, its tags and the `Thread` document in one transaction.

## Message

```csharp
public sealed record MessagePosted(Guid Id, ActorId From, IReadOnlyList<ActorId> To, string Text, Guid? ReplyTo);
```

| Field | Storage | Use |
|---|---|---|
| Thread | stream id | `PostMessage.ThreadId`, Wolverine naming rule |
| From, To, Text | event body | The message |
| ReplyTo | event body | Id of the answered message |
| Receivers | `mt_event_tag_recipient` | Each `To` actor, but not the sender |
| Position, At | `seq_id`, `timestamp` | Marten |

Wolverine and Marten keep their own metadata: `user_name` is the authenticated user, and `causation_id` is the parent Wolverine envelope. The spike does not put domain data in these columns.

## Actors

`ActorId` is an abstract record. `UserId`, `AgentId` and `ScriptId` inherit it. The key form is `kind:name`, for example `agent:builder`. `ActorId.Parse` uses a lookup dictionary of kinds, and a JSON converter stores an actor as its key.

## Views

| View | Method | Marten read |
|---|---|---|
| Global | `MessageViews.Global()` | `QueryAllRawEvents` with `EventTypesAre` |
| Thread list | `MessageViews.Threads()` | Inline snapshot `Thread` |
| One thread | `MessageViews.Thread(id)` | `FetchStreamAsync` |
| Inbox | `MessageViews.Inbox(actor)` | `QueryByTagsAsync` with `EventTagQuery` |

The `Recipient` tags never include the sender. Thus the inbox tag query gives no echo of the actor's own messages, also when the sender is in `To`.

Demo output (ids cut to 8 characters):

```text
== Global view (all threads, append order)
#1 thread 5e88867a  user:matheus -> [agent:builder]  id 995bcb23  reply to -  "Please build the messaging spike."
#2 thread 8f853c7d  user:matheus -> [agent:reviewer]  id 9e4a01b3  reply to -  "Please review the spike when it is ready."
#3 thread 5e88867a  agent:builder -> [user:matheus, agent:reviewer]  id f396d92c  reply to -  "Done. Reviewer, please look."
#4 thread 5e88867a  user:matheus -> [agent:builder]  id f9317bbb  reply to f396d92c  "Thanks."

== Threads (last active first)
thread 5e88867a  3 messages
thread 8f853c7d  1 messages

== Inbox of user:matheus (no echo of own messages)
#3 thread 5e88867a  agent:builder -> [user:matheus, agent:reviewer]  id f396d92c  reply to -  "Done. Reviewer, please look."
```

## Files

| File | Contains |
|---|---|
| `Actors.cs` | `ActorId` records and their JSON converter |
| `Messages.cs` | `PostMessage`, `MessagePosted`, `Recipient` tag |
| `PostMessageHandler.cs` | The Wolverine aggregate handler |
| `Thread.cs` | The thread aggregate and thread list view |
| `Message.cs` | The message read model, built from `IEvent` |
| `MessageViews.cs` | Global, thread list, thread and inbox reads |
| `MessagingSetup.cs` | Marten and Wolverine configuration |

## Run it

The spike uses the schema `messaging_spike` in the database of the connection string. The demo and the tests delete all data in this schema.

1. Start PostgreSQL in an admin PowerShell: `Start-Service postgresql-x64-18`.
2. Set the connection string. The 1Password field name can be different:

   ```powershell
   $env:MESSAGING_SPIKE_DB = "Host=localhost;Port=5432;Database=postgres;Username=postgres;Password=$(op read 'op://agent/POSTGRES_PASSWORD/password')"
   ```

3. Run the tests: `dotnet test` in `spikes/marten-wolverine-messaging`.
4. Run the demo: `dotnet run --project src/Messaging.Demo`.

If `MESSAGING_SPIKE_DB` is not set, the spike uses the password `postgres`.

## Findings

- Versions: Marten 10.1, Wolverine 7.1.1, .NET 10.
- The first message starts the thread. The handler uses `[WriteAggregate(Required = false)]`.
- A Marten tag rule (`TagWith`, `TagEventsBy`) adds one value of a tag type only. A message with many receivers needs explicit `WithTag` calls. Thus the handler returns an `IEvent` with its tags, and Wolverine appends it as it is.
- Read queries return tags only with `includeTags: true` or `EventQuery.IncludeTags`. The views do not need tags, because the body has `To`.
- Wolverine 7 generates handler code at runtime only in the Development profile, with `WolverineFx.RuntimeCompilation`. The demo runs as Development. The tests get this mode from the test framework.
- The tests use `InvokeMessageAndWaitAsync` (Wolverine tracking), which waits for all work that a command causes.

## Non-goals

- No domain data in `user_name` or `causation_id`. Reason: Wolverine owns these values.
- No DCB boundary (`[BoundaryModel]`, `FetchForWritingByTags`, `AggregateByTagsAsync`). Reason: one message touches one thread stream only.
- No pre-generated code (`codegen write`). Reason: a spike runs in Development only.

## Open questions

- Inbox as a live subscription: an async projection or a Marten subscription can push each message to its receivers. This spike reads the inbox with a query.
- Thread id as a tag (`AsStreamIdentity`): useful if a later view groups threads across streams.
