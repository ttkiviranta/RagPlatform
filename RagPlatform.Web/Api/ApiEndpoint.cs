namespace RagPlatform.Web.Api;

public static class ApiEndpoint
{
    public static Uri Parse(string? value, bool isDevelopment = false, bool allowInsecureRemoteHttp = false)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps &&
             !(uri.Scheme == Uri.UriSchemeHttp && (uri.IsLoopback || (isDevelopment && allowInsecureRemoteHttp)))) ||
            !string.IsNullOrEmpty(uri.UserInfo) || uri.AbsolutePath != "/" ||
            !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
        {
            throw new InvalidOperationException("Api:BaseUrl must be an HTTPS origin or a loopback HTTP origin, without credentials, path, query, or fragment. Remote HTTP requires Development and Api:AllowInsecureRemoteHttp=true.");
        }

        return uri;
    }

    public static bool IsInsecureRemoteHttp(Uri uri) => uri.Scheme == Uri.UriSchemeHttp && !uri.IsLoopback;
}
