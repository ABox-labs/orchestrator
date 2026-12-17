using Marten;
using Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

// Set MESSAGING_SPIKE_DB to your PostgreSQL connection string.
var connection = Environment.GetEnvironmentVariable("MESSAGING_SPIKE_DB")
    ?? "Host=localhost;Port=5432;Database=postgres;Username=postgres;Password=postgres";

var builder = Host.CreateApplicationBuilder(args);
builder.Logging.SetMinimumLevel(LogLevel.Warning);
builder.AddMessaging(connection);
using var host = builder.Build();
await host.StartAsync();

var user = new UserId("matheus");
var builderAgent = new AgentId("builder");
var reviewer = new AgentId("reviewer");
var messenger = host.Services.GetRequiredService<Messenger>();

// Start each run from an empty spike schema.
await host.Services.GetRequiredService<IDocumentStore>().Advanced.Clean.DeleteAllEventDataAsync();

// Two threads, a message back and forth in each.
var spike = Guid.NewGuid();
var review = Guid.NewGuid();
await messenger.Send(user, spike, "Please build the messaging spike.", builderAgent);
await messenger.Send(user, review, "Please review the spike when it is ready.", reviewer);
await messenger.Send(builderAgent, spike, "Done. Reviewer, please look.", user, reviewer);

await using var scope = host.Services.CreateAsyncScope();
var views = scope.ServiceProvider.GetRequiredService<MessageViews>();

var spikeThread = (await views.Thread(spike))!;
await messenger.Reply(user, spikeThread.Messages[^1], "Thanks.");

Print("Global view (all threads, append order)", await views.Global());
Print($"Thread view {spike}", (await views.Thread(spike))!.Messages);
Print($"Thread view {review}", (await views.Thread(review))!.Messages);
Print("Inbox of user:matheus (no echo of own messages)", await views.Inbox(user));

await host.StopAsync();

static void Print(string title, IEnumerable<Message> messages)
{
    Console.WriteLine($"\n== {title}");
    foreach (var m in messages)
        Console.WriteLine(
            $"#{m.Position} thread {m.ThreadId.ToString()[..8]}  {m.From} -> [{string.Join(", ", m.To)}]  " +
            $"cause {m.Cause?.ToString()[..8] ?? "-"}  id {m.Id.ToString()[..8]}  \"{m.Text}\"");
}
