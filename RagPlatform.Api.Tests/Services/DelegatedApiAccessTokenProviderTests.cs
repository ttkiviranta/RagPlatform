using System.Reflection;
using System.Security.Claims;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Identity.Client;
using Microsoft.Identity.Web;
using RagPlatform.Web;
using RagPlatform.Web.Api;
using RagPlatform.Web.Authentication;

namespace RagPlatform.Api.Tests.Services;

[TestClass]
[TestCategory("Unit")]
public sealed class DelegatedApiAccessTokenProviderTests
{
    private const string Scope = "api://example/access_as_user";

    [TestMethod]
    public async Task Acquire_PrefersHttpContextPrincipalScopeAndCancellationToken()
    {
        var acquisition = DispatchProxy.Create<ITokenAcquisition, AcquisitionProxy>();
        var proxy = (AcquisitionProxy)acquisition;
        var user = CreateUser("first");
        var state = new TestAuthenticationStateProvider(user);
        using var services = new ServiceCollection().AddSingleton(acquisition).BuildServiceProvider();
        var provider = CreateProvider(state, services, user);
        using var cancellation = new CancellationTokenSource();

        var token = await provider.GetAccessTokenAsync(cancellation.Token);

        Assert.AreEqual("token-first", token);
        Assert.AreEqual(OpenIdConnectDefaults.AuthenticationScheme, proxy.AuthenticationScheme);
        Assert.AreSame(user, proxy.User);
        CollectionAssert.AreEqual(new[] { Scope }, proxy.Scopes);
        Assert.AreEqual(cancellation.Token, proxy.CancellationToken);

        var second = CreateUser("second");
        state.User = second;
        Assert.AreEqual("token-first", await provider.GetAccessTokenAsync());
        Assert.AreSame(user, proxy.User);
    }

    [TestMethod]
    public async Task AnonymousUser_RequiresSignInWithoutAcquisition()
    {
        using var services = new ServiceCollection().BuildServiceProvider();
        var provider = CreateProvider(new TestAuthenticationStateProvider(new ClaimsPrincipal()), services, null);

        var error = await Assert.ThrowsExactlyAsync<RagApiException>(async () => await provider.GetAccessTokenAsync());

        StringAssert.Contains(error.Message, "Sign in");
    }

    [TestMethod]
    public async Task ConsentRequired_ReportsActionableError()
    {
        var acquisition = DispatchProxy.Create<ITokenAcquisition, AcquisitionProxy>();
        ((AcquisitionProxy)acquisition).Failure = new MsalUiRequiredException("consent_required", "test");
        using var services = new ServiceCollection().AddSingleton(acquisition).BuildServiceProvider();
        var user = CreateUser("first");
        var provider = CreateProvider(new TestAuthenticationStateProvider(user), services, user);

        var error = await Assert.ThrowsExactlyAsync<RagApiException>(async () => await provider.GetAccessTokenAsync());

        StringAssert.Contains(error.Message, "consent");
        StringAssert.Contains(error.Message, "Sign in again");
    }

    [TestMethod]
    public async Task Client_SendsDelegatedTokenAndDoesNotFallbackOnConsentFailure()
    {
        var acquisition = DispatchProxy.Create<ITokenAcquisition, AcquisitionProxy>();
        var proxy = (AcquisitionProxy)acquisition;
        using var services = new ServiceCollection().AddSingleton(acquisition).BuildServiceProvider();
        var user = CreateUser("first");
        var provider = CreateProvider(new TestAuthenticationStateProvider(user), services, user);
        var handler = new RecordingHandler();
        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://api.example.test") };
        var client = new RagApiClient(
            httpClient,
            provider,
            NullLogger<RagApiClient>.Instance,
            Microsoft.Extensions.Options.Options.Create(new ConversationDiagnosticsOptions { EnableConversationDiagnostics = false }).Value);

        await client.GetFeedbackStatsAsync();

        Assert.AreEqual("Bearer", handler.Scheme);
        Assert.AreEqual("token-first", handler.Token);
        Assert.AreEqual(1, handler.RequestCount);

        proxy.Failure = new MsalUiRequiredException("consent_required", "test");
        await Assert.ThrowsExactlyAsync<RagApiException>(() => client.GetFeedbackStatsAsync());
        Assert.AreEqual(1, handler.RequestCount);
    }

    [TestMethod]
    public async Task RemoteHttp_IsRejectedBeforeAcquisition()
    {
        using var services = new ServiceCollection().BuildServiceProvider();
        var user = CreateUser("first");
        var provider = CreateProvider(new TestAuthenticationStateProvider(user), services, user,
            "http://example.test:5172");

        var error = await Assert.ThrowsExactlyAsync<RagApiException>(async () => await provider.GetAccessTokenAsync());

        StringAssert.Contains(error.Message, "requires HTTPS");
    }

    [TestMethod]
    public async Task UnconfiguredSignIn_ReportsConfigurationError()
    {
        using var services = new ServiceCollection().BuildServiceProvider();
        var provider = new DelegatedApiAccessTokenProvider(
            new TestAuthenticationStateProvider(CreateUser("first")),
            new HttpContextAccessor(), services,
            new ApiTokenSettings(false, Scope), new WebSignInSettings(false),
            new ApiConnectionInfo(new Uri("https://api.example.test")),
            NullLogger<DelegatedApiAccessTokenProvider>.Instance);

        var error = await Assert.ThrowsExactlyAsync<RagApiException>(async () => await provider.GetAccessTokenAsync());

        StringAssert.Contains(error.Message, "not configured");
    }

    [TestMethod]
    public async Task CancelledRequest_DoesNotAcquireToken()
    {
        using var services = new ServiceCollection().BuildServiceProvider();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var user = CreateUser("first");
        var provider = CreateProvider(new TestAuthenticationStateProvider(user), services, user);

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(async () =>
            await provider.GetAccessTokenAsync(cancellation.Token));
    }

    [TestMethod]
    public async Task IdentityServiceFailure_DoesNotExposeProviderDetails()
    {
        var acquisition = DispatchProxy.Create<ITokenAcquisition, AcquisitionProxy>();
        ((AcquisitionProxy)acquisition).Failure = new MsalServiceException("test_error", "sensitive detail");
        using var services = new ServiceCollection().AddSingleton(acquisition).BuildServiceProvider();
        var user = CreateUser("first");
        var provider = CreateProvider(new TestAuthenticationStateProvider(user), services, user);

        var error = await Assert.ThrowsExactlyAsync<RagApiException>(async () => await provider.GetAccessTokenAsync());

        StringAssert.Contains(error.Message, "Unable to obtain API access");
        Assert.IsFalse(error.Message.Contains("sensitive detail", StringComparison.Ordinal));
    }

    [TestMethod]
    public void ManualMode_IsRestrictedToDevelopment()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Api:TokenMode"] = "Manual"
        }).Build();

        Assert.IsTrue(ApiTokenSettings.FromConfiguration(config, true).UseManualToken);
        Assert.ThrowsExactly<InvalidOperationException>(() => ApiTokenSettings.FromConfiguration(config, false));
    }

    [TestMethod]
    public void DelegatedMode_RequiresOneScope()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Api:Scope"] = "scope1 scope2"
        }).Build();

        Assert.ThrowsExactly<InvalidOperationException>(() => ApiTokenSettings.FromConfiguration(config, true));
    }

    private static DelegatedApiAccessTokenProvider CreateProvider(AuthenticationStateProvider state,
        IServiceProvider services, ClaimsPrincipal? httpContextUser, string origin = "https://api.example.test") =>
        new(state, CreateHttpContextAccessor(httpContextUser), services, new ApiTokenSettings(false, Scope), new WebSignInSettings(true),
            new ApiConnectionInfo(new Uri(origin)), NullLogger<DelegatedApiAccessTokenProvider>.Instance);

    private static IHttpContextAccessor CreateHttpContextAccessor(ClaimsPrincipal? user)
    {
        if (user is null)
        {
            return new HttpContextAccessor();
        }

        var context = new DefaultHttpContext { User = user };
        return new HttpContextAccessor { HttpContext = context };
    }

    private static ClaimsPrincipal CreateUser(string name) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.Name, name)], "test"));

    private sealed class TestAuthenticationStateProvider(ClaimsPrincipal user) : AuthenticationStateProvider
    {
        public ClaimsPrincipal User { get; set; } = user;
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(User));
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public int RequestCount { get; private set; }
        public string? Scheme { get; private set; }
        public string? Token { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            Scheme = request.Headers.Authorization?.Scheme;
            Token = request.Headers.Authorization?.Parameter;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { helpful = 0, notHelpful = 0, totalRatings = 0, helpfulnessRatio = 0.0 })
            });
        }
    }

    public class AcquisitionProxy : DispatchProxy
    {
        public string? AuthenticationScheme { get; private set; }
        public ClaimsPrincipal? User { get; private set; }
        public string[]? Scopes { get; private set; }
        public CancellationToken CancellationToken { get; private set; }
        public Exception? Failure { get; set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name != nameof(ITokenAcquisition.GetAccessTokenForUserAsync) || args is null)
            {
                throw new NotSupportedException();
            }

            Scopes = ((IEnumerable<string>)args[0]!).ToArray();
            if (args.Length == 5)
            {
                User = (ClaimsPrincipal)args[3]!;
                CancellationToken = ((TokenAcquisitionOptions)args[4]!).CancellationToken;
            }
            else
            {
                AuthenticationScheme = args[1] as string;
                User = (ClaimsPrincipal)args[4]!;
                CancellationToken = ((TokenAcquisitionOptions)args[5]!).CancellationToken;
            }
            return Failure is null ? Task.FromResult($"token-{User.Identity!.Name}") : Task.FromException<string>(Failure);
        }
    }
}