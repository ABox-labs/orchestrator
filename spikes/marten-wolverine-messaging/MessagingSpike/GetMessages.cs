using JasperFx.Events;
using JasperFx.Events.Tags;
using Marten;
using Marten.Events;
using Wolverine.Http;

namespace MessagingSpike;

// A message as the views show it: the event body and its place in the store
public record Message(Guid Id, Guid ThreadId, long Position, DateTimeOffset At, ActorId From, IReadOnlyList<ActorId> To, string Text, Guid? ReplyTo)
{
    public static IReadOnlyList<Message> Of(IEnumerable<IEvent> events) => events
        .OfType<IEvent<MessagePosted>>()
        .Select(e => new Message(e.Id, e.StreamId, e.Sequence, e.Timestamp, e.Data.From, e.Data.To, e.Data.Text, e.Data.ReplyTo))
        .ToList();
}

public static class GetMessagesEndpoints
{
    // All messages of all threads, in global append order
    [WolverineGet("/api/messages")]
    public static async Task<IReadOnlyList<Message>> GetAll(IQuerySession session) =>
        Message.Of(await session.Events.QueryAllRawEvents()
            .Where(e => e.EventTypesAre(typeof(MessagePosted)))
            .OrderBy(e => e.Sequence)
            .ToListAsync());

    // The threads, last active first, from the inline snapshot
    [WolverineGet("/api/threads")]
    public static Task<IReadOnlyList<MessageThread>> GetThreads(IQuerySession session) =>
        session.Query<MessageThread>().OrderByDescending(t => t.LastAt).ToListAsync();

    // The messages of one thread, from its stream
    [WolverineGet("/api/threads/{threadId:guid}/messages")]
    public static async Task<IReadOnlyList<Message>> GetThread(Guid threadId, IQuerySession session) =>
        Message.Of(await session.Events.FetchStreamAsync(threadId));

    // The messages tagged to one actor, for example /api/inbox/user:matheus
    [WolverineGet("/api/inbox/{actor}")]
    public static async Task<IReadOnlyList<Message>> GetInbox(string actor, IQuerySession session) =>
        Message.Of(await session.Events.QueryByTagsAsync(
            new EventTagQuery().Or<MessagePosted, Recipient>(new Recipient(ActorId.Parse(actor).Key))));
}
