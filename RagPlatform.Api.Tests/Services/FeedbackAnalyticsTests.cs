using System.Security.Claims;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using RagPlatform.Api.Contracts.Conversations;
using RagPlatform.Api.Contracts.Identity;
using RagPlatform.Api.Controllers;
using RagPlatform.Api.Data;
using RagPlatform.Api.Models;
using RagPlatform.Api.Services;

namespace RagPlatform.Api.Tests.Services;

[TestClass]
[TestCategory("Unit")]
public sealed class FeedbackAnalyticsTests
{
    private const string Tenant = "tenant-a";

    [TestMethod]
    public async Task GetStatsAsync_NoFeedback_ReturnsZeros()
    {
        var fixture = await Fixture.CreateAsync();

        var stats = await fixture.Service.GetStatsAsync();

        Assert.AreEqual(0, stats.Helpful);
        Assert.AreEqual(0, stats.NotHelpful);
        Assert.AreEqual(0, stats.TotalRatings);
        Assert.AreEqual(0d, stats.HelpfulnessRatio);
    }

    [TestMethod]
    public async Task GetStatsAsync_OnlyHelpful_ReturnsFullRatio()
    {
        var fixture = await Fixture.CreateAsync();
        fixture.AddFeedback(fixture.AssistantMessageIds[0], FeedbackRating.Helpful);
        fixture.AddFeedback(fixture.AssistantMessageIds[1], FeedbackRating.Helpful);
        await fixture.DbContext.SaveChangesAsync();

        var stats = await fixture.Service.GetStatsAsync();

        Assert.AreEqual(2, stats.Helpful);
        Assert.AreEqual(0, stats.NotHelpful);
        Assert.AreEqual(2, stats.TotalRatings);
        Assert.AreEqual(1d, stats.HelpfulnessRatio);
    }

    [TestMethod]
    public async Task GetStatsAsync_OnlyNotHelpful_ReturnsZeroRatio()
    {
        var fixture = await Fixture.CreateAsync();
        fixture.AddFeedback(fixture.AssistantMessageIds[0], FeedbackRating.NotHelpful);
        fixture.AddFeedback(fixture.AssistantMessageIds[1], FeedbackRating.NotHelpful);
        await fixture.DbContext.SaveChangesAsync();

        var stats = await fixture.Service.GetStatsAsync();

        Assert.AreEqual(0, stats.Helpful);
        Assert.AreEqual(2, stats.NotHelpful);
        Assert.AreEqual(2, stats.TotalRatings);
        Assert.AreEqual(0d, stats.HelpfulnessRatio);
    }

    [TestMethod]
    public async Task GetStatsAsync_MixedRatings_CalculatesCountsAndRatio()
    {
        var fixture = await Fixture.CreateAsync();
        fixture.AddFeedback(fixture.AssistantMessageIds[0], FeedbackRating.Helpful);
        fixture.AddFeedback(fixture.AssistantMessageIds[1], FeedbackRating.NotHelpful);
        fixture.AddFeedback(fixture.AssistantMessageIds[2], FeedbackRating.NotHelpful);
        await fixture.DbContext.SaveChangesAsync();

        var stats = await fixture.Service.GetStatsAsync();

        Assert.AreEqual(1, stats.Helpful);
        Assert.AreEqual(2, stats.NotHelpful);
        Assert.AreEqual(3, stats.TotalRatings);
        Assert.AreEqual(1d / 3d, stats.HelpfulnessRatio, 0.0000001);
    }

    [TestMethod]
    public async Task GetStatsAsync_IgnoresOtherUserFeedback()
    {
        var fixture = await Fixture.CreateAsync();
        fixture.AddFeedback(fixture.AssistantMessageIds[0], FeedbackRating.Helpful);
        fixture.AddFeedback(fixture.OtherUserAssistantMessageId, FeedbackRating.NotHelpful);
        await fixture.DbContext.SaveChangesAsync();

        var stats = await fixture.Service.GetStatsAsync();

        Assert.AreEqual(1, stats.Helpful);
        Assert.AreEqual(0, stats.NotHelpful);
        Assert.AreEqual(1, stats.TotalRatings);
        Assert.AreEqual(1d, stats.HelpfulnessRatio);
    }

    [TestMethod]
    public async Task Controller_MapsServiceResultToOk()
    {
        var service = new StubFeedbackAnalyticsService
        {
            Result = new FeedbackStatsResponse
            {
                Helpful = 4,
                NotHelpful = 1,
                TotalRatings = 5,
                HelpfulnessRatio = 0.8d
            }
        };
        var controller = new FeedbackStatsController(service);

        var result = await controller.GetAsync(CancellationToken.None);

        var ok = result.Result as OkObjectResult;
        Assert.IsNotNull(ok);
        var payload = ok.Value as FeedbackStatsResponse;
        Assert.IsNotNull(payload);
        Assert.AreEqual(4, payload.Helpful);
        Assert.AreEqual(0.8d, payload.HelpfulnessRatio);
    }

    [TestMethod]
    public async Task Swagger_ListsFeedbackStatsEndpoint()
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

        var statsPath = swagger.GetProperty("paths").GetProperty("/api/feedback/stats");
        Assert.IsTrue(statsPath.TryGetProperty("get", out var getOperation));
        Assert.AreEqual(
            "FeedbackStatsResponse",
            getOperation.GetProperty("responses").GetProperty("200").GetProperty("content")
                .GetProperty("application/json").GetProperty("schema").GetProperty("$ref").GetString()!
                .Split('/').Last());
    }

    private sealed class Fixture
    {
        public required ApplicationDbContext DbContext { get; init; }
        public required FeedbackAnalyticsService Service { get; init; }
        public required User CurrentUser { get; init; }
        public required Guid[] AssistantMessageIds { get; init; }
        public required Guid OtherUserAssistantMessageId { get; init; }

        public static async Task<Fixture> CreateAsync()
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
            var currentUserConversation = new Conversation { Title = "owner", UserId = currentUser.Id };
            var currentUserMessages = new[]
            {
                new ConversationMessage { ConversationId = currentUserConversation.Id, Role = ConversationMessageRole.Assistant, Content = "answer-1" },
                new ConversationMessage { ConversationId = currentUserConversation.Id, Role = ConversationMessageRole.Assistant, Content = "answer-2" },
                new ConversationMessage { ConversationId = currentUserConversation.Id, Role = ConversationMessageRole.Assistant, Content = "answer-3" }
            };

            var otherUser = new User
            {
                EntraObjectId = Guid.NewGuid().ToString("N"),
                TenantId = Tenant,
                IsActive = true
            };
            var otherConversation = new Conversation { Title = "other", UserId = otherUser.Id };
            var otherMessage = new ConversationMessage
            {
                ConversationId = otherConversation.Id,
                Role = ConversationMessageRole.Assistant,
                Content = "other-answer"
            };

            dbContext.Users.AddRange(currentUser, otherUser);
            dbContext.Conversations.AddRange(currentUserConversation, otherConversation);
            dbContext.ConversationMessages.AddRange(currentUserMessages);
            dbContext.ConversationMessages.Add(otherMessage);
            await dbContext.SaveChangesAsync();

            return new Fixture
            {
                DbContext = dbContext,
                Service = new FeedbackAnalyticsService(dbContext, new FixedCurrentUserService(currentUser)),
                CurrentUser = currentUser,
                AssistantMessageIds = currentUserMessages.Select(message => message.Id).ToArray(),
                OtherUserAssistantMessageId = otherMessage.Id
            };
        }

        public void AddFeedback(Guid messageId, FeedbackRating rating)
        {
            DbContext.MessageFeedback.Add(new MessageFeedback
            {
                ConversationMessageId = messageId,
                Rating = rating
            });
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

    private sealed class StubFeedbackAnalyticsService : IFeedbackAnalyticsService
    {
        public FeedbackStatsResponse Result { get; set; } = new();

        public Task<FeedbackStatsResponse> GetStatsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Result);
    }
}
