using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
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
public sealed class MessageFeedbackTests
{
    private const string Tenant = "tenant-a";

    [TestMethod]
    public async Task SetAsync_CreatesFeedbackAndAuditEvent()
    {
        var fixture = await Fixture.CreateAsync();

        var response = await fixture.Service.SetAsync(
            fixture.Conversation.Id, fixture.AssistantMessage.Id, Request(FeedbackRating.Helpful));

        Assert.IsNotNull(response);
        Assert.AreEqual("Helpful", response.Rating);
        Assert.AreEqual(fixture.Conversation.Id, response.ConversationId);
        Assert.AreEqual(fixture.AssistantMessage.Id, response.MessageId);
        var stored = await fixture.DbContext.MessageFeedback.SingleAsync();
        Assert.AreEqual(FeedbackRating.Helpful, stored.Rating);
        Assert.AreEqual(fixture.AssistantMessage.Id, stored.ConversationMessageId);
        var audit = fixture.Audit.Events.Single();
        Assert.AreEqual(AuditEventTypes.MessageFeedbackSubmitted, audit.EventType);
        Assert.AreEqual(fixture.AssistantMessage.Id.ToString(), audit.TargetId);
    }

    [TestMethod]
    public async Task SetAsync_SecondRatingReplacesFirstWithoutDuplicate()
    {
        var fixture = await Fixture.CreateAsync();
        var first = await fixture.Service.SetAsync(
            fixture.Conversation.Id, fixture.AssistantMessage.Id, Request(FeedbackRating.Helpful));

        var second = await fixture.Service.SetAsync(
            fixture.Conversation.Id, fixture.AssistantMessage.Id, Request(FeedbackRating.NotHelpful));

        Assert.AreEqual("NotHelpful", second!.Rating);
        Assert.AreEqual(first!.CreatedAtUtc, second.CreatedAtUtc);
        Assert.IsTrue(second.UpdatedAtUtc >= first.UpdatedAtUtc);
        Assert.AreEqual(FeedbackRating.NotHelpful, (await fixture.DbContext.MessageFeedback.SingleAsync()).Rating);
    }

    [TestMethod]
    public async Task SetAsync_MissingOrUndefinedRating_Throws()
    {
        var fixture = await Fixture.CreateAsync();

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => fixture.Service.SetAsync(
            fixture.Conversation.Id, fixture.AssistantMessage.Id, new SetMessageFeedbackRequest()));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => fixture.Service.SetAsync(
            fixture.Conversation.Id, fixture.AssistantMessage.Id, Request((FeedbackRating)99)));
        Assert.AreEqual(0, await fixture.DbContext.MessageFeedback.CountAsync());
    }

    [TestMethod]
    public async Task SetAsync_UserMessage_IsRejected()
    {
        var fixture = await Fixture.CreateAsync();

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(() => fixture.Service.SetAsync(
            fixture.Conversation.Id, fixture.UserMessage.Id, Request(FeedbackRating.Helpful)));

        Assert.AreEqual("messageId", exception.ParamName);
        Assert.AreEqual(0, await fixture.DbContext.MessageFeedback.CountAsync());
    }

    [TestMethod]
    public async Task SetAsync_UnknownMessageOrMessageFromAnotherConversation_ReturnsNull()
    {
        var fixture = await Fixture.CreateAsync();
        var otherConversation = new Conversation { Title = "other", UserId = fixture.Owner.Id };
        var otherMessage = new ConversationMessage
        {
            ConversationId = otherConversation.Id,
            Role = ConversationMessageRole.Assistant,
            Content = "other answer"
        };
        fixture.DbContext.Conversations.Add(otherConversation);
        fixture.DbContext.ConversationMessages.Add(otherMessage);
        await fixture.DbContext.SaveChangesAsync();

        Assert.IsNull(await fixture.Service.SetAsync(
            fixture.Conversation.Id, Guid.NewGuid(), Request(FeedbackRating.Helpful)));
        Assert.IsNull(await fixture.Service.SetAsync(
            fixture.Conversation.Id, otherMessage.Id, Request(FeedbackRating.Helpful)));
        Assert.AreEqual(0, await fixture.DbContext.MessageFeedback.CountAsync());
    }

    [TestMethod]
    public async Task SetAsync_ConversationOwnedByAnotherUserInTenant_ReturnsNullAndAuditsDenial()
    {
        var fixture = await Fixture.CreateAsync(currentUserOwnsConversation: false);

        var response = await fixture.Service.SetAsync(
            fixture.Conversation.Id, fixture.AssistantMessage.Id, Request(FeedbackRating.Helpful));

        Assert.IsNull(response);
        Assert.AreEqual(0, await fixture.DbContext.MessageFeedback.CountAsync());
        Assert.AreEqual(AuditEventTypes.ConversationAccessDenied, fixture.Audit.Events.Single().EventType);
    }

    [TestMethod]
    public async Task SetAsync_ConversationInAnotherTenant_ReturnsNullWithoutDenialAudit()
    {
        var fixture = await Fixture.CreateAsync(currentUserOwnsConversation: false, ownerTenant: "tenant-b");

        var response = await fixture.Service.SetAsync(
            fixture.Conversation.Id, fixture.AssistantMessage.Id, Request(FeedbackRating.Helpful));

        Assert.IsNull(response);
        Assert.AreEqual(0, await fixture.DbContext.MessageFeedback.CountAsync());
        Assert.AreEqual(0, fixture.Audit.Events.Count);
    }

    [TestMethod]
    public async Task SetAsync_InactiveUser_IsUnauthorized()
    {
        var fixture = await Fixture.CreateAsync(currentUserActive: false);

        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() => fixture.Service.SetAsync(
            fixture.Conversation.Id, fixture.AssistantMessage.Id, Request(FeedbackRating.Helpful)));
        Assert.AreEqual(0, await fixture.DbContext.MessageFeedback.CountAsync());
    }

    [TestMethod]
    public async Task GetAsync_ReturnsStoredRatingOrNull()
    {
        var fixture = await Fixture.CreateAsync();

        Assert.IsNull(await fixture.Service.GetAsync(fixture.Conversation.Id, fixture.AssistantMessage.Id));

        await fixture.Service.SetAsync(
            fixture.Conversation.Id, fixture.AssistantMessage.Id, Request(FeedbackRating.NotHelpful));
        var response = await fixture.Service.GetAsync(fixture.Conversation.Id, fixture.AssistantMessage.Id);

        Assert.AreEqual("NotHelpful", response!.Rating);
    }

    [TestMethod]
    public async Task GetAsync_ConversationOwnedByAnotherUser_ReturnsNull()
    {
        var fixture = await Fixture.CreateAsync(currentUserOwnsConversation: false);
        fixture.DbContext.MessageFeedback.Add(new MessageFeedback
        {
            ConversationMessageId = fixture.AssistantMessage.Id,
            Rating = FeedbackRating.Helpful
        });
        await fixture.DbContext.SaveChangesAsync();

        Assert.IsNull(await fixture.Service.GetAsync(fixture.Conversation.Id, fixture.AssistantMessage.Id));
    }

    [TestMethod]
    public async Task Controller_MapsServiceResultsToHttpResults()
    {
        var service = new StubFeedbackService();
        var controller = new MessageFeedbackController(service);
        var ids = (Guid.NewGuid(), Guid.NewGuid());

        var ok = await controller.SetAsync(ids.Item1, ids.Item2, Request(FeedbackRating.Helpful), CancellationToken.None);
        Assert.IsInstanceOfType<OkObjectResult>(ok.Result);

        service.Result = null;
        Assert.IsInstanceOfType<NotFoundResult>(
            (await controller.SetAsync(ids.Item1, ids.Item2, Request(FeedbackRating.Helpful), CancellationToken.None)).Result);
        Assert.IsInstanceOfType<NotFoundResult>(
            (await controller.GetAsync(ids.Item1, ids.Item2, CancellationToken.None)).Result);

        service.Error = new ArgumentException("bad", "messageId");
        var invalid = await controller.SetAsync(ids.Item1, ids.Item2, Request(FeedbackRating.Helpful), CancellationToken.None);
        var details = (invalid.Result as ObjectResult)?.Value as ValidationProblemDetails;
        Assert.IsNotNull(details);
        Assert.IsTrue(details.Errors.ContainsKey("messageId"));
    }

    [TestMethod]
    public void Request_BindsRatingAsStringAndRejectsInvalidValues()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        Assert.AreEqual(
            FeedbackRating.NotHelpful,
            JsonSerializer.Deserialize<SetMessageFeedbackRequest>("""{"rating":"NotHelpful"}""", options)!.Rating);
        Assert.IsNull(JsonSerializer.Deserialize<SetMessageFeedbackRequest>("{}", options)!.Rating);
        Assert.ThrowsExactly<JsonException>(
            () => JsonSerializer.Deserialize<SetMessageFeedbackRequest>("""{"rating":"Meh"}""", options));
    }

    [TestMethod]
    public async Task Swagger_ListsFeedbackOperationsWithStringRatings()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ServiceBus:DocumentImportWorkerEnabled"] = "false",
                    ["ApplicationInsights:ConnectionString"] = ""
                }));
        });
        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

        var swagger = await client.GetFromJsonAsync<JsonElement>("/swagger/v1/swagger.json");

        var path = swagger.GetProperty("paths")
            .GetProperty("/api/conversations/{conversationId}/messages/{messageId}/feedback");
        Assert.IsTrue(path.TryGetProperty("put", out _));
        Assert.IsTrue(path.TryGetProperty("get", out _));
        var rating = swagger.GetProperty("components").GetProperty("schemas")
            .GetProperty("FeedbackRating");
        CollectionAssert.AreEqual(
            new[] { "Helpful", "NotHelpful" },
            rating.GetProperty("enum").EnumerateArray().Select(value => value.GetString()).ToArray());
    }

    private static SetMessageFeedbackRequest Request(FeedbackRating rating) => new() { Rating = rating };

    private sealed class Fixture
    {
        public required ApplicationDbContext DbContext { get; init; }
        public required MessageFeedbackService Service { get; init; }
        public required RecordingAuditEventWriter Audit { get; init; }
        public required User Owner { get; init; }
        public required Conversation Conversation { get; init; }
        public required ConversationMessage UserMessage { get; init; }
        public required ConversationMessage AssistantMessage { get; init; }

        public static async Task<Fixture> CreateAsync(
            bool currentUserOwnsConversation = true,
            bool currentUserActive = true,
            string ownerTenant = Tenant)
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
                IsActive = currentUserActive
            };
            var owner = currentUserOwnsConversation
                ? currentUser
                : new User { EntraObjectId = Guid.NewGuid().ToString("N"), TenantId = ownerTenant };
            var conversation = new Conversation { Title = "question", UserId = owner.Id };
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
                Content = "answer"
            };
            dbContext.Users.AddRange(currentUser, owner);
            dbContext.Conversations.Add(conversation);
            dbContext.ConversationMessages.AddRange(userMessage, assistantMessage);
            await dbContext.SaveChangesAsync();

            var audit = new RecordingAuditEventWriter();
            return new Fixture
            {
                DbContext = dbContext,
                Service = new MessageFeedbackService(dbContext, new FixedCurrentUserService(currentUser), audit),
                Audit = audit,
                Owner = owner,
                Conversation = conversation,
                UserMessage = userMessage,
                AssistantMessage = assistantMessage
            };
        }
    }

    // The tsvector and pgvector columns are Postgres-only and cannot be mapped by the InMemory provider.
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

    private sealed class StubFeedbackService : IMessageFeedbackService
    {
        public MessageFeedbackResponse? Result { get; set; } = new() { Rating = "Helpful" };
        public Exception? Error { get; set; }

        public Task<MessageFeedbackResponse?> SetAsync(Guid conversationId, Guid messageId, SetMessageFeedbackRequest request, CancellationToken cancellationToken = default) =>
            Error is null ? Task.FromResult(Result) : Task.FromException<MessageFeedbackResponse?>(Error);

        public Task<MessageFeedbackResponse?> GetAsync(Guid conversationId, Guid messageId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result);
    }
}
