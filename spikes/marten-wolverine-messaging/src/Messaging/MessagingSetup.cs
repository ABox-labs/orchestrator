using JasperFx.Events.Projections;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Wolverine;
using Wolverine.Marten;

namespace Messaging;

public static class MessagingSetup
{
    public const string Schema = "messaging_spike";

    public static IHostApplicationBuilder AddMessaging(this IHostApplicationBuilder builder, string connectionString)
    {
        builder.Services.AddMarten(opts =>
            {
                opts.Connection(connectionString);
                opts.DatabaseSchemaName = Schema;

                opts.Events.RegisterTagType<Recipient>("recipient");

                opts.Projections.Snapshot<Thread>(SnapshotLifecycle.Inline);
            })
            .IntegrateWithWolverine()
            .UseLightweightSessions();

        builder.Services.AddScoped<MessageViews>();

        builder.UseWolverine(opts => opts.ApplicationAssembly = typeof(PostMessageHandler).Assembly);

        return builder;
    }
}
