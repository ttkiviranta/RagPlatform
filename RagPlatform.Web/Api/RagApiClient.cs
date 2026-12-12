using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using RagPlatform.Web.Api.Contracts;
using RagPlatform.Web.Authentication;

namespace RagPlatform.Web.Api;

public sealed class RagApiClient(
    HttpClient client,
    IApiAccessTokenProvider tokenProvider,
    ILogger<RagApiClient> logger,
    ConversationDiagnosticsOptions diagnosticsOptions)
{
    public async Task<IReadOnlyList<ConversationSummaryResponse>> GetConversationsAsync(CancellationToken cancellationToken = default)
    {
        var response = await SendAsync<List<ConversationSummaryResponse>>(HttpMethod.Get, "api/conversations", payload: null, cancellationToken);
        if (response.Any(conversation =>
                conversation.Id == Guid.Empty
                || conversation.Title is null
                || conversation.UpdatedAtUtc < conversation.CreatedAtUtc))
        {
            throw new RagApiException("The API returned an invalid conversations response.");
        }

        return response;
    }

    public async Task<RagQueryResponse> QueryAsync(RagQueryRequest request, CancellationToken cancellationToken = default)
    {
        var response = await SendAsync<RagQueryResponse>(HttpMethod.Post, "api/rag/query", request, cancellationToken);
        if (response.ConversationId == Guid.Empty || response.MessageId == Guid.Empty ||
            string.IsNullOrWhiteSpace(response.Answer) || response.Citations is null)
        {
            throw new RagApiException("The API returned an invalid answer response.");
        }

        return response;
    }

    public async Task<IReadOnlyList<ConversationMessageResponse>> GetConversationMessagesAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        if (diagnosticsOptions.EnableConversationDiagnostics)
        {
            logger.LogInformation("[Diag] Inside RagApiClient.GetConversationMessagesAsync. ConversationId={ConversationId}", conversationId);
        }

        if (conversationId == Guid.Empty)
        {
            throw new ArgumentException("A conversation ID is required.", nameof(conversationId));
        }

        var response = await SendAsync<List<ConversationMessageResponse>>(HttpMethod.Get,
            $"api/conversations/{conversationId}/messages",
            payload: null,
            cancellationToken);

        if (response.Any(message =>
                message.Id == Guid.Empty
                || message.ConversationId != conversationId
                || string.IsNullOrWhiteSpace(message.Role)
                || message.Content is null
                || message.Citations is null))
        {
            throw new RagApiException("The API returned an invalid conversation history response.");
        }

        return response;
    }

    public async Task DeleteConversationAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        if (conversationId == Guid.Empty)
        {
            throw new ArgumentException("A conversation ID is required.", nameof(conversationId));
        }

        var token = await tokenProvider.GetAccessTokenAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new RagApiException("An API access token is required. Add one before submitting a request.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Delete, $"api/conversations/{conversationId}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return;
            }

            throw new RagApiException(response.StatusCode switch
            {
                HttpStatusCode.Unauthorized => "The API rejected the access token. Sign in again or check your API access and try again.",
                HttpStatusCode.Forbidden => "You can only delete conversations that you own.",
                HttpStatusCode.NotFound => "The requested conversation was not found or is not accessible.",
                HttpStatusCode.BadRequest => "The API rejected the request. Check the conversation and try again.",
                HttpStatusCode.TooManyRequests => "The API is busy. Please try again later.",
                _ => $"The API request failed (HTTP {(int)response.StatusCode})."
            });
        }
        catch (HttpRequestException)
        {
            throw new RagApiException("Unable to reach the API. Check its address and availability.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new RagApiException("The API request timed out. Please try again.");
        }
    }

    public async Task<FeedbackResponse> SetFeedbackAsync(Guid conversationId, Guid messageId, FeedbackRating rating, CancellationToken cancellationToken = default)
    {
        if (conversationId == Guid.Empty || messageId == Guid.Empty || !Enum.IsDefined(rating))
        {
            throw new ArgumentException("A conversation ID, message ID, and valid rating are required.");
        }

        var response = await SendAsync<FeedbackResponse>(HttpMethod.Put,
            $"api/conversations/{conversationId}/messages/{messageId}/feedback",
            new SetFeedbackRequest(rating.ToString()), cancellationToken);
        if (response.ConversationId != conversationId || response.MessageId != messageId || response.Rating != rating.ToString())
        {
            throw new RagApiException("The API returned an invalid feedback response.");
        }

        return response;
    }

    public async Task<FeedbackStatsResponse> GetFeedbackStatsAsync(CancellationToken cancellationToken = default)
    {
        var response = await SendAsync<FeedbackStatsResponse>(HttpMethod.Get, "api/feedback/stats", payload: null, cancellationToken);
        if (response.Helpful < 0 || response.NotHelpful < 0 || response.TotalRatings < 0 ||
            response.TotalRatings != response.Helpful + response.NotHelpful ||
            response.HelpfulnessRatio < 0d || response.HelpfulnessRatio > 1d)
        {
            throw new RagApiException("The API returned an invalid feedback stats response.");
        }

        return response;
    }

    private async Task<T> SendAsync<T>(HttpMethod method, string path, object? payload, CancellationToken cancellationToken)
    {
        if (diagnosticsOptions.EnableConversationDiagnostics)
        {
            logger.LogInformation("[Diag] Before tokenProvider.GetAccessTokenAsync. Method={Method}, Path={Path}", method.Method, path);
        }

        var token = await tokenProvider.GetAccessTokenAsync(cancellationToken);
        if (diagnosticsOptions.EnableConversationDiagnostics)
        {
            logger.LogInformation("[Diag] After tokenProvider.GetAccessTokenAsync. Method={Method}, Path={Path}, HasToken={HasToken}",
                method.Method,
                path,
                !string.IsNullOrWhiteSpace(token));
        }

        if (string.IsNullOrWhiteSpace(token))
        {
            throw new RagApiException("An API access token is required. Add one before submitting a request.");
        }

        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (payload is not null)
        {
            request.Content = JsonContent.Create(payload);
        }
        try
        {
            if (diagnosticsOptions.EnableConversationDiagnostics)
            {
                logger.LogInformation("[Diag] Before HttpClient.SendAsync. Method={Method}, Path={Path}", method.Method, path);
            }

            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (diagnosticsOptions.EnableConversationDiagnostics)
            {
                logger.LogInformation("[Diag] After HttpClient.SendAsync. Method={Method}, Path={Path}, StatusCode={StatusCode}",
                    method.Method,
                    path,
                    (int)response.StatusCode);
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new RagApiException(response.StatusCode switch
                {
                    HttpStatusCode.Unauthorized => "The API rejected the access token. Sign in again or check your API access and try again.",
                    HttpStatusCode.Forbidden => "The current user is not allowed to perform this action.",
                    HttpStatusCode.NotFound => "The requested conversation or message was not found or is not accessible.",
                    HttpStatusCode.BadRequest => "The API rejected the request. Check the question and try again.",
                    HttpStatusCode.TooManyRequests => "The API is busy. Please try again later.",
                    _ => $"The API request failed (HTTP {(int)response.StatusCode})."
                });
            }

            var result = await response.Content.ReadFromJsonAsync<T>(cancellationToken: cancellationToken);
            return result ?? throw new RagApiException("The API returned an empty response.");
        }
        catch (HttpRequestException)
        {
            throw new RagApiException("Unable to reach the API. Check its address and availability.");
        }
        catch (JsonException)
        {
            throw new RagApiException("The API returned an invalid response.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new RagApiException("The API request timed out. Please try again.");
        }
    }
}
