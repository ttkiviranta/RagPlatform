using RagPlatform.Web.Api.Contracts;

namespace RagPlatform.Web.Components.Pages;

public static class ConversationDeleteState
{
    public static bool Apply(
        Guid deletedConversationId,
        List<ConversationSummaryResponse> conversations,
        IDictionary<Guid, string> derivedConversationTitles,
        Guid? activeConversationId,
        Guid? conversationId,
        out Guid? nextActiveConversationId,
        out Guid? nextConversationId)
    {
        conversations.RemoveAll(conversation => conversation.Id == deletedConversationId);
        derivedConversationTitles.Remove(deletedConversationId);

        var clearsSelection = activeConversationId == deletedConversationId || conversationId == deletedConversationId;
        nextActiveConversationId = activeConversationId == deletedConversationId ? null : activeConversationId;
        nextConversationId = conversationId == deletedConversationId ? null : conversationId;
        return clearsSelection;
    }
}