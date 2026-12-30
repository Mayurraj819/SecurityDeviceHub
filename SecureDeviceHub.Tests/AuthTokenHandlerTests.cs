using System.Net;
using System.Net.Http.Json;
using SecureDeviceHub.MAUI.Models;
using SecureDeviceHub.MAUI.Services;
using Xunit;

namespace SecureDeviceHub.Tests;

public sealed class AuthTokenHandlerTests
{
    [Fact]
    public async Task ValidAccessToken_IsAttachedWithoutRefresh()
    {
        var storage = new MemoryStorage();
        var refreshCalls = 0;
        var factory = new Factory(_ =>
        {
            refreshCalls++;
            return new HttpResponseMessage(HttpStatusCode.Unauthorized);
        });
        using var client = ProtectedClient(storage, factory, new SessionCoordinator(), request =>
        {
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Equal("old-access", request.Headers.Authorization?.Parameter);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        using var result = await client.GetAsync("api/profile/me");
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.Equal(0, refreshCalls);
    }

    [Fact]
    public async Task Unauthorized_RefreshesRotatesAndRetriesExactlyOnce()
    {
        var storage = new MemoryStorage();
        var refreshCalls = 0;
        var profileCalls = 0;
        var factory = new Factory(request =>
        {
            refreshCalls++;
            Assert.EndsWith("/api/auth/refresh", request.RequestUri!.AbsolutePath);
            Assert.Null(request.Headers.Authorization);
            return RotatedTokens();
        });
        using var client = ProtectedClient(storage, factory, new SessionCoordinator(), request =>
        {
            profileCalls++;
            var expected = profileCalls == 1 ? "old-access" : "new-access";
            Assert.Equal(expected, request.Headers.Authorization?.Parameter);
            return new HttpResponseMessage(profileCalls == 1 ? HttpStatusCode.Unauthorized : HttpStatusCode.OK);
        });
        using var result = await client.GetAsync("api/profile/me");
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.Equal(2, profileCalls);
        Assert.Equal(1, refreshCalls);
        Assert.Equal("new-refresh", await storage.GetRefreshTokenAsync());
    }

    [Fact]
    public async Task RevokedRefreshToken_ClearsLocalSession()
    {
        var storage = new MemoryStorage();
        var factory = new Factory(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized));
        using var client = ProtectedClient(storage, factory, new SessionCoordinator(),
            _ => new HttpResponseMessage(HttpStatusCode.Unauthorized));

        using var result = await client.GetAsync("api/profile/me");
        Assert.Equal(HttpStatusCode.Unauthorized, result.StatusCode);
        Assert.Null(await storage.GetAccessTokenAsync());
        Assert.Null(await storage.GetRefreshTokenAsync());
    }

    [Fact]
    public async Task SecondUnauthorized_DoesNotRefreshAgain()
    {
        var storage = new MemoryStorage();
        int refreshCalls = 0, profileCalls = 0;
        var factory = new Factory(_ => { refreshCalls++; return RotatedTokens(); });
        using var client = ProtectedClient(storage, factory, new SessionCoordinator(), _ =>
        {
            profileCalls++;
            return new HttpResponseMessage(HttpStatusCode.Unauthorized);
        });

        using var result = await client.GetAsync("api/profile/me");
        Assert.Equal(HttpStatusCode.Unauthorized, result.StatusCode);
        Assert.Equal(2, profileCalls);
        Assert.Equal(1, refreshCalls);
        Assert.Null(await storage.GetAccessTokenAsync());
    }

    [Fact]
    public async Task PostUnauthorized_IsNotAutomaticallyReplayed()
    {
        var storage = new MemoryStorage();
        var refreshCalls = 0;
        var factory = new Factory(_ => { refreshCalls++; return RotatedTokens(); });
        using var client = ProtectedClient(storage, factory, new SessionCoordinator(),
            _ => new HttpResponseMessage(HttpStatusCode.Unauthorized));

        using var result = await client.PostAsJsonAsync("api/example", new { name = "sample" });
        Assert.Equal(HttpStatusCode.Unauthorized, result.StatusCode);
        Assert.Equal(0, refreshCalls);
    }

    [Fact]
    public async Task RefreshServerError_PreservesCredentialsForLater()
    {
        var storage = new MemoryStorage();
        var factory = new Factory(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        using var client = ProtectedClient(storage, factory, new SessionCoordinator(),
            _ => new HttpResponseMessage(HttpStatusCode.Unauthorized));

        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync("api/profile/me"));
        Assert.Equal("old-refresh", await storage.GetRefreshTokenAsync());
    }

    private static HttpResponseMessage RotatedTokens() => new(HttpStatusCode.OK)
    {
        Content = JsonContent.Create(new AuthResponse { AccessToken = "new-access", RefreshToken = "new-refresh" })
    };

    private static HttpClient ProtectedClient(MemoryStorage storage, Factory factory,
        SessionCoordinator session, Func<HttpRequestMessage, HttpResponseMessage> send)
    {
        var handler = new AuthTokenHandler(storage, factory, session) { InnerHandler = new StubHandler(send) };
        return new HttpClient(handler) { BaseAddress = new Uri("https://test.invalid/") };
    }

    private sealed class Factory(Func<HttpRequestMessage, HttpResponseMessage> send) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name)
        {
            Assert.Equal("AuthApi", name);
            return new HttpClient(new StubHandler(send)) { BaseAddress = new Uri("https://test.invalid/") };
        }
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            => Task.FromResult(send(request));
    }

    private sealed class MemoryStorage : ITokenStorageService
    {
        private string? _access = "old-access";
        private string? _refresh = "old-refresh";
        public Task<string?> GetAccessTokenAsync() => Task.FromResult(_access);
        public Task<string?> GetRefreshTokenAsync() => Task.FromResult(_refresh);
        public Task SaveTokensAsync(string accessToken, string refreshToken)
        {
            _access = accessToken; _refresh = refreshToken;
            return Task.CompletedTask;
        }
        public Task ClearTokensAsync()
        {
            _access = _refresh = null;
            return Task.CompletedTask;
        }
    }
}
