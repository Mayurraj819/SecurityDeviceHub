using System.Text.Json;
using Microsoft.Maui.Storage;

namespace SecureDeviceHub.MAUI.Services;

public sealed class TokenStorageService : ITokenStorageService
{
    private const string TokenKey = "securedevicehub_tokens";

    // Store both tokens in one encrypted entry so they rotate together.
    private sealed record TokenPair(string AccessToken, string RefreshToken);

    public async Task SaveTokensAsync(string accessToken, string refreshToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accessToken);
        ArgumentException.ThrowIfNullOrWhiteSpace(refreshToken);
        try
        {
            await SecureStorage.Default.SetAsync(TokenKey,
                JsonSerializer.Serialize(new TokenPair(accessToken, refreshToken)));
        }
        catch
        {
            await ClearTokensAsync();
            throw;
        }
    }

    public async Task<string?> GetAccessTokenAsync() => (await ReadTokensAsync())?.AccessToken;
    public async Task<string?> GetRefreshTokenAsync() => (await ReadTokensAsync())?.RefreshToken;

    private async Task<TokenPair?> ReadTokensAsync()
    {
        try
        {
            var json = await SecureStorage.Default.GetAsync(TokenKey);
            return json is null ? null : JsonSerializer.Deserialize<TokenPair>(json);
        }
        catch
        {
            // A lost Android keystore key or corrupted entry requires sign-in again.
            await ClearTokensAsync();
            return null;
        }
    }

    public Task ClearTokensAsync()
    {
        SecureStorage.Default.Remove(TokenKey);
        return Task.CompletedTask;
    }
}
