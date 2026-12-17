using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace Messaging;

/// <summary>
/// Thin send API. It puts the envelope on the Wolverine message:
/// From is the message context user name. Cause is the delivery causation id.
/// </summary>
public sealed class Messenger(IServiceScopeFactory scopes)
{
    public Task<Guid> Send(ActorId from, Guid threadId, string text, params ActorId[] to) =>
        Post(from, new PostMessage(threadId, Guid.NewGuid(), text, to), cause: null);

    /// <summary>Sends a reply to the sender of a message, in its thread, with that message as the cause.</summary>
    public Task<Guid> Reply(ActorId from, Message message, string text) =>
        Post(from, new PostMessage(message.ThreadId, Guid.NewGuid(), text, [message.From]), cause: message.Id);

    private async Task<Guid> Post(ActorId from, PostMessage command, Guid? cause)
    {
        await using var scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<IMessageContext>();
        context.UserName = from.Key;

        await context.InvokeAsync(command, new DeliveryOptions { CausationId = cause?.ToString() });
        return command.MessageId;
    }
}
