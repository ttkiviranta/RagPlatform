using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc;
using RagPlatform.Web.Authentication;

namespace RagPlatform.Web.Controllers;

[Route("authentication")]
public sealed class AuthenticationController(WebSignInSettings settings) : Controller
{
    [HttpGet("signin")]
    public IActionResult SignInUser() => settings.IsConfigured
        ? Challenge(new AuthenticationProperties { RedirectUri = Url.Content("~/") },
            OpenIdConnectDefaults.AuthenticationScheme)
        : StatusCode(StatusCodes.Status503ServiceUnavailable, "Web sign-in is not configured.");

    [HttpPost("signout")]
    [ValidateAntiForgeryToken]
    public IActionResult SignOutUser() => settings.IsConfigured
        ? SignOut(new AuthenticationProperties { RedirectUri = Url.Content("~/") },
            CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme)
        : SignOut(new AuthenticationProperties { RedirectUri = Url.Content("~/") },
            CookieAuthenticationDefaults.AuthenticationScheme);
}