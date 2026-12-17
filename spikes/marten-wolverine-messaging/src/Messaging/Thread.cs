using JasperFx.Events;

namespace Messaging;

/// <summary>
/// The thread aggregate, and the thread list view. Marten updates it inline,
/// in the same transaction as the event.
/// </summary>
public sealed record Thread(Guid Id, int MessageCount, DateTimeOffset LastAt)
{
    public static Thread Create(IEvent<MessagePosted> e) => new(e.StreamId, 1, e.Timestamp);

    public Thread Apply(IEvent<MessagePosted> e) => this with { MessageCount = MessageCount + 1, LastAt = e.Timestamp };
}
