using Microsoft.EntityFrameworkCore;
using RagPlatform.Api.Contracts.Audit;
using RagPlatform.Api.Contracts.Conversations;
using RagPlatform.Api.Contracts.Identity;
using RagPlatform.Api.Data;
using RagPlatform.Api.Models;

namespace RagPlatform.Api.Services;

public sealed class MessageFeedbackService : IMessageFeedbackService
{
    private readonly ApplicationDbContext _dbContext;
    private readonly ICurrentUserService _currentUserService;
    private readonly IAuditEventWriter _auditEventWriter;

    public MessageFeedbackService(
        ApplicationDbContext dbContext,
        ICurrentUserService currentUserService,
        IAuditEventWriter auditEventWriter)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
        _auditEventWriter = auditEventWriter;
    }

    public async Task<MessageFeedbackResponse?> SetAsync(
        Guid conversationId,
        Guid messageId,
        SetMessageFeedbackRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Rating is not { } rating || !Enum.IsDefined(rating))
        {
            throw new ArgumentException("Rating must be Helpful or NotHelpful.", nameof(request.Rating));
        }

        var currentUser = await GetRequiredCurrentUserAsync(cancellationToken);
        var message = await FindOwnedMessageAsync(currentUser, conversationId, messageId, cancellationToken);
        if (message is null)
        {
            return null;
        }

        if (message.Role != ConversationMessageRole.Assistant)
        {
            throw new ArgumentException("Feedback can only be submitted for assistant messages.", "messageId");
        }

        var now = DateTime.UtcNow;
        var feedback = await _dbContext.MessageFeedback
            .FirstOrDefaultAsync(item => item.ConversationMessageId == message.Id, cancellationToken);
        if (feedback is null)
        {
            feedback = new MessageFeedback
            {
                ConversationMessageId = message.Id,
                Rating = rating,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
            _dbContext.MessageFeedback.Add(feedback);
        }
        else
        {
            feedback.Rating = rating;
            feedback.UpdatedAtUtc = now;
        }

        _auditEventWriter.Add(
            currentUser.Id,
            currentUser.TenantId,
            AuditEventTypes.MessageFeedbackSubmitted,
            "Succeeded",
            "ConversationMessage",
            message.Id.ToString());
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Map(conversationId, feedback);
    }

    public async Task<MessageFeedbackResponse?> GetAsync(
        Guid conversationId,
        Guid messageId,
        CancellationToken cancellationToken = default)
    {
        var currentUser = await GetRequiredCurrentUserAsync(cancellationToken);
        var message = await FindOwnedMessageAsync(currentUser, conversationId, messageId, cancellationToken);
        if (message is null)
        {
            return null;
        }

        var feedback = await _dbContext.MessageFeedback
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.ConversationMessageId == message.Id, cancellationToken);
        return feedback is null ? null : Map(conversationId, feedback);
    }

    private async Task<ConversationMessage?> FindOwnedMessageAsync(
        User currentUser,
        Guid conversationId,
        Guid messageId,
        CancellationToken cancellationToken)
    {
        var ownsConversation = await _dbContext.Conversations
            .AnyAsync(
                conversation => conversation.Id == conversationId
                    && conversation.UserId == currentUser.Id
                    && conversation.User!.TenantId == currentUser.TenantId,
                cancellationToken);
        if (!ownsConversation)
        {
            if (await _dbContext.Conversations.AnyAsync(
                conversation => conversation.Id == conversationId
                    && conversation.User!.TenantId == currentUser.TenantId,
                cancellationToken))
            {
                _auditEventWriter.Add(
                    currentUser.Id,
                    currentUser.TenantId,
                    AuditEventTypes.ConversationAccessDenied,
                    "Denied",
                    "Conversation",
                    conversationId.ToString());
                await _dbContext.SaveChangesAsync(cancellationToken);
            }

            return null;
        }

        return await _dbContext.ConversationMessages
            .AsNoTracking()
            .FirstOrDefaultAsync(
                message => message.Id == messageId && message.ConversationId == conversationId,
                cancellationToken);
    }

    private static MessageFeedbackResponse Map(Guid conversationId, MessageFeedback feedback)
    {
        return new MessageFeedbackResponse
        {
            ConversationId = conversationId,
            MessageId = feedback.ConversationMessageId,
            Rating = feedback.Rating.ToString(),
            CreatedAtUtc = feedback.CreatedAtUtc,
            UpdatedAtUtc = feedback.UpdatedAtUtc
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
