using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RagPlatform.Api.Authorization;
using RagPlatform.Api.Contracts.Conversations;

namespace RagPlatform.Api.Controllers;

[Authorize(Policy = AuthorizationPolicies.ConversationAccess)]
[ApiController]
[Route("api/feedback/stats")]
public sealed class FeedbackStatsController : ControllerBase
{
    private readonly IFeedbackAnalyticsService _feedbackAnalyticsService;

    public FeedbackStatsController(IFeedbackAnalyticsService feedbackAnalyticsService)
    {
        _feedbackAnalyticsService = feedbackAnalyticsService;
    }

    /// <summary>
    /// Returns aggregated helpfulness metrics for the current user's rated assistant messages.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(FeedbackStatsResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<FeedbackStatsResponse>> GetAsync(CancellationToken cancellationToken)
    {
        var response = await _feedbackAnalyticsService.GetStatsAsync(cancellationToken);
        return Ok(response);
    }
}
