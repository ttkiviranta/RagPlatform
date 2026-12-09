namespace RagPlatform.Web.Authentication;

public sealed record ApiTokenSettings(bool UseManualToken, string Scope)
{
    public static ApiTokenSettings FromConfiguration(IConfiguration configuration, bool isDevelopment)
    {
        var mode = configuration["Api:TokenMode"] ?? "Delegated";
        var manual = string.Equals(mode, "Manual", StringComparison.OrdinalIgnoreCase);
        if (!manual && !string.Equals(mode, "Delegated", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Api:TokenMode must be Delegated or Manual.");
        }

        if (manual && !isDevelopment)
        {
            throw new InvalidOperationException("Manual API tokens are only supported in Development.");
        }

        var scope = configuration["Api:Scope"];
        if (!manual && (string.IsNullOrWhiteSpace(scope) || scope.Any(char.IsWhiteSpace)))
        {
            throw new InvalidOperationException("Api:Scope must contain a single delegated API scope.");
        }

        return new ApiTokenSettings(manual, scope ?? string.Empty);
    }
}