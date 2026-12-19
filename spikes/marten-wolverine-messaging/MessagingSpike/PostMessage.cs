using JasperFx.Events;
using Wolverine.Http;
using Wolverine.Marten;

namespace MessagingSpike;

// From and To are actor names, for example "matheus" or "builder"
public record PostMessage(string From, string[] To, string Text, Guid? ReplyTo = null);

public static class PostMessageEndpoint
{
    // The aggregate handler workflow: Wolverine loads the thread, appends the returned event
    // and commits. The first message starts the thread, so the thread is not required
    [EmptyResponse]
    [WolverinePost("/api/threads/{threadId:guid}/messages")]
    public static IEvent Post(PostMessage command, [WriteAggregate("threadId", Required = false)] MessageThread? thread)
    {
        var (from, to, text, replyTo) = command;

        // A tag for each receiver, but not for the sender: an inbox has no echo of its own messages.
        // Explicit tags, because a Marten tag rule adds one value of a tag type only
        var receivers = to.Where(actor => actor != from).Distinct().Select(actor => new Recipient(actor));

        return Event.For(new MessagePosted(from, to, text, replyTo)).WithTag(receivers.ToArray<object>());
    }
}
