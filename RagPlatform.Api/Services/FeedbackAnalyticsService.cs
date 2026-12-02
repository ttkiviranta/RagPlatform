using Microsoft.EntityFrameworkCore;
using RagPlatform.Api.Contracts.Conversations;
using RagPlatform.Api.Contracts.Identity;
using RagPlatform.Api.Data;
using RagPlatform.Api.Models;

namespace RagPlatform.Api.Services;

public sealed class FeedbackAnalyticsService : IFeedbackAnalyticsService
{
    private readonly ApplicationDbContext _dbContext;
    private readonly ICurrentUserService _currentUserService;

    public FeedbackAnalyticsService(
        ApplicationDbContext dbContext,
        ICurrentUserService currentUserService)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
    }

    public async Task<FeedbackStatsResponse> GetStatsAsync(CancellationToken cancellationToken = default)
    {
        var currentUser = await GetRequiredCurrentUserAsync(cancellationToken);
        var ratingCounts = await (
            from feedback in _dbContext.MessageFeedback.AsNoTracking()
            join message in _dbContext.ConversationMessages.AsNoTracking()
                on feedback.ConversationMessageId equals message.Id
            join conversation in _dbContext.Conversations.AsNoTracking()
                on message.ConversationId equals conversation.Id
            join owner in _dbContext.Users.AsNoTracking()
                on conversation.UserId equals owner.Id
            where owner.Id == currentUser.Id && owner.TenantId == currentUser.TenantId
            group feedback by feedback.Rating
            into grouped
            select new { grouped.Key, Count = grouped.Count() })
            .ToDictionaryAsync(item => item.Key, item => item.Count, cancellationToken);

        ratingCounts.TryGetValue(FeedbackRating.Helpful, out var helpful);
        ratingCounts.TryGetValue(FeedbackRating.NotHelpful, out var notHelpful);

        var totalRatings = helpful + notHelpful;
        var helpfulnessRatio = totalRatings == 0 ? 0d : (double)helpful / totalRatings;

        return new FeedbackStatsResponse
        {
            Helpful = helpful,
            NotHelpful = notHelpful,
            TotalRatings = totalRatings,
            HelpfulnessRatio = helpfulnessRatio
        };
    }

    private async Task<User> GetRequiredCurrentUserAsync(CancellationToken cancellationToken)
    {
        var currentUser = await _currentUserService.GetCurrentUserAsync(cancellationToken);
        if (currentUser is not { IsActive: true })
        {
            throw new UnauthorizedAccessException("An active application user is required.");
        }

        return currentUser;
    }
}
