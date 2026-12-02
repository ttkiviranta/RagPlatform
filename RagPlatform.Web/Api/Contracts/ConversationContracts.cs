namespace RagPlatform.Web.Api.Contracts;

public sealed class ConversationMessageResponse
{
    public Guid Id { get; set; }
    public Guid ConversationId { get; set; }
    public string Role { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public List<RagCitation> Citations { get; set; } = [];
    public DateTime CreatedAtUtc { get; set; }
}
