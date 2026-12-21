# MessagingSpike

Actors send messages to each other in threads, over HTTP, on Wolverine and Marten. Each message is one `MessagePosted` event on the thread stream. Four GET endpoints show all messages, the thread list, one thread and the inbox of one actor.

The spike follows the [Critter Stack sample standard](https://github.com/JasperFx/CritterStackSamples/blob/main/SAMPLE-STANDARD.md) and has the shape of its [IncidentService](https://github.com/JasperFx/CritterStackSamples/tree/main/IncidentService) sample. It has no templates, no blocks, no validation and no scalability work.

## Packages

| Package | Version |
|---|---|
| WolverineFx.Http.Marten (brings Wolverine, Marten) | 7.1.1 |
| WolverineFx.RuntimeCompilation | 7.1.1 |
| Alba, NUnit (tests) | 9.0.0, 4.3.2 |

Versions are in [Directory.Build.props](Directory.Build.props).

## Running it

The connection string is `ConnectionStrings:postgres` in [appsettings.json](MessagingSpike/appsettings.json). The application makes the `messaging_spike` database and its tables at start.

1. Start PostgreSQL in an admin PowerShell: `Start-Service postgresql-x64-18`.
2. Set the password. The 1Password field name can be different:

   ```powershell
   $env:ConnectionStrings__postgres = "Host=localhost;Port=5432;Database=messaging_spike;Username=postgres;Password=$(op read 'op://agent/POSTGRES_PASSWORD/password')"
   ```

3. Start the application: `dotnet run --project MessagingSpike`. It listens on `http://localhost:5180`.

```bash
# Post a message. The first message starts the thread: 204
curl -X POST http://localhost:5180/api/threads/11111111-1111-1111-1111-111111111111/messages \
  -H 'content-type: application/json' \
  -d '{"from":"matheus","to":["builder"],"text":"Please build the spike."}'

# Reply: replyTo is the id of the answered message
curl -X POST http://localhost:5180/api/threads/11111111-1111-1111-1111-111111111111/messages \
  -H 'content-type: application/json' \
  -d '{"from":"builder","to":["matheus"],"text":"Done.","replyTo":"<id>"}'

curl http://localhost:5180/api/messages                 # all messages, append order
curl http://localhost:5180/api/threads                  # thread list
curl http://localhost:5180/api/threads/<id>/messages    # one thread
curl http://localhost:5180/api/inbox/matheus            # inbox of one actor
```

## Testing it

Run `dotnet test MessagingSpike.slnx` in this folder, with `ConnectionStrings__postgres` set as in step 2. The 4 tests use the real `Program.cs` through Alba:

- A unit test of the pure `PostMessageEndpoint.Post`: the sender gets no `Recipient` tag.
- A reply points to the message that it answers.
- The views show all messages, each thread and the thread list.
- The inbox has no echo of the actor's own messages.

## Walkthrough

| File | Shows |
|---|---|
| [Program.cs](MessagingSpike/Program.cs) | Marten, Wolverine and Wolverine.HTTP configuration |
| [MessageThread.cs](MessagingSpike/MessageThread.cs) | The event, the tag type and the thread aggregate |
| [PostMessage.cs](MessagingSpike/PostMessage.cs) | The command and its aggregate endpoint |
| [GetMessages.cs](MessagingSpike/GetMessages.cs) | The four read endpoints |

## Message map

| Field | Storage |
|---|---|
| Thread | Stream id, from the route |
| From, To, Text, ReplyTo | Event body. Actors are plain names |
| Receivers | `Recipient` tags: each `To` actor, not the sender |
| Id, Position, At | Marten event id, `seq_id`, `timestamp` |
| Message count | `MessageThread.Version`, set by Marten |

Wolverine and Marten keep their own metadata (`user_name`, `causation_id`). The spike does not put domain data in these columns.

## Findings

- A Marten tag rule (`TagWith`, `TagEventsBy`) adds one value of a tag type only. A message with many receivers needs explicit `WithTag` calls. Thus the endpoint returns an `IEvent` with its tags.
- `[WriteAggregate(Required = false)]` lets the first message start the thread. Thus one endpoint does the two jobs.
- `MessageThread` has no `Create` and no counter. Marten sets `Id` and `Version` (the number of messages) on the inline snapshot.
- A GET response wraps the event body: `{ id, threadId, position, at, body }`.
- The aggregate is `MessageThread`, not `Thread`, because `Thread` clashes with `System.Threading.Thread` in `Program.cs`.
- The samples use xUnit. This spike uses NUnit, because the repository stack is NUnit.

## Open questions

- Inbox as a live push: an async projection or a Marten subscription can send each message to its receivers, for example through the Wolverine SignalR transport of the WolverineChat sample.
