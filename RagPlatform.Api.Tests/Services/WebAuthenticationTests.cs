using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using RagPlatform.Web.Api;

namespace RagPlatform.Api.Tests.Services;

[TestClass]
[TestCategory("Unit")]
public sealed class WebAuthenticationTests
{
    [TestMethod]
    public async Task UnconfiguredSignIn_LeavesChatUsableAndReportsUnavailable()
    {
        using var factory = new WebApplicationFactory<ApiConnectionInfo>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("Api:TokenMode", "Manual");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Api:TokenMode"] = "Manual",
                    ["AzureAd:TenantId"] = "",
                    ["AzureAd:ClientId"] = ""
                }));
        });
        using var client = CreateClient(factory);

        var html = await client.GetStringAsync("/chat");
        using var response = await client.GetAsync("/authentication/signin");

        StringAssert.Contains(html, "Sign-in not configured");
        StringAssert.Contains(html, "Entra API access token");
        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [TestMethod]
    public async Task AnonymousChat_ShowsSignInAndManualTokenWorkflow()
    {
        using var factory = CreateUnconfiguredFactory();
        using var client = CreateClient(factory);

        var html = await client.GetStringAsync("/chat");

        StringAssert.Contains(html, "Sign-in not configured");
        StringAssert.Contains(html, "Entra API access token");
        Assert.IsFalse(html.Contains("authentication/signin", StringComparison.Ordinal));
        Assert.IsFalse(html.Contains("authentication/signout", StringComparison.Ordinal));
    }

    [DataTestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task SignIn_ChallengesWithAuthorizationCodeFlow(bool configured)
    {
        using var factory = configured ? CreateFactory() : CreateUnconfiguredFactory();
        using var client = CreateClient(factory);

        using var response = await client.GetAsync("/authentication/signin");

        if (!configured)
        {
            Assert.AreEqual(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            return;
        }

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!.ToString();
        StringAssert.StartsWith(location, "https://login.example.test/authorize?");
        StringAssert.Contains(location, "response_type=code");
        StringAssert.Contains(location, "code_challenge=");
        Assert.IsFalse(location.Contains("access_as_user", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task DelegatedSignIn_RequestsApiScope()
    {
        using var factory = CreateFactory(manual: false);
        using var client = CreateClient(factory);

        using var response = await client.GetAsync("/authentication/signin");

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        StringAssert.Contains(Uri.UnescapeDataString(response.Headers.Location!.ToString()),
            "api://de95d3a7-3783-461f-892b-85b517a4ea1f/access_as_user");
    }

    [TestMethod]
    public async Task DelegatedSignInFailure_ShowsSafeErrorPage()
    {
        using var factory = CreateFactory(manual: false);
        using var client = CreateClient(factory);

        using var response = await client.GetAsync("/signin-oidc?error=access_denied&error_description=private-detail");

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        Assert.AreEqual("/authentication/error", response.Headers.Location!.ToString());
        var html = await client.GetStringAsync("/authentication/error");
        StringAssert.Contains(html, "Sign-in or API consent could not be completed");
        Assert.IsFalse(html.Contains("private-detail", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task AuthenticatedChat_ShowsUserAndAntiforgeryProtectedSignOut()
    {
        using var factory = CreateFactory();
        using var client = CreateClient(factory);
        var authCookie = CreateAuthCookie(factory);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/chat");
        request.Headers.Add("Cookie", authCookie);

        using var response = await client.SendAsync(request);
        var html = await response.Content.ReadAsStringAsync();

        response.EnsureSuccessStatusCode();
        StringAssert.Contains(html, "Test User");
        StringAssert.Contains(html, "authentication/signout");
        StringAssert.Contains(html, "__RequestVerificationToken");
        StringAssert.Contains(html, "Entra API access token");

        using var noToken = new HttpRequestMessage(HttpMethod.Post, "/authentication/signout");
        noToken.Headers.Add("Cookie", authCookie);
        noToken.Content = new FormUrlEncodedContent([]);
        using var rejected = await client.SendAsync(noToken);
        Assert.AreEqual(HttpStatusCode.BadRequest, rejected.StatusCode);

        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.IsTrue(token.Success, "Expected an antiforgery token in the sign-out form.");
        var antiforgeryCookie = response.Headers.GetValues("Set-Cookie")
            .Select(value => value.Split(';')[0])
            .Single(value => value.StartsWith(".AspNetCore.Antiforgery.", StringComparison.Ordinal));
        using var signOut = new HttpRequestMessage(HttpMethod.Post, "/authentication/signout");
        signOut.Headers.Add("Cookie", $"{authCookie}; {antiforgeryCookie}");
        signOut.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value)
        });
        using var signedOut = await client.SendAsync(signOut);

        Assert.AreEqual(HttpStatusCode.Redirect, signedOut.StatusCode);
        StringAssert.StartsWith(signedOut.Headers.Location!.ToString(), "https://login.example.test/logout?");
        var cookieName = factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme).Cookie.Name;
        Assert.IsTrue(signedOut.Headers.GetValues("Set-Cookie")
            .Any(value => value.StartsWith($"{cookieName}=;", StringComparison.Ordinal)));
    }

    private static WebApplicationFactory<ApiConnectionInfo> CreateFactory(bool manual = true) =>
        new WebApplicationFactory<ApiConnectionInfo>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("Api:TokenMode", manual ? "Manual" : "Delegated");
            builder.UseSetting("AzureAd:TenantId", "11111111-1111-1111-1111-111111111111");
            builder.UseSetting("AzureAd:ClientId", "22222222-2222-2222-2222-222222222222");
            builder.UseSetting("AzureAd:ClientSecret", "test-only-secret");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Api:TokenMode"] = manual ? "Manual" : "Delegated",
                    ["AzureAd:TenantId"] = "11111111-1111-1111-1111-111111111111",
                    ["AzureAd:ClientId"] = "22222222-2222-2222-2222-222222222222",
                    ["AzureAd:ClientSecret"] = "test-only-secret"
                }));
            builder.ConfigureServices(services => services.PostConfigure<OpenIdConnectOptions>(
                OpenIdConnectDefaults.AuthenticationScheme, options =>
                {
                    options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(
                        new OpenIdConnectConfiguration
                        {
                            AuthorizationEndpoint = "https://login.example.test/authorize",
                            EndSessionEndpoint = "https://login.example.test/logout",
                            Issuer = "https://login.example.test/"
                        });
                }));
        });

    private static WebApplicationFactory<ApiConnectionInfo> CreateUnconfiguredFactory() =>
        new WebApplicationFactory<ApiConnectionInfo>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("Api:TokenMode", "Manual");
            builder.UseSetting("AzureAd:TenantId", "");
            builder.UseSetting("AzureAd:ClientId", "");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Api:TokenMode"] = "Manual",
                    ["AzureAd:TenantId"] = "",
                    ["AzureAd:ClientId"] = ""
                }));
        });

    private static HttpClient CreateClient(WebApplicationFactory<ApiConnectionInfo> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
            HandleCookies = false
        });

    private static string CreateAuthCookie(WebApplicationFactory<ApiConnectionInfo> factory)
    {
        var options = factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme);
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, "Test User")],
            CookieAuthenticationDefaults.AuthenticationScheme);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity),
            CookieAuthenticationDefaults.AuthenticationScheme);
        return $"{options.Cookie.Name}={options.TicketDataFormat.Protect(ticket)}";
    }
}