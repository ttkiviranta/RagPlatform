namespace RagPlatform.Web.Api;

public static class ApiEndpoint
{
    public static Uri Parse(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && !(uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)) ||
            !string.IsNullOrEmpty(uri.UserInfo) || uri.AbsolutePath != "/" ||
            !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
        {
            throw new InvalidOperationException("Api:BaseUrl must be an HTTPS origin or a loopback HTTP origin, without credentials, path, query, or fragment.");
        }

        return uri;
    }
}
