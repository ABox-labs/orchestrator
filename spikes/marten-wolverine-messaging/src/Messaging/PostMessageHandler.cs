using JasperFx.Events;
using Wolverine.Marten;

namespace Messaging;

/// <summary>
/// Wolverine aggregate handler workflow: Wolverine loads the thread, calls Handle,
/// appends the returned event and commits in one transaction.
/// The first message starts the thread, so the thread is not required to exist.
/// </summary>
public static class PostMessageHandler
{
    public static IEvent Handle(PostMessage command, [WriteAggregate(Required = false)] Thread? thread)
    {
        var posted = new MessagePosted(command.MessageId, command.From, command.To, command.Text, command.ReplyTo);

        // Explicit tags: a Marten tag rule adds one value of a tag type only.
        return Event.For(posted).WithTag(Recipient.Of(posted).ToArray<object>());
    }
}
