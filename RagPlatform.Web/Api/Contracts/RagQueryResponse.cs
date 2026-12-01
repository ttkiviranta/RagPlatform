namespace RagPlatform.Web.Api.Contracts;

public sealed class RagQueryResponse
{
    public Guid ConversationId { get; set; }
    public Guid MessageId { get; set; }
    public string Answer { get; set; } = string.Empty;
    public string? AnswerSource { get; set; }
    public required List<RagCitation> Citations { get; set; }
}

public sealed class RagCitation
{
    public int CitationNumber { get; set; }
    public Guid DocumentId { get; set; }
    public Guid ChunkId { get; set; }
    public string? SourceName { get; set; }
    public int? PageNumber { get; set; }
    public string Excerpt { get; set; } = string.Empty;
}
