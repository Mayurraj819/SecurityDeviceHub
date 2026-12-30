using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using SecureDeviceHub.MAUI.Models;

namespace SecureDeviceHub.MAUI.Services;

public sealed class AuthTokenHandler(
    ITokenStorageService storage, IHttpClientFactory factory, SessionCoordinator session)
    : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string? token;
        long version;
        await session.Gate.WaitAsync(cancellationToken);
        try
        {
            token = await storage.GetAccessTokenAsync();
            version = session.Version;
        }
        finally { session.Gate.Release(); }

        if (!string.IsNullOrWhiteSpace(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await base.SendAsync(request, cancellationToken);
        // The lab's protected operation is a GET. Do not automatically replay writes.
        if (response.StatusCode != HttpStatusCode.Unauthorized ||
            (request.Method != HttpMethod.Get && request.Method != HttpMethod.Head))
            return response;

        response.Dispose();
        var updated = await RefreshAsync(token, version, cancellationToken);
        if (updated is null)
            return new HttpResponseMessage(HttpStatusCode.Unauthorized) { RequestMessage = request };

        using var retry = new HttpRequestMessage(request.Method, request.RequestUri)
        {
            Version = request.Version,
            VersionPolicy = request.VersionPolicy
        };
        foreach (var header in request.Headers)
            retry.Headers.TryAddWithoutValidation(header.Key, header.Value);
        retry.Headers.Authorization = new AuthenticationHeaderValue("Bearer", updated);

        // Calling the inner handler directly ensures only one replay.
        var result = await base.SendAsync(retry, cancellationToken);
        if (result.StatusCode == HttpStatusCode.Unauthorized)
        {
            try
            {
                await session.Gate.WaitAsync(cancellationToken);
                try
                {
                    if (session.Version == version && await storage.GetAccessTokenAsync() == updated)
                    {
                        await storage.ClearTokensAsync();
                        session.SessionChanged();
                    }
                }
                finally { session.Gate.Release(); }
            }
            catch
            {
                result.Dispose();
                throw;
            }
        }
        return result;
    }

    private async Task<string?> RefreshAsync(string? usedToken, long version, CancellationToken ct)
    {
        await session.Gate.WaitAsync(ct);
        try
        {
            // Logout or another login changes the session; never replay as a different account.
            if (version != session.Version) return null;
            var current = await storage.GetAccessTokenAsync();
            if (!string.IsNullOrWhiteSpace(current) && current != usedToken)
                return current; // Another request already refreshed this session.

            var refresh = await storage.GetRefreshTokenAsync();
            if (string.IsNullOrWhiteSpace(refresh))
            {
                await storage.ClearTokensAsync();
                session.SessionChanged();
                return null;
            }

            // AuthApi has no AuthTokenHandler: refresh cannot recursively refresh itself.
            var client = factory.CreateClient("AuthApi");
            using var response = await client.PostAsJsonAsync("api/auth/refresh",
                new RefreshTokenRequest { RefreshToken = refresh }, ct);

            if (response.StatusCode is HttpStatusCode.BadRequest or
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                await storage.ClearTokensAsync();
                session.SessionChanged();
                return null;
            }
            // Preserve credentials for transient connection/server failures.
            response.EnsureSuccessStatusCode();
            var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(cancellationToken: ct);
            if (auth is null || string.IsNullOrWhiteSpace(auth.AccessToken) ||
                string.IsNullOrWhiteSpace(auth.RefreshToken))
            {
                await storage.ClearTokensAsync();
                session.SessionChanged();
                return null;
            }
            await storage.SaveTokensAsync(auth.AccessToken, auth.RefreshToken);
            return auth.AccessToken;
        }
        finally { session.Gate.Release(); }
    }
}
