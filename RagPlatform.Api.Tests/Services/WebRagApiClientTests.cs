using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using RagPlatform.Web;
using RagPlatform.Web.Api;
using RagPlatform.Web.Api.Contracts;
using RagPlatform.Web.Authentication;

namespace RagPlatform.Api.Tests.Services;

[TestClass]
[TestCategory("Unit")]
public sealed class WebRagApiClientTests
{
    private static readonly Guid ConversationId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid MessageId = Guid.Parse("20000000-0000-0000-0000-000000000001");

    [TestMethod]
    public async Task QueryAsync_SendsBearerAndReturnsAnswerWithIdsAndCitations()
    {
        var handler = new RecordingHandler(_ => JsonResponse(new
        {
            conversationId = ConversationId,
            messageId = MessageId,
            answer = "Supported answer [1].",
            answerSource = (string?)null,
            citations = new[] { new { citationNumber = 1, sourceName = "source.txt", excerpt = "Evidence" } }
        }));
        var client = CreateClient(handler, "user-token");

        var result = await client.QueryAsync(new RagQueryRequest("question", ConversationId: ConversationId));

        Assert.AreEqual(HttpMethod.Post, handler.Method);
        Assert.AreEqual("/api/rag/query", handler.Uri!.AbsolutePath);
        Assert.AreEqual("Bearer", handler.AuthorizationScheme);
        Assert.AreEqual("user-token", handler.AuthorizationParameter);
        using var request = JsonDocument.Parse(handler.Body!);
        Assert.AreEqual("question", request.RootElement.GetProperty("query").GetString());
        Assert.AreEqual(5, request.RootElement.GetProperty("topK").GetInt32());
        Assert.AreEqual(ConversationId, request.RootElement.GetProperty("conversationId").GetGuid());
        Assert.AreEqual(ConversationId, result.ConversationId);
        Assert.AreEqual(MessageId, result.MessageId);
        Assert.AreEqual("Supported answer [1].", result.Answer);
        Assert.AreEqual("source.txt", result.Citations.Single().SourceName);
    }

    [TestMethod]
    public async Task QueryAsync_ModelKnowledge_ReturnsSourceAndEmptyCitations()
    {
        var handler = new RecordingHandler(_ => JsonResponse(new
        {
            conversationId = ConversationId, messageId = MessageId, answer = "Helsinki.",
            answerSource = "ModelKnowledge", citations = Array.Empty<object>()
        }));
        var client = CreateClient(handler, "user-token");

        var result = await client.QueryAsync(new RagQueryRequest("question"));

        Assert.AreEqual("ModelKnowledge", result.AnswerSource);
        Assert.AreEqual(0, result.Citations.Count);
        Assert.AreEqual(MessageId, result.MessageId);
    }

    [TestMethod]
    public async Task SetFeedbackAsync_UsesReturnedIdsAndStringRating()
    {
        var handler = new RecordingHandler(_ => JsonResponse(new
        {
            conversationId = ConversationId, messageId = MessageId, rating = "NotHelpful"
        }));
        var client = CreateClient(handler, "user-token");

        var result = await client.SetFeedbackAsync(ConversationId, MessageId, FeedbackRating.NotHelpful);

        Assert.AreEqual(HttpMethod.Put, handler.Method);
        Assert.AreEqual($"/api/conversations/{ConversationId}/messages/{MessageId}/feedback", handler.Uri!.AbsolutePath);
        using var request = JsonDocument.Parse(handler.Body!);
        Assert.AreEqual("NotHelpful", request.RootElement.GetProperty("rating").GetString());
        Assert.AreEqual("NotHelpful", result.Rating);
    }

    [TestMethod]
    public async Task GetFeedbackStatsAsync_ReturnsAggregatedCounts()
    {
        var handler = new RecordingHandler(_ => JsonResponse(new
        {
            helpful = 4,
            notHelpful = 1,
            totalRatings = 5,
            helpfulnessRatio = 0.8d
        }));
        var client = CreateClient(handler, "user-token");

        var result = await client.GetFeedbackStatsAsync();

        Assert.AreEqual(HttpMethod.Get, handler.Method);
        Assert.AreEqual("/api/feedback/stats", handler.Uri!.AbsolutePath);
        Assert.IsNull(handler.Body);
        Assert.AreEqual(4, result.Helpful);
        Assert.AreEqual(1, result.NotHelpful);
        Assert.AreEqual(5, result.TotalRatings);
        Assert.AreEqual(0.8d, result.HelpfulnessRatio);
    }

    [TestMethod]
    public async Task GetFeedbackStatsAsync_InvalidStatsResponse_IsRejected()
    {
        var handler = new RecordingHandler(_ => JsonResponse(new
        {
            helpful = 4,
            notHelpful = 1,
            totalRatings = 1,
            helpfulnessRatio = 4d
        }));
        var client = CreateClient(handler, "user-token");

        var error = await Assert.ThrowsExactlyAsync<RagApiException>(() => client.GetFeedbackStatsAsync());

        StringAssert.Contains(error.Message, "invalid feedback stats response");
    }

    [TestMethod]
    public async Task GetConversationsAsync_ReturnsRecentConversations()
    {
        var firstId = Guid.Parse("40000000-0000-0000-0000-000000000001");
        var secondId = Guid.Parse("40000000-0000-0000-0000-000000000002");
        var handler = new RecordingHandler(_ => JsonResponse(new[]
        {
            new
            {
                id = firstId,
                title = "Finland capital question",
                createdAtUtc = DateTime.UtcNow.AddMinutes(-10),
                updatedAtUtc = DateTime.UtcNow.AddMinutes(-1)
            },
            new
            {
                id = secondId,
                title = "Sweden capital follow-up",
                createdAtUtc = DateTime.UtcNow.AddMinutes(-8),
                updatedAtUtc = DateTime.UtcNow
            }
        }));
        var client = CreateClient(handler, "user-token");

        var result = await client.GetConversationsAsync();

        Assert.AreEqual(HttpMethod.Get, handler.Method);
        Assert.AreEqual("/api/conversations", handler.Uri!.AbsolutePath);
        Assert.AreEqual(2, result.Count);
        Assert.AreEqual("Finland capital question", result[0].Title);
    }

    [TestMethod]
    public async Task GetConversationsAsync_InvalidConversationData_IsRejected()
    {
        var handler = new RecordingHandler(_ => JsonResponse(new[]
        {
            new
            {
                id = Guid.Empty,
                title = "Bad",
                createdAtUtc = DateTime.UtcNow,
                updatedAtUtc = DateTime.UtcNow
            }
        }));
        var client = CreateClient(handler, "user-token");

        var error = await Assert.ThrowsExactlyAsync<RagApiException>(() => client.GetConversationsAsync());

        StringAssert.Contains(error.Message, "invalid conversations response");
    }

    [TestMethod]
    public async Task GetConversationMessagesAsync_ReturnsChronologicalConversationHistory()
    {
        var userMessageId = Guid.Parse("30000000-0000-0000-0000-000000000001");
        var assistantMessageId = Guid.Parse("30000000-0000-0000-0000-000000000002");
        var handler = new RecordingHandler(_ => JsonResponse(new[]
        {
            new
            {
                id = userMessageId,
                conversationId = ConversationId,
                role = "User",
                content = "What is the capital of Finland?",
                citations = Array.Empty<object>(),
                createdAtUtc = DateTime.UtcNow
            },
            new
            {
                id = assistantMessageId,
                conversationId = ConversationId,
                role = "Assistant",
                content = "Helsinki.",
                citations = new object[] { new { citationNumber = 1, sourceName = "source.txt", excerpt = "Evidence" } },
                createdAtUtc = DateTime.UtcNow.AddMilliseconds(1)
            }
        }));
        var client = CreateClient(handler, "user-token");

        var result = await client.GetConversationMessagesAsync(ConversationId);

        Assert.AreEqual(HttpMethod.Get, handler.Method);
        Assert.AreEqual($"/api/conversations/{ConversationId}/messages", handler.Uri!.AbsolutePath);
        Assert.AreEqual(2, result.Count);
        Assert.AreEqual("User", result[0].Role);
        Assert.AreEqual("Assistant", result[1].Role);
        Assert.AreEqual("source.txt", result[1].Citations.Single().SourceName);
    }

    [TestMethod]
    public async Task GetConversationMessagesAsync_InvalidConversationHistory_IsRejected()
    {
        var handler = new RecordingHandler(_ => JsonResponse(new[]
        {
            new
            {
                id = Guid.Empty,
                conversationId = ConversationId,
                role = "Assistant",
                content = "answer",
                citations = Array.Empty<object>(),
                createdAtUtc = DateTime.UtcNow
            }
        }));
        var client = CreateClient(handler, "user-token");

        var error = await Assert.ThrowsExactlyAsync<RagApiException>(() => client.GetConversationMessagesAsync(ConversationId));

        StringAssert.Contains(error.Message, "invalid conversation history response");
    }

    [TestMethod]
    public async Task GetConversationMessagesAsync_EmptyHistory_ReturnsEmptyList()
    {
        var handler = new RecordingHandler(_ => JsonResponse(Array.Empty<object>()));
        var client = CreateClient(handler, "user-token");

        var result = await client.GetConversationMessagesAsync(ConversationId);

        Assert.AreEqual(0, result.Count);
    }

    [TestMethod]
    public async Task DeleteConversationAsync_SendsDeleteAndAcceptsNoContent()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.NoContent));
        var client = CreateClient(handler, "user-token");

        await client.DeleteConversationAsync(ConversationId);

        Assert.AreEqual(HttpMethod.Delete, handler.Method);
        Assert.AreEqual($"/api/conversations/{ConversationId}", handler.Uri!.AbsolutePath);
        Assert.AreEqual("Bearer", handler.AuthorizationScheme);
        Assert.AreEqual("user-token", handler.AuthorizationParameter);
        Assert.IsNull(handler.Body);
    }

    [TestMethod]
    public async Task DeleteConversationAsync_Forbidden_ReturnsOwnershipError()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden)
        {
            Content = new StringContent("sensitive authorization detail")
        });
        var client = CreateClient(handler, "user-token");

        var error = await Assert.ThrowsExactlyAsync<RagApiException>(() => client.DeleteConversationAsync(ConversationId));

        StringAssert.Contains(error.Message, "only delete conversations that you own");
        Assert.IsFalse(error.Message.Contains("sensitive authorization detail", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task DeleteConversationAsync_NotFound_ReturnsSafeNotFoundError()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = new StringContent("sensitive not-found detail")
        });
        var client = CreateClient(handler, "user-token");

        var error = await Assert.ThrowsExactlyAsync<RagApiException>(() => client.DeleteConversationAsync(ConversationId));

        StringAssert.Contains(error.Message, "not found or is not accessible");
        Assert.IsFalse(error.Message.Contains("sensitive not-found detail", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task QueryAsync_WithoutToken_DoesNotSendRequest()
    {
        var handler = new RecordingHandler(_ => JsonResponse(new { }));
        var client = CreateClient(handler, null);

        var error = await Assert.ThrowsExactlyAsync<RagApiException>(() => client.QueryAsync(new RagQueryRequest("question")));

        StringAssert.Contains(error.Message, "token is required");
        Assert.IsNull(handler.Method);
    }

    [TestMethod]
    public async Task QueryAsync_Unauthorized_ReturnsSafeError()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized)
        {
            Content = new StringContent("sensitive server detail")
        });
        var client = CreateClient(handler, "user-token");

        var error = await Assert.ThrowsExactlyAsync<RagApiException>(() => client.QueryAsync(new RagQueryRequest("question")));

        StringAssert.Contains(error.Message, "rejected the access token");
        Assert.IsFalse(error.Message.Contains("sensitive server detail", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task QueryAsync_InvalidResponse_IsRejected()
    {
        var handler = new RecordingHandler(_ => JsonResponse(new { conversationId = ConversationId, answer = "answer", citations = Array.Empty<object>() }));
        var client = CreateClient(handler, "user-token");

        var error = await Assert.ThrowsExactlyAsync<RagApiException>(() => client.QueryAsync(new RagQueryRequest("question")));

        StringAssert.Contains(error.Message, "invalid answer response");
    }

    [TestMethod]
    public async Task QueryAsync_MalformedJson_ReturnsSafeError()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{invalid", Encoding.UTF8, "application/json")
        });
        var client = CreateClient(handler, "user-token");

        var error = await Assert.ThrowsExactlyAsync<RagApiException>(() => client.QueryAsync(new RagQueryRequest("question")));

        StringAssert.Contains(error.Message, "invalid response");
    }

    [TestMethod]
    public async Task QueryAsync_NetworkFailure_ReturnsSafeError()
    {
        var handler = new RecordingHandler(_ => throw new HttpRequestException("internal network details"));
        var client = CreateClient(handler, "user-token");

        var error = await Assert.ThrowsExactlyAsync<RagApiException>(() => client.QueryAsync(new RagQueryRequest("question")));

        StringAssert.Contains(error.Message, "Unable to reach the API");
        Assert.IsFalse(error.Message.Contains("internal network details", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task SetFeedbackAsync_MismatchedMessage_IsRejected()
    {
        var handler = new RecordingHandler(_ => JsonResponse(new { conversationId = ConversationId, messageId = Guid.NewGuid(), rating = "Helpful" }));
        var client = CreateClient(handler, "user-token");

        await Assert.ThrowsExactlyAsync<RagApiException>(() => client.SetFeedbackAsync(ConversationId, MessageId, FeedbackRating.Helpful));
    }

    [TestMethod]
    public async Task ManualTokenProvider_IsInstanceScopedAndCanClear()
    {
        var first = new ManualApiAccessTokenProvider();
        var second = new ManualApiAccessTokenProvider();
        first.SetToken("user-token");

        Assert.AreEqual("user-token", await first.GetAccessTokenAsync());
        Assert.IsNull(await second.GetAccessTokenAsync());
        first.Clear();
        Assert.IsNull(await first.GetAccessTokenAsync());
    }

    [TestMethod]
    public void ManualTokenProvider_RejectsInvalidTokens()
    {
        var provider = new ManualApiAccessTokenProvider();

        Assert.ThrowsExactly<ArgumentException>(() => provider.SetToken("token\r\nheader"));
        Assert.IsFalse(provider.HasToken);
    }

    [TestMethod]
    public void ApiEndpoint_RejectsUnsafeOrigins()
    {
        Assert.AreEqual("http://localhost:5172/", ApiEndpoint.Parse("http://localhost:5172").ToString());
        Assert.AreEqual("https://api.example.test/", ApiEndpoint.Parse("https://api.example.test").ToString());
        Assert.ThrowsExactly<InvalidOperationException>(() => ApiEndpoint.Parse("http://api.example.test"));
        Assert.ThrowsExactly<InvalidOperationException>(() => ApiEndpoint.Parse("https://api.example.test/path"));
        Assert.ThrowsExactly<InvalidOperationException>(() => ApiEndpoint.Parse("https://user:pass@api.example.test"));
    }

    private static RagApiClient CreateClient(RecordingHandler handler, string? token)
    {
        var provider = new ManualApiAccessTokenProvider();
        if (token is not null) provider.SetToken(token);
        return new RagApiClient(
            new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5172") },
            provider,
            NullLogger<RagApiClient>.Instance,
            Microsoft.Extensions.Options.Options.Create(new ConversationDiagnosticsOptions { EnableConversationDiagnostics = false }).Value);
    }

    private static HttpResponseMessage JsonResponse(object value) => new(HttpStatusCode.OK) { Content = JsonContent.Create(value) };

    private sealed class RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public HttpMethod? Method { get; private set; }
        public Uri? Uri { get; private set; }
        public string? AuthorizationScheme { get; private set; }
        public string? AuthorizationParameter { get; private set; }
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Method = request.Method;
            Uri = request.RequestUri;
            AuthorizationScheme = request.Headers.Authorization?.Scheme;
            AuthorizationParameter = request.Headers.Authorization?.Parameter;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return respond(request);
        }
    }
}
