using JasperFx.Events;

namespace MessagingSpike;

// The one event. A thread is one Marten stream of these
public record MessagePosted(ActorId From, IReadOnlyList<ActorId> To, string Text, Guid? ReplyTo);

// Marten tag for one receiver of a message. The value is the actor key
public record Recipient(string Value);

// The thread aggregate. Marten keeps it as an inline snapshot, so it is also the thread list
public record MessageThread(Guid Id, int MessageCount, DateTimeOffset LastAt)
{
    public static MessageThread Create(IEvent<MessagePosted> e) => new(e.StreamId, 1, e.Timestamp);

    public MessageThread Apply(IEvent<MessagePosted> e) => this with { MessageCount = MessageCount + 1, LastAt = e.Timestamp };
}
