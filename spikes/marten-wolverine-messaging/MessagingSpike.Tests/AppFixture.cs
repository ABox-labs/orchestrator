using Alba;
using JasperFx.CommandLine;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace MessagingSpike.Tests;

// One application for all tests, from the real Program.cs
[SetUpFixture]
public class AppFixture
{
    public static IAlbaHost Host { get; private set; } = null!;

    [OneTimeSetUp]
    public async Task Start()
    {
        // Program ends with RunJasperFxCommands(), so tell JasperFx to start the host
        JasperFxEnvironment.AutoStartHost = true;

        Host = await AlbaHost.For<Program>(x => x.ConfigureServices(services =>
        {
            services.RunWolverineInSoloMode();

            // The test project is the entry assembly. Wolverine must scan the application instead
            services.ConfigureWolverine(opts => opts.ApplicationAssembly = typeof(Program).Assembly);
        }));
    }

    [OneTimeTearDown]
    public async Task Stop() => await Host.DisposeAsync();
}
