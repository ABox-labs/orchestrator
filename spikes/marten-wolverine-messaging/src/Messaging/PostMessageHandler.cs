using JasperFx.Events;
using Marten.Events;
using Wolverine.Marten;

namespace Messaging;

/// <summary>
/// Wolverine aggregate handler workflow: Wolverine loads the thread stream, calls Handle,
/// then saves the new event in the same transaction. The first message starts the thread,
/// so the stream is not required to exist.
/// From (user name) and Cause (causation id) come from the Wolverine envelope without code here.
/// </summary>
public static class PostMessageHandler
{
    public static void Handle(PostMessage command, [WriteAggregate(nameof(PostMessage.ThreadId), Required = false)] IEventStream<MessageThread> thread)
    {
        var posted = Event.For(new MessagePosted(command.Text));
        posted.Id = command.MessageId;
        foreach (var to in command.To) posted.AddTag(Recipient.For(to));

        thread.AppendOne(posted);
    }
}
