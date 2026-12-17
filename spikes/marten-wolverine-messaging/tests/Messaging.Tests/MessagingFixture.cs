using Marten;
using Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Messaging.Tests;

/// <summary>Starts one host for all tests. Set MESSAGING_SPIKE_DB to use another PostgreSQL.</summary>
[SetUpFixture]
public sealed class MessagingFixture
{
    private const string DefaultConnection = "Host=localhost;Port=5432;Database=postgres;Username=postgres;Password=postgres";

    public static IHost Host { get; private set; } = null!;

    [OneTimeSetUp]
    public async Task Start()
    {
        var connection = Environment.GetEnvironmentVariable("MESSAGING_SPIKE_DB") ?? DefaultConnection;
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder();
        builder.AddMessaging(connection);
        Host = builder.Build();
        await Host.StartAsync();
    }

    [OneTimeTearDown]
    public async Task Stop()
    {
        await Host.StopAsync();
        Host.Dispose();
    }

    public static Task Clean() =>
        Host.Services.GetRequiredService<IDocumentStore>().Advanced.Clean.DeleteAllEventDataAsync();
}
