using RagPlatform.Web.Api.Contracts;
using RagPlatform.Web.Components.Pages;

namespace RagPlatform.Api.Tests.Services;

[TestClass]
[TestCategory("Unit")]
public sealed class ChatConversationDeleteStateTests
{
    [TestMethod]
    public void Apply_WhenDeletingActiveConversation_ClearsSelection()
    {
        var firstId = Guid.Parse("51000000-0000-0000-0000-000000000001");
        var secondId = Guid.Parse("51000000-0000-0000-0000-000000000002");
        var conversations = new List<ConversationSummaryResponse>
        {
            new() { Id = firstId, Title = "First" },
            new() { Id = secondId, Title = "Second" }
        };
        var derivedTitles = new Dictionary<Guid, string> { [firstId] = "First" };

        var clearsSelection = ConversationDeleteState.Apply(
            firstId,
            conversations,
            derivedTitles,
            activeConversationId: firstId,
            conversationId: firstId,
            out var nextActiveConversationId,
            out var nextConversationId);

        Assert.IsTrue(clearsSelection);
        Assert.IsNull(nextActiveConversationId);
        Assert.IsNull(nextConversationId);
        Assert.AreEqual(1, conversations.Count);
        Assert.AreEqual(secondId, conversations[0].Id);
        Assert.IsFalse(derivedTitles.ContainsKey(firstId));
    }

    [TestMethod]
    public void Apply_WhenDeletingNonActiveConversation_RefreshesSidebarButKeepsSelection()
    {
        var firstId = Guid.Parse("52000000-0000-0000-0000-000000000001");
        var secondId = Guid.Parse("52000000-0000-0000-0000-000000000002");
        var conversations = new List<ConversationSummaryResponse>
        {
            new() { Id = firstId, Title = "First" },
            new() { Id = secondId, Title = "Second" }
        };
        var derivedTitles = new Dictionary<Guid, string> { [secondId] = "Second" };

        var clearsSelection = ConversationDeleteState.Apply(
            secondId,
            conversations,
            derivedTitles,
            activeConversationId: firstId,
            conversationId: firstId,
            out var nextActiveConversationId,
            out var nextConversationId);

        Assert.IsFalse(clearsSelection);
        Assert.AreEqual(firstId, nextActiveConversationId);
        Assert.AreEqual(firstId, nextConversationId);
        Assert.AreEqual(1, conversations.Count);
        Assert.AreEqual(firstId, conversations[0].Id);
        Assert.IsFalse(derivedTitles.ContainsKey(secondId));
    }
}