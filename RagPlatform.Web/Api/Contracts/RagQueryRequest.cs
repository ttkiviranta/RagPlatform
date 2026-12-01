namespace RagPlatform.Web.Api.Contracts;

public sealed record RagQueryRequest(string Query, int TopK = 5, Guid? ConversationId = null);
