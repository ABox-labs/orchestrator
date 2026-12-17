# Spike: messaging on Marten and Wolverine

Actors send messages to each other in threads. The message body is one event, and the envelope (From, To, Cause) is native Marten event metadata. Three read views show the messages: global, one thread, and the inbox of one actor.

This spike is separate from the main code. It has no templates, no blocks, no validation and no scalability work.

## Flow: one message

```mermaid
flowchart LR
    S[Messenger] -->|InvokeAsync| W[PostMessageHandler]
    W -->|appends| E[(mt_events)]
    E -->|inline| T[MessageThread doc]
    E -->|query| G[Global view]
    E -->|tag query| I[Inbox view]
```

1. `Messenger` sets the Wolverine user name and causation id, then calls `InvokeAsync(PostMessage)`.
2. Wolverine runs the aggregate handler workflow (`[WriteAggregate]`) on the thread stream.
3. The handler appends one `MessagePosted` event, with one `Recipient` tag for each recipient.
4. Marten writes the event, its metadata, its tags and the `MessageThread` document in one transaction.

## Envelope map

| Envelope | Marten storage | Source |
|---|---|---|
| Thread | stream id | `PostMessage.ThreadId` |
| Id | event id | `PostMessage.MessageId` |
| From | `user_name` column | Wolverine `IMessageContext.UserName` |
| To | `mt_event_tag_recipient` rows | `PostMessage.To` |
| Cause | `causation_id` column | `DeliveryOptions.CausationId` |
| At, Position | `timestamp`, `seq_id` | Marten |

Wolverine copies the user name and the causation id into the Marten session. The spike has no own code for this copy.

```csharp
context.UserName = from.Key;
await context.InvokeAsync(command, new DeliveryOptions { CausationId = cause?.ToString() });
```

## Actors

`ActorId` is an abstract record. `UserId`, `AgentId` and `ScriptId` inherit it. The key form is `kind:name`, for example `agent:builder`. `ActorId.Parse` uses a lookup dictionary of kinds.

## Views

| View | Method | Marten feature |
|---|---|---|
| Global | `MessageViews.Global()` | `QueryEventsAsync`, all streams |
| Thread | `MessageViews.Thread(id)` | Inline snapshot projection |
| Inbox | `MessageViews.Inbox(actor)` | `QueryEventsAsync` with a tag filter |

The inbox excludes the messages that the actor sent. Thus an actor gets no echo of its own message, also when it is one of the recipients.

Demo output (ids cut to 8 characters):

```text
== Global view (all threads, append order)
#1 thread b70ed108  user:matheus -> [agent:builder]  cause 08df5bd6  id 6f251531  "Please build the messaging spike."
#2 thread defe5abb  user:matheus -> [agent:reviewer]  cause 08df5bd6  id 945ce8a3  "Please review the spike when it is ready."
#3 thread b70ed108  agent:builder -> [user:matheus, agent:reviewer]  cause 08df5bd6  id f352c97b  "Done. Reviewer, please look."
#4 thread b70ed108  user:matheus -> [agent:builder]  cause f352c97b  id 4d919b74  "Thanks."

== Inbox of user:matheus (no echo of own messages)
#3 thread b70ed108  agent:builder -> [user:matheus, agent:reviewer]  cause 08df5bd6  id f352c97b  "Done. Reviewer, please look."
```

## Files

| File | Contains |
|---|---|
| `Actors.cs` | `ActorId` records and their JSON converter |
| `Messages.cs` | `PostMessage`, `MessagePosted`, `Recipient` tag |
| `PostMessageHandler.cs` | The Wolverine aggregate handler |
| `Messenger.cs` | `Send` and `Reply` |
| `Message.cs` | The message read model, built from `IEvent` |
| `MessageThread.cs` | The thread projection and stream aggregate |
| `MessageViews.cs` | Global, thread and inbox queries |
| `MessagingSetup.cs` | Marten and Wolverine configuration |

## Run it

The spike uses the schema `messaging_spike` in the database of the connection string. The demo and the tests delete all events in this schema.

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
- Inline projections get the event tags. Thus the thread view has the recipients without one more query.
- Read queries return tags only with `IncludeTags = true`.
- The inline projection gets the global position only with `EventAppendMode.Rich`. The default quick append gives 0.
- Wolverine 7 needs `WolverineFx.RuntimeCompilation` for runtime code generation. A console host also needs `TypeLoadMode.Dynamic`, or a `codegen write` step.

## Open questions

- Cause of a message that is not a reply: Wolverine sets it to the id of the command envelope. Keep this, or keep a cause only for replies?
- Inbox as a live subscription: a Marten subscription in the async daemon can push to each actor. This spike reads the inbox with a query.
- To in the event body or only in tags: with tags only, a reader must ask for tags (`IncludeTags`).
