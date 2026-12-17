using Alba;
using Marten;
using Wolverine.Tracking;

namespace MessagingSpike.Tests;

public class MessagingTests
{
    private static readonly UserId Matheus = new("matheus");
    private static readonly AgentId Builder = new("builder");
    private static readonly AgentId Reviewer = new("reviewer");

    private static IAlbaHost Host => AppFixture.Host;

    [SetUp]
    public Task ResetData() => Host.ResetAllMartenDataAsync();

    // The endpoint is a pure function
    [Test]
    public void The_sender_gets_no_recipient_tag()
    {
        var posted = PostMessageEndpoint.Post(new PostMessage(Matheus, [Matheus, Builder], "hi"), thread: null);

        Assert.That(((MessagePosted)posted.Data).From, Is.EqualTo(Matheus));
        Assert.That(posted.Tags!.Select(t => t.Value), Is.EqualTo(new[] { new Recipient("agent:builder") }));
    }

    [Test]
    public async Task A_reply_points_to_the_message_it_answers()
    {
        var threadId = Guid.NewGuid();
        await Post(threadId, new PostMessage(Matheus, [Builder], "Can you build the spike?"));
        var question = (await Get($"/api/threads/{threadId}/messages")).Single();

        await Post(threadId, new PostMessage(Builder, [Matheus], "Yes, it is done.", question.Id));

        var answer = (await Get($"/api/threads/{threadId}/messages"))[1];
        Assert.Multiple(() =>
        {
            Assert.That(answer.From, Is.EqualTo(Builder));
            Assert.That(answer.To, Is.EqualTo(new ActorId[] { Matheus }));
            Assert.That(answer.ReplyTo, Is.EqualTo(question.Id));
        });
    }

    [Test]
    public async Task The_views_show_all_messages_and_each_thread()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        await Post(first, new PostMessage(Matheus, [Builder], "one"));
        await Post(second, new PostMessage(Matheus, [Reviewer], "two"));
        await Post(first, new PostMessage(Builder, [Matheus], "three"));

        var all = await Get("/api/messages");
        var threads = await Host.GetAsJson<MessageThread[]>("/api/threads");
        var firstThread = await Get($"/api/threads/{first}/messages");

        Assert.That(all.Select(m => (m.ThreadId, m.Text)), Is.EqualTo(new[] { (first, "one"), (second, "two"), (first, "three") }));
        Assert.That(threads!.Select(t => (t.Id, t.MessageCount)), Is.EqualTo(new[] { (first, 2), (second, 1) }));
        Assert.That(firstThread.Select(m => m.Text), Is.EqualTo(new[] { "one", "three" }));
    }

    [Test]
    public async Task The_inbox_has_no_echo_of_own_messages()
    {
        var threadId = Guid.NewGuid();
        await Post(threadId, new PostMessage(Matheus, [Matheus, Builder, Reviewer], "to all"));
        await Post(threadId, new PostMessage(Builder, [Matheus], "to matheus"));

        Assert.That((await Get("/api/inbox/user:matheus")).Select(m => m.Text), Is.EqualTo(new[] { "to matheus" }));
        Assert.That((await Get("/api/inbox/agent:builder")).Select(m => m.Text), Is.EqualTo(new[] { "to all" }));
        Assert.That((await Get("/api/inbox/agent:reviewer")).Select(m => m.Text), Is.EqualTo(new[] { "to all" }));
    }

    // Posts over HTTP and waits for all the work that Wolverine starts from it
    private static Task<ITrackedSession> Post(Guid threadId, PostMessage command) =>
        Host.ExecuteAndWaitAsync(() => Host.Scenario(x =>
        {
            x.Post.Json(command).ToUrl($"/api/threads/{threadId}/messages");
            x.StatusCodeShouldBe(204);
        }));

    private static async Task<Message[]> Get(string url) => (await Host.GetAsJson<Message[]>(url))!;
}
