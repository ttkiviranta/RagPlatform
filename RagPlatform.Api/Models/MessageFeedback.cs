namespace RagPlatform.Api.Models;

public sealed class MessageFeedback
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ConversationMessageId { get; set; }

    public ConversationMessage? ConversationMessage { get; set; }

    public FeedbackRating Rating { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
