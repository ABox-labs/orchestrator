using JasperFx.Events;

namespace MessagingSpike;

// The one event. A thread is one Marten stream of these
public record MessagePosted(string From, string[] To, string Text, Guid? ReplyTo);

// Marten tag for one receiver of a message
public record Recipient(string Value);

// The thread aggregate. Marten keeps it as an inline snapshot, so it is also the thread list.
// Marten sets Id (the stream id) and Version (the number of messages) itself
public class MessageThread
{
    public Guid Id { get; set; }
    public int Version { get; set; }
    public DateTimeOffset LastAt { get; set; }

    public void Apply(IEvent<MessagePosted> e) => LastAt = e.Timestamp;
}
