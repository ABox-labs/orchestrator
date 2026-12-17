using JasperFx.Events;

namespace Messaging;

/// <summary>
/// The "grouped by thread" view. Marten keeps it up to date inline, in the same
/// transaction as the event. Wolverine also uses it as the aggregate of the thread stream.
/// </summary>
public sealed record MessageThread(Guid Id, IReadOnlyList<Message> Messages)
{
    public static MessageThread Create(IEvent<MessagePosted> e) => new(e.StreamId, [Message.Of(e)]);

    public MessageThread Apply(IEvent<MessagePosted> e) => this with { Messages = [.. Messages, Message.Of(e)] };
}
