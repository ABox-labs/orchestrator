using JasperFx.Events;
using JasperFx.Events.Tags;
using Marten;
using Marten.Events;

namespace Messaging;

/// <summary>Read side. Each view uses one native Marten read.</summary>
public sealed class MessageViews(IQuerySession session)
{
    /// <summary>Returns all messages of all threads, in global append order.</summary>
    public async Task<IReadOnlyList<Message>> Global()
    {
        var events = await session.Events.QueryAllRawEvents()
            .Where(e => e.EventTypesAre(typeof(MessagePosted)))
            .OrderBy(e => e.Sequence)
            .ToListAsync();
        return Messages(events);
    }

    /// <summary>Returns the threads, last active first, from the inline projection.</summary>
    public Task<IReadOnlyList<Thread>> Threads() =>
        session.Query<Thread>().OrderByDescending(t => t.LastAt).ToListAsync();

    /// <summary>Returns the messages of one thread, from its stream.</summary>
    public async Task<IReadOnlyList<Message>> Thread(Guid threadId) =>
        Messages(await session.Events.FetchStreamAsync(threadId));

    /// <summary>Returns the messages tagged to the actor. The tags never include the sender.</summary>
    public async Task<IReadOnlyList<Message>> Inbox(ActorId actor) =>
        Messages(await session.Events.QueryByTagsAsync(
            new EventTagQuery().Or<MessagePosted, Recipient>(Recipient.For(actor))));

    private static IReadOnlyList<Message> Messages(IEnumerable<IEvent> events) =>
        events.OfType<IEvent<MessagePosted>>().Select(Message.Of).ToList();
}
