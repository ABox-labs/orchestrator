using Marten;
using Microsoft.Extensions.DependencyInjection;

namespace Messaging.Tests;

public sealed class MessagingTests
{
    private static readonly UserId Matheus = new("matheus");
    private static readonly AgentId Builder = new("builder");
    private static readonly AgentId Reviewer = new("reviewer");

    private Messenger messenger = null!;

    [SetUp]
    public async Task Clean()
    {
        await MessagingFixture.Clean();
        messenger = MessagingFixture.Host.Services.GetRequiredService<Messenger>();
    }

    [Test]
    public async Task A_reply_keeps_the_envelope_of_both_messages()
    {
        var threadId = Guid.NewGuid();
        var questionId = await messenger.Send(Matheus, threadId, "Can you build the spike?", Builder);
        var question = (await Views(v => v.Thread(threadId)))!.Messages.Single();

        var answerId = await messenger.Reply(Builder, question, "Yes, it is done.");

        var thread = (await Views(v => v.Thread(threadId)))!;
        Assert.That(thread.Messages, Has.Count.EqualTo(2));
        var answer = thread.Messages[1];
        Assert.Multiple(() =>
        {
            Assert.That(question.Id, Is.EqualTo(questionId));
            Assert.That(question.From, Is.EqualTo(Matheus));
            Assert.That(question.To, Is.EqualTo(new ActorId[] { Builder }));
            // Not a reply: Wolverine sets the causation id to the id of the command envelope.
            Assert.That(question.Cause, Is.Not.Null.And.Not.EqualTo(questionId));

            Assert.That(answer.Id, Is.EqualTo(answerId));
            Assert.That(answer.ThreadId, Is.EqualTo(threadId));
            Assert.That(answer.From, Is.EqualTo(Builder));
            Assert.That(answer.To, Is.EqualTo(new ActorId[] { Matheus }));
            Assert.That(answer.Cause, Is.EqualTo(questionId));
        });
    }

    [Test]
    public async Task The_global_view_has_all_threads_in_append_order()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        await messenger.Send(Matheus, first, "one", Builder);
        await messenger.Send(Matheus, second, "two", Reviewer);
        await messenger.Send(Builder, first, "three", Matheus);

        var global = await Views(v => v.Global());

        Assert.That(global.Select(m => m.Text), Is.EqualTo(new[] { "one", "two", "three" }));
        Assert.That(global.Select(m => m.ThreadId), Is.EqualTo(new[] { first, second, first }));
        Assert.That(global[2].To, Is.EqualTo(new ActorId[] { Matheus }));
    }

    [Test]
    public async Task The_thread_view_groups_messages_by_thread()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        await messenger.Send(Matheus, first, "one", Builder);
        await messenger.Send(Matheus, second, "two", Reviewer);
        await messenger.Send(Builder, first, "three", Matheus);

        var firstThread = (await Views(v => v.Thread(first)))!;
        var secondThread = (await Views(v => v.Thread(second)))!;

        Assert.That(firstThread.Messages.Select(m => m.Text), Is.EqualTo(new[] { "one", "three" }));
        Assert.That(firstThread.Messages.Select(m => m.Position), Is.EqualTo(new long[] { 1, 3 }));
        Assert.That(secondThread.Messages.Select(m => m.Text), Is.EqualTo(new[] { "two" }));
    }

    [Test]
    public async Task The_inbox_has_no_echo_of_own_messages()
    {
        var threadId = Guid.NewGuid();
        await messenger.Send(Matheus, threadId, "to all", Matheus, Builder, Reviewer);
        await messenger.Send(Builder, threadId, "to matheus", Matheus);

        var matheus = await Views(v => v.Inbox(Matheus));
        var builder = await Views(v => v.Inbox(Builder));
        var reviewer = await Views(v => v.Inbox(Reviewer));

        Assert.That(matheus.Select(m => m.Text), Is.EqualTo(new[] { "to matheus" }));
        Assert.That(builder.Select(m => m.Text), Is.EqualTo(new[] { "to all" }));
        Assert.That(reviewer.Select(m => m.Text), Is.EqualTo(new[] { "to all" }));
        Assert.That(builder[0].To, Is.EqualTo(new ActorId[] { Matheus, Builder, Reviewer }));
    }

    private static async Task<T> Views<T>(Func<MessageViews, Task<T>> read)
    {
        await using var scope = MessagingFixture.Host.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<MessageViews>());
    }
}
