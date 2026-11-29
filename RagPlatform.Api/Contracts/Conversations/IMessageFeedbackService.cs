namespace RagPlatform.Api.Contracts.Conversations;

public interface IMessageFeedbackService
{
    /// <summary>
    /// Creates or replaces the current user's rating for an assistant message.
    /// Returns <see langword="null"/> when the conversation or message is not accessible.
    /// </summary>
    Task<MessageFeedbackResponse?> SetAsync(
        Guid conversationId,
        Guid messageId,
        SetMessageFeedbackRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the stored rating, or <see langword="null"/> when the message is not accessible or has no feedback.
    /// </summary>
    Task<MessageFeedbackResponse?> GetAsync(
        Guid conversationId,
        Guid messageId,
        CancellationToken cancellationToken = default);
}
