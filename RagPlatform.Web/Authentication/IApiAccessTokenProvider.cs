namespace RagPlatform.Web.Authentication;

public interface IApiAccessTokenProvider
{
    ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default);
}
