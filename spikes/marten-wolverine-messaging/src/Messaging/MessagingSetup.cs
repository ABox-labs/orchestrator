using JasperFx.CodeGeneration;
using JasperFx.Events;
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

                // The envelope is native event metadata.
                opts.Events.MetadataConfig.UserNameEnabled = true;     // From
                opts.Events.MetadataConfig.CausationIdEnabled = true;  // Cause
                opts.Events.RegisterTagType<Recipient>("recipient");   // To

                // Rich append gives each event its global position before the inline projection runs.
                opts.Events.AppendMode = EventAppendMode.Rich;

                opts.Projections.Snapshot<MessageThread>(SnapshotLifecycle.Inline);
            })
            .IntegrateWithWolverine()
            .UseLightweightSessions();

        builder.Services.AddSingleton<Messenger>();
        builder.Services.AddScoped<MessageViews>();

        builder.UseWolverine(opts =>
        {
            opts.Durability.Mode = DurabilityMode.Solo;
            opts.CodeGeneration.TypeLoadMode = TypeLoadMode.Dynamic; // Spike: compile handlers at start, no codegen step.
            opts.ApplicationAssembly = typeof(PostMessageHandler).Assembly;
        });

        return builder;
    }
}
