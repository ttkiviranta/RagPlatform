using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using RagPlatform.Api.Contracts.Audit;
using RagPlatform.Api.Contracts.Conversations;
using RagPlatform.Api.Contracts.Identity;
using RagPlatform.Api.Controllers;
using RagPlatform.Api.Data;
using RagPlatform.Api.Models;
using RagPlatform.Api.Services;

namespace RagPlatform.Api.Tests.Services;

[TestClass]
[TestCategory("Unit")]
public sealed class ConversationDeleteTests
{
    private const string Tenant = "tenant-a";

    [TestMethod]
    public async Task DeleteOwnConversation_RemovesConversationAndAssociatedData()
    {
        var fixture = await Fixture.CreateAsync(currentUserOwnsConversation: true);

        var result = await fixture.Service.DeleteAsync(fixture.Conversation.Id);

        Assert.AreEqual(ConversationDeleteResult.Deleted, result);
        Assert.IsFalse(await fixture.DbContext.Conversations.AnyAsync(conversation => conversation.Id == fixture.Conversation.Id));
        Assert.AreEqual(0, await fixture.DbContext.ConversationMessages.CountAsync(message => message.ConversationId == fixture.Conversation.Id));
        Assert.AreEqual(0, await fixture.DbContext.ConversationCitations.CountAsync(citation => citation.ConversationMessageId == fixture.AssistantMessage.Id));
        Assert.AreEqual(0, await fixture.DbContext.MessageFeedback.CountAsync(feedback => feedback.ConversationMessageId == fixture.AssistantMessage.Id));
        Assert.AreEqual(AuditEventTypes.ConversationDeleted, fixture.Audit.Events.Single().EventType);
    }

    [TestMethod]
    public async Task DeleteConversation_OtherUserConversation_ReturnsForbidden()
    {
        var fixture = await Fixture.CreateAsync(currentUserOwnsConversation: false);

        var result = await fixture.Service.DeleteAsync(fixture.Conversation.Id);

        Assert.AreEqual(ConversationDeleteResult.Forbidden, result);
        Assert.IsTrue(await fixture.DbContext.Conversations.AnyAsync(conversation => conversation.Id == fixture.Conversation.Id));
        Assert.AreEqual(AuditEventTypes.ConversationAccessDenied, fixture.Audit.Events.Single().EventType);
    }

    [TestMethod]
    public async Task DeleteConversation_MissingConversation_ReturnsNotFound()
    {
        var fixture = await Fixture.CreateAsync(currentUserOwnsConversation: true);

        var result = await fixture.Service.DeleteAsync(Guid.NewGuid());

        Assert.AreEqual(ConversationDeleteResult.NotFound, result);
        Assert.AreEqual(0, fixture.Audit.Events.Count);
    }

    [TestMethod]
    public async Task Controller_Delete_MapsResultToExpectedStatusCode()
    {
        var service = new StubConversationService();
        var controller = new ConversationController(service);
        var id = Guid.NewGuid();

        service.DeleteResult = ConversationDeleteResult.Deleted;
        Assert.IsInstanceOfType(await controller.DeleteAsync(id, CancellationToken.None), typeof(NoContentResult));

        service.DeleteResult = ConversationDeleteResult.Forbidden;
        Assert.IsInstanceOfType(await controller.DeleteAsync(id, CancellationToken.None), typeof(ForbidResult));

        service.DeleteResult = ConversationDeleteResult.NotFound;
        Assert.IsInstanceOfType(await controller.DeleteAsync(id, CancellationToken.None), typeof(NotFoundResult));
    }

    private sealed class Fixture
    {
        public required ApplicationDbContext DbContext { get; init; }
        public required ConversationService Service { get; init; }
        public required RecordingAuditEventWriter Audit { get; init; }
        public required Conversation Conversation { get; init; }
        public required ConversationMessage AssistantMessage { get; init; }

        public static async Task<Fixture> CreateAsync(bool currentUserOwnsConversation)
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .ReplaceService<IModelCustomizer, InMemoryModelCustomizer>()
                .Options;
            var dbContext = new ApplicationDbContext(options);

            var currentUser = new User
            {
                EntraObjectId = Guid.NewGuid().ToString("N"),
                TenantId = Tenant,
                IsActive = true
            };

            var owner = currentUserOwnsConversation
                ? currentUser
                : new User
                {
                    EntraObjectId = Guid.NewGuid().ToString("N"),
                    TenantId = Tenant,
                    IsActive = true
                };

            var conversation = new Conversation
            {
                Title = "question",
                UserId = owner.Id
            };

            var userMessage = new ConversationMessage
            {
                ConversationId = conversation.Id,
                Role = ConversationMessageRole.User,
                Content = "question"
            };

            var assistantMessage = new ConversationMessage
            {
                ConversationId = conversation.Id,
                Role = ConversationMessageRole.Assistant,
                Content = "answer",
                Citations =
                [
                    new ConversationCitation
                    {
                        CitationNumber = 1,
                        DocumentId = Guid.NewGuid(),
                        ChunkId = Guid.NewGuid(),
                        SourceName = "source",
                        Excerpt = "evidence"
                    }
                ]
            };

            dbContext.Users.AddRange(currentUser, owner);
            dbContext.Conversations.Add(conversation);
            dbContext.ConversationMessages.AddRange(userMessage, assistantMessage);
            await dbContext.SaveChangesAsync();

            dbContext.MessageFeedback.Add(new MessageFeedback
            {
                ConversationMessageId = assistantMessage.Id,
                Rating = FeedbackRating.Helpful
            });
            await dbContext.SaveChangesAsync();

            var audit = new RecordingAuditEventWriter();
            return new Fixture
            {
                DbContext = dbContext,
                Service = new ConversationService(dbContext, new FixedCurrentUserService(currentUser), audit),
                Audit = audit,
                Conversation = conversation,
                AssistantMessage = assistantMessage
            };
        }
    }

    private sealed class StubConversationService : IConversationService
    {
        public ConversationDeleteResult DeleteResult { get; set; } = ConversationDeleteResult.NotFound;

        public Task<IReadOnlyCollection<ConversationResponse>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyCollection<ConversationResponse>>([]);

        public Task<ConversationResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<ConversationResponse?>(null);

        public Task<ConversationResponse> CreateAsync(CreateConversationRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ConversationDeleteResult> DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(DeleteResult);
    }

    private sealed class InMemoryModelCustomizer(ModelCustomizerDependencies dependencies)
        : ModelCustomizer(dependencies)
    {
        public override void Customize(ModelBuilder modelBuilder, DbContext context)
        {
            base.Customize(modelBuilder, context);
            modelBuilder.Entity<DocumentChunk>().Ignore(chunk => chunk.SearchVector);
            modelBuilder.Entity<DocumentEmbedding>().Ignore(embedding => embedding.EmbeddingVector);
        }
    }

    private sealed class FixedCurrentUserService(User user) : ICurrentUserService
    {
        public bool IsAuthenticated => true;
        public ClaimsPrincipal? Principal => null;
        public string? EntraObjectId => user.EntraObjectId;
        public string? Email => null;
        public string? TenantId => user.TenantId;

        public Task<User?> GetCurrentUserAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<User?>(user);
    }

    private sealed class RecordingAuditEventWriter : IAuditEventWriter
    {
        public List<(string EventType, string Outcome, string? TargetId)> Events { get; } = [];

        public void Add(Guid? actorUserId, string tenantId, string eventType, string outcome, string? targetType = null, string? targetId = null, double? durationMilliseconds = null, int? inputCharacterCount = null, int? requestedTopK = null, int? resultCount = null, double? averageSimilarity = null, int? contextCharacterCount = null, int? promptCharacterCount = null, string? modelProvider = null, string? modelDeployment = null, string? modelOperation = null, int? inputTokenCount = null, int? outputTokenCount = null, int? generatedEmbeddingCount = null, int? reusedEmbeddingCount = null)
        {
            Events.Add((eventType, outcome, targetId));
        }

        public Task FlushAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}