namespace Messaging;

/// <summary>Command: post one message to a thread. The thread is the Marten stream id.</summary>
public sealed record PostMessage(Guid ThreadId, Guid MessageId, string Text, IReadOnlyList<ActorId> To);

/// <summary>Event: the body only. From, To and Cause are envelope data in the event metadata.</summary>
public sealed record MessagePosted(string Text);

/// <summary>Marten tag for one recipient. Value is the actor key.</summary>
public sealed record Recipient(string Value)
{
    public static Recipient For(ActorId actor) => new(actor.Key);
}
