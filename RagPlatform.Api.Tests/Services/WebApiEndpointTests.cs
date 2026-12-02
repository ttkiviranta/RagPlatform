using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RagPlatform.Web.Api;

namespace RagPlatform.Api.Tests.Services;

[TestClass]
[TestCategory("Unit")]
public sealed class WebApiEndpointTests
{
    private const string RemoteHttp = "http://172.18.6.42:5172";

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    public void Parse_RemoteHttp_RejectsUnlessDevelopmentAndOptedIn(bool isDevelopment, bool enabled)
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => ApiEndpoint.Parse(RemoteHttp, isDevelopment, enabled));
    }

    [TestMethod]
    public void Parse_RemoteHttp_AllowsExplicitDevelopmentOptIn()
    {
        var uri = ApiEndpoint.Parse(RemoteHttp, isDevelopment: true, allowInsecureRemoteHttp: true);

        Assert.AreEqual("http://172.18.6.42:5172/", uri.AbsoluteUri);
        Assert.IsTrue(ApiEndpoint.IsInsecureRemoteHttp(uri));
    }

    [TestMethod]
    [DataRow("http://172.18.6.42:5172/path")]
    [DataRow("http://172.18.6.42:5172/?query=value")]
    [DataRow("http://172.18.6.42:5172/#fragment")]
    [DataRow("http://user@172.18.6.42:5172")]
    [DataRow("ftp://172.18.6.42:5172")]
    [DataRow("")]
    public void Parse_OptIn_StillRejectsInvalidOrigins(string origin)
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => ApiEndpoint.Parse(origin, true, true));
    }

    [TestMethod]
    [DataRow("https://api.example.test", "https://api.example.test/")]
    [DataRow("http://localhost:5172", "http://localhost:5172/")]
    [DataRow("http://127.0.0.1:5172", "http://127.0.0.1:5172/")]
    public void Parse_ExistingSafeOriginsRemainAllowed(string origin, string expected)
    {
        var uri = ApiEndpoint.Parse(origin);

        Assert.AreEqual(expected, uri.AbsoluteUri);
        Assert.IsFalse(ApiEndpoint.IsInsecureRemoteHttp(uri));
    }

    [TestMethod]
    public async Task DevelopmentHost_OptIn_ConfiguresClientAndDisplaysWarning()
    {
        using var factory = CreateFactory("Development", RemoteHttp, true);
        using var client = factory.CreateClient();

        var html = await client.GetStringAsync("/chat");
        var info = factory.Services.GetRequiredService<ApiConnectionInfo>();
        using var apiClient = factory.Services.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(RagApiClient));

        Assert.AreEqual(new Uri(RemoteHttp), info.BaseAddress);
        Assert.AreEqual(new Uri(RemoteHttp), apiClient.BaseAddress);
        StringAssert.Contains(html, "the remote API connection uses HTTP");
        StringAssert.Contains(html, "Bearer tokens, questions, answers and citations can be intercepted or modified");
    }

    [TestMethod]
    [DataRow("Development", null)]
    [DataRow("Development", false)]
    [DataRow("Production", true)]
    [DataRow("Staging", true)]
    public void Host_RejectsRemoteHttpWhenEnvironmentOrOptInIsMissing(string environment, bool? enabled)
    {
        using var factory = CreateFactory(environment, RemoteHttp, enabled);

        Assert.ThrowsExactly<InvalidOperationException>(() => factory.CreateClient());
    }

    [TestMethod]
    [DataRow("https://api.example.test")]
    [DataRow("http://localhost:5172")]
    public void ProductionHost_StillAcceptsSafeOrigins(string origin)
    {
        using var factory = CreateFactory("Production", origin, true);
        using var client = factory.CreateClient();

        Assert.AreEqual(new Uri(origin), factory.Services.GetRequiredService<ApiConnectionInfo>().BaseAddress);
    }

    [TestMethod]
    public async Task DevelopmentHost_LoopbackHttp_DoesNotDisplayRemoteWarning()
    {
        using var factory = CreateFactory("Development", "http://localhost:5172", true);
        using var client = factory.CreateClient();

        var html = await client.GetStringAsync("/chat");

        Assert.IsFalse(html.Contains("the remote API connection uses HTTP", StringComparison.Ordinal));
    }

    private static WebApplicationFactory<ApiConnectionInfo> CreateFactory(string environment, string origin, bool? enabled) =>
        new WebApplicationFactory<ApiConnectionInfo>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Api:BaseUrl"] = origin,
                    ["Api:AllowInsecureRemoteHttp"] = enabled?.ToString()
                }));
        });
}
