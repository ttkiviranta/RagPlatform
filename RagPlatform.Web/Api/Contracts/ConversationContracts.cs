namespace RagPlatform.Web.Api.Contracts;

public sealed class ConversationSummaryResponse
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public sealed class ConversationMessageResponse
{
    public Guid Id { get; set; }
    public Guid ConversationId { get; set; }
    public string Role { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public List<RagCitation> Citations { get; set; } = [];
    public DateTime CreatedAtUtc { get; set; }
}
