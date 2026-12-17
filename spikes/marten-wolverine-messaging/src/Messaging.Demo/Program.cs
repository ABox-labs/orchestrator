using Marten;
using Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Wolverine;

// Set MESSAGING_SPIKE_DB to your PostgreSQL connection string.
var connection = Environment.GetEnvironmentVariable("MESSAGING_SPIKE_DB")
    ?? "Host=localhost;Port=5432;Database=postgres;Username=postgres;Password=postgres";

// Development: Wolverine generates its handler code at start. Production needs 'codegen write'.
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    EnvironmentName = Environments.Development,
});
builder.Logging.SetMinimumLevel(LogLevel.Warning);
builder.AddMessaging(connection);
using var host = builder.Build();
await host.StartAsync();

// Start each run from an empty spike schema.
await host.Services.GetRequiredService<IDocumentStore>().Advanced.ResetAllData();

var user = new UserId("matheus");
var builderAgent = new AgentId("builder");
var reviewer = new AgentId("reviewer");
var bus = host.MessageBus();

// Two threads, a message back and forth in each.
var spike = Guid.NewGuid();
var review = Guid.NewGuid();
await bus.InvokeAsync(PostMessage.New(user, spike, "Please build the messaging spike.", builderAgent));
await bus.InvokeAsync(PostMessage.New(user, review, "Please review the spike when it is ready.", reviewer));
await bus.InvokeAsync(PostMessage.New(builderAgent, spike, "Done. Reviewer, please look.", user, reviewer));

await using var scope = host.Services.CreateAsyncScope();
var views = scope.ServiceProvider.GetRequiredService<MessageViews>();

var done = (await views.Thread(spike))[^1];
await bus.InvokeAsync(PostMessage.Reply(user, done, "Thanks."));

Print("Global view (all threads, append order)", await views.Global());

Console.WriteLine("\n== Threads (last active first)");
foreach (var thread in await views.Threads())
    Console.WriteLine($"thread {Short(thread.Id)}  {thread.MessageCount} messages");

Print($"Thread {Short(spike)}", await views.Thread(spike));
Print("Inbox of user:matheus (no echo of own messages)", await views.Inbox(user));

await host.StopAsync();

static void Print(string title, IEnumerable<Message> messages)
{
    Console.WriteLine($"\n== {title}");
    foreach (var m in messages)
        Console.WriteLine(
            $"#{m.Position} thread {Short(m.ThreadId)}  {m.From} -> [{string.Join(", ", m.To)}]  " +
            $"id {Short(m.Id)}  reply to {(m.ReplyTo is { } r ? Short(r) : "-")}  \"{m.Text}\"");
}

static string Short(Guid id) => id.ToString()[..8];
