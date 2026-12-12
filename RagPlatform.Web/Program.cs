using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Identity.Web;
using Microsoft.Extensions.Options;
using RagPlatform.Web.Api;
using RagPlatform.Web.Authentication;
using RagPlatform.Web.Components;

namespace RagPlatform.Web;

public static class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Services.Configure<ConversationDiagnosticsOptions>(builder.Configuration.GetSection("Diagnostics"));
        builder.Services.AddSingleton(services => services.GetRequiredService<IOptions<ConversationDiagnosticsOptions>>().Value);

        var signInConfigured = !string.IsNullOrWhiteSpace(builder.Configuration["AzureAd:TenantId"])
            && !string.IsNullOrWhiteSpace(builder.Configuration["AzureAd:ClientId"]);
        var tokenSettings = ApiTokenSettings.FromConfiguration(builder.Configuration, builder.Environment.IsDevelopment());
        builder.Services.AddSingleton(new WebSignInSettings(signInConfigured));
        builder.Services.AddSingleton(tokenSettings);
        var authentication = builder.Services.AddAuthentication(options =>
        {
            options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
        });
        if (signInConfigured)
        {
            var identity = authentication.AddMicrosoftIdentityWebApp(builder.Configuration.GetSection("AzureAd"));
            builder.Services.PostConfigure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, options =>
            {
                var previousHandler = options.Events.OnRemoteFailure;
                options.Events.OnRemoteFailure = async context =>
                {
                    await previousHandler(context);
                    if (context.Result is not null)
                    {
                        return;
                    }

                    context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                        .CreateLogger("RagPlatform.Web.Authentication")
                        .LogWarning("Entra sign-in or consent failed ({FailureType}).", context.Failure?.GetType().Name);
                    context.HandleResponse();
                    context.Response.Redirect($"{context.Request.PathBase}/authentication/error");
                };
            });
            if (!tokenSettings.UseManualToken)
            {
                identity.EnableTokenAcquisitionToCallDownstreamApi([tokenSettings.Scope])
                    .AddInMemoryTokenCaches();
            }
        }
        else
        {
            authentication.AddCookie();
        }
        builder.Services.AddAuthorization();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddCascadingAuthenticationState();
        builder.Services.AddControllersWithViews();
        builder.Services.AddRazorComponents()
            .AddInteractiveServerComponents();
        builder.Services.AddScoped<ManualApiAccessTokenProvider>();
        builder.Services.AddScoped<DelegatedApiAccessTokenProvider>();
        builder.Services.AddScoped<IApiAccessTokenProvider>(services => tokenSettings.UseManualToken
            ? services.GetRequiredService<ManualApiAccessTokenProvider>()
            : services.GetRequiredService<DelegatedApiAccessTokenProvider>());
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
