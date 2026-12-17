using JasperFx.Events;

namespace Messaging;

/// <summary>Read model of one message: the body and its envelope, read from the event metadata.</summary>
public sealed record Message(
    Guid Id,
    Guid ThreadId,
    long Position,
    ActorId From,
    IReadOnlyList<ActorId> To,
    Guid? Cause,
    DateTimeOffset At,
    string Text)
{
    public static Message Of(IEvent<MessagePosted> e) => new(
        e.Id,
        e.StreamId,
        e.Sequence,
        ActorId.Parse(e.UserName!),
        RecipientsOf(e),
        Guid.TryParse(e.CausationId, out var cause) ? cause : null,
        e.Timestamp,
        e.Data.Text);

    private static IReadOnlyList<ActorId> RecipientsOf(IEvent e) =>
        (e.Tags ?? [])
            .Select(tag => tag.Value)
            .OfType<Recipient>()
            .Select(recipient => ActorId.Parse(recipient.Value))
            .ToList();
}
