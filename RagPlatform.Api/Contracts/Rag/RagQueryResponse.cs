using System.Text.Json.Serialization;

namespace RagPlatform.Api.Contracts.Rag;

public sealed class RagQueryResponse
{
    /// <summary>The persisted conversation containing this exchange.</summary>
    public Guid ConversationId { get; set; }

    /// <summary>The persisted assistant message ID, usable for response feedback.</summary>
    public Guid MessageId { get; set; }

    public string Answer { get; set; } = string.Empty;

    public IReadOnlyList<RagCitationDto> Citations { get; set; } = Array.Empty<RagCitationDto>();

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AnswerSource { get; set; }
}
