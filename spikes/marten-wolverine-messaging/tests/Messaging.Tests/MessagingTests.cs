using Microsoft.Extensions.DependencyInjection;
using Wolverine.Tracking;

namespace Messaging.Tests;

public sealed class MessagingTests
{
    private static readonly UserId Matheus = new("matheus");
    private static readonly AgentId Builder = new("builder");
    private static readonly AgentId Reviewer = new("reviewer");

    [SetUp]
    public Task Clean() => MessagingFixture.Clean();

    [Test]
    public async Task A_reply_points_to_the_message_it_answers()
    {
        var threadId = Guid.NewGuid();
        await Post(PostMessage.New(Matheus, threadId, "Can you build the spike?", Builder));
        var question = (await Views(v => v.Thread(threadId))).Single();

        await Post(PostMessage.Reply(Builder, question, "Yes, it is done."));

        var answer = (await Views(v => v.Thread(threadId)))[1];
        Assert.Multiple(() =>
        {
            Assert.That(question.From, Is.EqualTo(Matheus));
            Assert.That(question.To, Is.EqualTo(new ActorId[] { Builder }));
            Assert.That(question.ReplyTo, Is.Null);

            Assert.That(answer.ThreadId, Is.EqualTo(threadId));
            Assert.That(answer.From, Is.EqualTo(Builder));
            Assert.That(answer.To, Is.EqualTo(new ActorId[] { Matheus }));
            Assert.That(answer.ReplyTo, Is.EqualTo(question.Id));
        });
    }

    [Test]
    public async Task The_global_view_has_all_threads_in_append_order()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        await Post(PostMessage.New(Matheus, first, "one", Builder));
        await Post(PostMessage.New(Matheus, second, "two", Reviewer));
        await Post(PostMessage.New(Builder, first, "three", Matheus));

        var global = await Views(v => v.Global());

        Assert.That(global.Select(m => m.Text), Is.EqualTo(new[] { "one", "two", "three" }));
        Assert.That(global.Select(m => m.ThreadId), Is.EqualTo(new[] { first, second, first }));
    }

    [Test]
    public async Task The_thread_views_group_messages_by_thread()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        await Post(PostMessage.New(Matheus, first, "one", Builder));
        await Post(PostMessage.New(Matheus, second, "two", Reviewer));
        await Post(PostMessage.New(Builder, first, "three", Matheus));

        var threads = await Views(v => v.Threads());
        var firstThread = await Views(v => v.Thread(first));

        Assert.That(threads.Select(t => (t.Id, t.MessageCount)), Is.EqualTo(new[] { (first, 2), (second, 1) }));
        Assert.That(firstThread.Select(m => m.Text), Is.EqualTo(new[] { "one", "three" }));
    }

    [Test]
    public async Task The_inbox_has_no_echo_of_own_messages()
    {
        var threadId = Guid.NewGuid();
        await Post(PostMessage.New(Matheus, threadId, "to all", Matheus, Builder, Reviewer));
        await Post(PostMessage.New(Builder, threadId, "to matheus", Matheus));

        var matheus = await Views(v => v.Inbox(Matheus));
        var builder = await Views(v => v.Inbox(Builder));
        var reviewer = await Views(v => v.Inbox(Reviewer));

        Assert.That(matheus.Select(m => m.Text), Is.EqualTo(new[] { "to matheus" }));
        Assert.That(builder.Select(m => m.Text), Is.EqualTo(new[] { "to all" }));
        Assert.That(reviewer.Select(m => m.Text), Is.EqualTo(new[] { "to all" }));
        Assert.That(builder[0].To, Is.EqualTo(new ActorId[] { Matheus, Builder, Reviewer }));
    }

    /// <summary>Sends the command and waits until Wolverine finishes all work that it caused.</summary>
    private static Task<ITrackedSession> Post(PostMessage command) =>
        MessagingFixture.Host.InvokeMessageAndWaitAsync(command);

    private static async Task<T> Views<T>(Func<MessageViews, Task<T>> read)
    {
        await using var scope = MessagingFixture.Host.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<MessageViews>());
    }
}
