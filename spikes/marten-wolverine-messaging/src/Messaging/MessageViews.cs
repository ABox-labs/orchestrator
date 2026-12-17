using JasperFx.Events;
using Marten;

namespace Messaging;

/// <summary>Read side: the global view, one thread, and the inbox of one actor.</summary>
public sealed class MessageViews(IQuerySession session)
{
    /// <summary>Returns all messages of all threads, in global append order.</summary>
    public Task<IReadOnlyList<Message>> Global() => Query(new EventQuery());

    /// <summary>Returns one thread, from the inline projection.</summary>
    public Task<MessageThread?> Thread(Guid threadId) => session.LoadAsync<MessageThread>(threadId);

    /// <summary>
    /// Returns the messages tagged to the actor. It excludes the messages that the actor sent
    /// (no self-echo), also when the sender is one of the recipients.
    /// </summary>
    public async Task<IReadOnlyList<Message>> Inbox(ActorId actor)
    {
        var messages = await Query(new EventQuery { TagValues = new() { ["recipient"] = actor.Key } });
        return messages.Where(m => m.From != actor).ToList();
    }

    private async Task<IReadOnlyList<Message>> Query(EventQuery query)
    {
        query.EventTypeName = "message_posted";
        query.PageSize = 1000;
        query.IncludeTags = true;
        var page = await ((IReadOnlyEventStore)session.Events).QueryEventsAsync(query);
        return page.Events.OfType<IEvent<MessagePosted>>().Select(Message.Of).ToList();
    }
}
