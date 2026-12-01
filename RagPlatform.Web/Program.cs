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
        var apiBaseAddress = ApiEndpoint.Parse(builder.Configuration["Api:BaseUrl"]);
        builder.Services.AddHttpClient<RagApiClient>(client =>
        {
            client.BaseAddress = apiBaseAddress;
            client.Timeout = TimeSpan.FromMinutes(3);
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

        var app = builder.Build();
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
