namespace RagPlatform.Api.Contracts.Conversations;

public interface IFeedbackAnalyticsService
{
    Task<FeedbackStatsResponse> GetStatsAsync(CancellationToken cancellationToken = default);
}
