using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Identity.Web;
using RagPlatform.Web.Api;
using RagPlatform.Web.Authentication;
using RagPlatform.Web.Components;

namespace RagPlatform.Web;

public static class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        var signInConfigured = !string.IsNullOrWhiteSpace(builder.Configuration["AzureAd:TenantId"])
            && !string.IsNullOrWhiteSpace(builder.Configuration["AzureAd:ClientId"]);
        builder.Services.AddSingleton(new WebSignInSettings(signInConfigured));
        var authentication = builder.Services.AddAuthentication(options =>
        {
            options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
        });
        if (signInConfigured)
        {
            authentication.AddMicrosoftIdentityWebApp(builder.Configuration.GetSection("AzureAd"));
        }
        else
        {
            authentication.AddCookie();
        }
        builder.Services.AddAuthorization();
        builder.Services.AddCascadingAuthenticationState();
        builder.Services.AddControllersWithViews();
        builder.Services.AddRazorComponents()
            .AddInteractiveServerComponents();
        builder.Services.AddScoped<ManualApiAccessTokenProvider>();
        builder.Services.AddScoped<IApiAccessTokenProvider>(services => services.GetRequiredService<ManualApiAccessTokenProvider>());
        builder.Services.AddSingleton(services =>
        {
            var configuration = services.GetRequiredService<IConfiguration>();
            var environment = services.GetRequiredService<IWebHostEnvironment>();
            return new ApiConnectionInfo(ApiEndpoint.Parse(
                configuration["Api:BaseUrl"],
                environment.IsDevelopment(),
                configuration.GetValue<bool>("Api:AllowInsecureRemoteHttp")));
        });
        builder.Services.AddHttpClient<RagApiClient>((services, client) =>
        {
            client.BaseAddress = services.GetRequiredService<ApiConnectionInfo>().BaseAddress;
            client.Timeout = TimeSpan.FromMinutes(3);
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

        var app = builder.Build();
        if (!signInConfigured)
        {
            app.Logger.LogWarning("Web sign-in is unavailable: configure AzureAd:TenantId and AzureAd:ClientId.");
        }
        var apiBaseAddress = app.Services.GetRequiredService<ApiConnectionInfo>().BaseAddress;
        if (ApiEndpoint.IsInsecureRemoteHttp(apiBaseAddress))
        {
            app.Logger.LogWarning("Remote API HTTP is enabled for development. Bearer tokens and request data will be transmitted without encryption.");
        }
        if (!app.Environment.IsDevelopment())
        {
            app.UseExceptionHandler("/Error", createScopeForErrors: true);
            app.UseHsts();
        }
        app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
        app.UseHttpsRedirection();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseAntiforgery();
        app.MapStaticAssets();
        app.MapControllers();
        app.MapRazorComponents<App>()
            .AddInteractiveServerRenderMode();
        app.Run();
    }
}
