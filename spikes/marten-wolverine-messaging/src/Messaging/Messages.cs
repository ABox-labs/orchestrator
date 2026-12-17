namespace Messaging;

/// <summary>Command: posts one message to a thread. The thread is the Marten stream id.</summary>
public sealed record PostMessage(
    Guid ThreadId,
    Guid MessageId,
    ActorId From,
    IReadOnlyList<ActorId> To,
    string Text,
    Guid? ReplyTo = null)
{
    public static PostMessage New(ActorId from, Guid threadId, string text, params ActorId[] to) =>
        new(threadId, Guid.NewGuid(), from, to, text);

    /// <summary>Makes a reply to the sender of a message, in the same thread.</summary>
    public static PostMessage Reply(ActorId from, Message message, string text) =>
        new(message.ThreadId, Guid.NewGuid(), from, [message.From], text, message.Id);
}

/// <summary>Event: one message. Marten tags it with a Recipient for each receiver.</summary>
public sealed record MessagePosted(
    Guid Id,
    ActorId From,
    IReadOnlyList<ActorId> To,
    string Text,
    Guid? ReplyTo);

/// <summary>Marten tag for one receiver of a message. Value is the actor key.</summary>
public sealed record Recipient(string Value)
{
    public static Recipient For(ActorId actor) => new(actor.Key);

    /// <summary>
    /// Returns the receivers of a message: each actor in To, but not the sender.
    /// Thus an actor gets no echo of its own message.
    /// </summary>
    public static IEnumerable<Recipient> Of(MessagePosted message) =>
        message.To.Where(actor => actor != message.From).Distinct().Select(For);
}
