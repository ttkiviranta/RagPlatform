using RagPlatform.Web.Api;
using RagPlatform.Web.Authentication;
using RagPlatform.Web.Components;

namespace RagPlatform.Web;

public static class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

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
        app.UseAntiforgery();
        app.MapStaticAssets();
        app.MapRazorComponents<App>()
            .AddInteractiveServerRenderMode();
        app.Run();
    }
}
