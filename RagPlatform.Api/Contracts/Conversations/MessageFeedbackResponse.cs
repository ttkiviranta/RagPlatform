namespace RagPlatform.Api.Contracts.Conversations;

public sealed class MessageFeedbackResponse
{
    public Guid ConversationId { get; set; }

    public Guid MessageId { get; set; }

    public string Rating { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
