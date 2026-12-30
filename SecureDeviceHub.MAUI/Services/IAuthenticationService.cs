using SecureDeviceHub.MAUI.Models;

namespace SecureDeviceHub.MAUI.Services;

public interface IAuthenticationService
{
    Task<bool> RegisterAsync(RegisterRequest request);
    Task<bool> LoginAsync(LoginRequest request);
    Task<ProfileResponse> GetProfileAsync();
    Task LogoutAsync();
}
