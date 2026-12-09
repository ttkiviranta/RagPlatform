using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Identity.Client;
using Microsoft.Identity.Web;
using RagPlatform.Web.Api;

namespace RagPlatform.Web.Authentication;

public sealed class DelegatedApiAccessTokenProvider(
    AuthenticationStateProvider authenticationState,
    IHttpContextAccessor httpContextAccessor,
    IServiceProvider services,
    ApiTokenSettings settings,
    WebSignInSettings signInSettings,
    ApiConnectionInfo apiConnection,
    ILogger<DelegatedApiAccessTokenProvider> logger) : IApiAccessTokenProvider
{
    public async ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!signInSettings.IsConfigured)
        {
            throw new RagApiException("Web sign-in is not configured. Contact your administrator.");
        }

        if (ApiEndpoint.IsInsecureRemoteHttp(apiConnection.BaseAddress))
        {
            throw new RagApiException("Delegated API access requires HTTPS for remote connections.");
        }

        var state = await authenticationState.GetAuthenticationStateAsync();
        cancellationToken.ThrowIfCancellationRequested();
        if (state.User.Identity?.IsAuthenticated != true)
        {
            throw new RagApiException("Sign in to access the API.");
        }

        var requestUser = httpContextAccessor.HttpContext?.User;
        var user = requestUser?.Identity?.IsAuthenticated == true ? requestUser : state.User;

        try
        {
            var acquisition = services.GetRequiredService<ITokenAcquisition>();
            return await acquisition.GetAccessTokenForUserAsync([settings.Scope],
                authenticationScheme: OpenIdConnectDefaults.AuthenticationScheme,
                user: user,
                tokenAcquisitionOptions: new TokenAcquisitionOptions { CancellationToken = cancellationToken });
        }
        catch (MicrosoftIdentityWebChallengeUserException)
        {
            throw new RagApiException("Sign in again to grant consent or complete the required authentication.");
        }
        catch (MsalUiRequiredException)
        {
            throw new RagApiException("Sign in again to grant consent or complete the required authentication.");
        }
        catch (MsalException ex)
        {
            logger.LogWarning("Delegated API token acquisition failed with MSAL error code {ErrorCode}.", ex.ErrorCode);
            throw new RagApiException("Unable to obtain API access. Check your account and contact your administrator if the problem persists.");
        }
        catch (HttpRequestException)
        {
            logger.LogWarning("Unable to reach the identity service for delegated API token acquisition.");
            throw new RagApiException("Unable to reach the sign-in service. Check your connection and try again.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Delegated API token acquisition timed out.");
            throw new RagApiException("The sign-in service timed out. Please try again.");
        }
    }
}