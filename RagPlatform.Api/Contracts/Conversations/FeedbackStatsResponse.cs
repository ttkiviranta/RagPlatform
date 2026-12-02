namespace RagPlatform.Api.Contracts.Conversations;

public sealed class FeedbackStatsResponse
{
    public int Helpful { get; set; }
    public int NotHelpful { get; set; }
    public int TotalRatings { get; set; }
    public double HelpfulnessRatio { get; set; }
}
