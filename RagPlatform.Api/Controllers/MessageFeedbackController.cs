using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RagPlatform.Api.Authorization;
using RagPlatform.Api.Contracts.Conversations;

namespace RagPlatform.Api.Controllers;

[Authorize(Policy = AuthorizationPolicies.ConversationAccess)]
[ApiController]
[Route("api/conversations/{conversationId:guid}/messages/{messageId:guid}/feedback")]
public sealed class MessageFeedbackController : ControllerBase
{
    private readonly IMessageFeedbackService _feedbackService;

    public MessageFeedbackController(IMessageFeedbackService feedbackService)
    {
        _feedbackService = feedbackService;
    }

    /// <summary>
    /// Marks an assistant message as helpful or not helpful, replacing any earlier rating by the same user.
    /// </summary>
    /// <param name="conversationId">The owned conversation ID returned by the RAG query.</param>
    /// <param name="messageId">The assistant message ID returned by the RAG query.</param>
    /// <param name="request">The rating.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    [HttpPut]
    [ProducesResponseType(typeof(MessageFeedbackResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MessageFeedbackResponse>> SetAsync(
        Guid conversationId,
        Guid messageId,
        [FromBody] SetMessageFeedbackRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var feedback = await _feedbackService.SetAsync(conversationId, messageId, request, cancellationToken);
            return feedback is null ? NotFound() : Ok(feedback);
        }
        catch (ArgumentException exception)
        {
            ModelState.AddModelError(exception.ParamName ?? string.Empty, exception.Message);
            return ValidationProblem(ModelState);
        }
    }

    /// <summary>
    /// Returns the current user's rating for an assistant message.
    /// </summary>
    /// <param name="conversationId">The owned conversation ID.</param>
    /// <param name="messageId">The assistant message ID, returned by the RAG query.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    [HttpGet]
    [ProducesResponseType(typeof(MessageFeedbackResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MessageFeedbackResponse>> GetAsync(
        Guid conversationId,
        Guid messageId,
        CancellationToken cancellationToken)
    {
        var feedback = await _feedbackService.GetAsync(conversationId, messageId, cancellationToken);
        return feedback is null ? NotFound() : Ok(feedback);
    }
}
