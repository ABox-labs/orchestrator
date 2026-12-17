using JasperFx.Events;

namespace Messaging;

/// <summary>Read model of one message: the event body and its stream position.</summary>
public sealed record Message(
    Guid Id,
    Guid ThreadId,
    long Position,
    DateTimeOffset At,
    ActorId From,
    IReadOnlyList<ActorId> To,
    string Text,
    Guid? ReplyTo)
{
    public static Message Of(IEvent<MessagePosted> e) =>
        new(e.Data.Id, e.StreamId, e.Sequence, e.Timestamp, e.Data.From, e.Data.To, e.Data.Text, e.Data.ReplyTo);
}
