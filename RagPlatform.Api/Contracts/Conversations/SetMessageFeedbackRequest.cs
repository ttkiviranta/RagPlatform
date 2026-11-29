using System.ComponentModel.DataAnnotations;
using RagPlatform.Api.Models;

namespace RagPlatform.Api.Contracts.Conversations;

public sealed class SetMessageFeedbackRequest
{
    /// <summary>
    /// The rating for the assistant message: <c>Helpful</c> or <c>NotHelpful</c>.
    /// </summary>
    [Required]
    public FeedbackRating? Rating { get; set; }
}
