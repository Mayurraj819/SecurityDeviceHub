using System.Net.Http.Json;
using SecureDeviceHub.MAUI.Models;

namespace SecureDeviceHub.MAUI.Services;

public sealed class AuthenticationService(
    IHttpClientFactory factory, ITokenStorageService storage, SessionCoordinator session)
    : IAuthenticationService
{
    public async Task<bool> RegisterAsync(RegisterRequest request)
    {
        var client = factory.CreateClient("AuthApi");
        using var response = await client.PostAsJsonAsync("api/auth/register", request);
        return response.IsSuccessStatusCode;
    }

    public async Task<bool> LoginAsync(LoginRequest request)
    {
        await session.Gate.WaitAsync();
        try
        {
            var client = factory.CreateClient("AuthApi");
            using var response = await client.PostAsJsonAsync("api/auth/login", request);
            if (!response.IsSuccessStatusCode) return false;
            var auth = await response.Content.ReadFromJsonAsync<AuthResponse>();
            if (auth is null || string.IsNullOrWhiteSpace(auth.AccessToken) ||
                string.IsNullOrWhiteSpace(auth.RefreshToken)) return false;

            await storage.SaveTokensAsync(auth.AccessToken, auth.RefreshToken);
            session.SessionChanged();
            return true;
        }
        finally { session.Gate.Release(); }
    }

    public async Task<ProfileResponse> GetProfileAsync()
    {
        var client = factory.CreateClient("ProtectedApi");
        using var response = await client.GetAsync("api/profile/me");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ProfileResponse>()
            ?? throw new InvalidOperationException("Empty profile response.");
    }

    public async Task LogoutAsync()
    {
        await session.Gate.WaitAsync();
        try
        {
            // The lab requires local logout, with optional server-side revocation.
            // Always remove local credentials, even if the server is unavailable.
            var refresh = await storage.GetRefreshTokenAsync();
            try
            {
                if (!string.IsNullOrWhiteSpace(refresh))
                {
                    var client = factory.CreateClient("AuthApi");
                    using var response = await client.PostAsJsonAsync("api/auth/logout",
                        new RefreshTokenRequest { RefreshToken = refresh });
                }
            }
            catch (HttpRequestException) { }
            catch (OperationCanceledException) { }
            finally
            {
                await storage.ClearTokensAsync();
                session.SessionChanged();
            }
        }
        finally { session.Gate.Release(); }
    }
}
