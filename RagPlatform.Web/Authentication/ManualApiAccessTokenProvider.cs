namespace RagPlatform.Web.Authentication;

public sealed class ManualApiAccessTokenProvider : IApiAccessTokenProvider
{
    private string? _token;

    public bool HasToken => _token is not null;

    public void SetToken(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        var trimmed = token.Trim();
        if (trimmed.Length > 16384 || trimmed.Any(character => !char.IsAsciiLetterOrDigit(character) && character != '-' && character != '_' && character != '.'))
        {
            throw new ArgumentException("Enter a valid API access token.", nameof(token));
        }

        _token = trimmed;
    }

    public void Clear() => _token = null;

    public ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(_token);
    }
}
