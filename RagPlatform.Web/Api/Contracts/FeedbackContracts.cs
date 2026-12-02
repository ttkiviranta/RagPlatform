namespace RagPlatform.Web.Api.Contracts;

public enum FeedbackRating
{
    Helpful,
    NotHelpful
}

public sealed record SetFeedbackRequest(string Rating);

public sealed class FeedbackResponse
{
    public Guid ConversationId { get; set; }
    public Guid MessageId { get; set; }
    public string Rating { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public sealed class FeedbackStatsResponse
{
    public int Helpful { get; set; }
    public int NotHelpful { get; set; }
    public int TotalRatings { get; set; }
    public double HelpfulnessRatio { get; set; }
}
