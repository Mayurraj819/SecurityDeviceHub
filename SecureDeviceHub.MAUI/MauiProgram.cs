using Microsoft.Extensions.DependencyInjection;
using SecureDeviceHub.MAUI.Services;
using SecureDeviceHub.MAUI.ViewModels;
using SecureDeviceHub.MAUI.Views;

namespace SecureDeviceHub.MAUI;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        // Local API via adb reverse. For a remote API, use its real trusted HTTPS URL.
        const string apiBaseUrl = "https://localhost:7043/";
        var baseAddress = new Uri(apiBaseUrl);
        if (baseAddress.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException("Authentication requires HTTPS.");

        builder.Services.AddSingleton<ITokenStorageService, TokenStorageService>();
        builder.Services.AddSingleton<SessionCoordinator>();
        builder.Services.AddSingleton<IAuthenticationService, AuthenticationService>();
        builder.Services.AddTransient<AuthTokenHandler>();

        builder.Services.AddHttpClient("AuthApi", client =>
        {
            client.BaseAddress = baseAddress;
            client.Timeout = TimeSpan.FromSeconds(30);
        }).ConfigurePrimaryHttpMessageHandler(CreateHandler).RedactLoggedHeaders(_ => true);
        builder.Services.AddHttpClient("ProtectedApi", client =>
        {
            client.BaseAddress = baseAddress;
            client.Timeout = TimeSpan.FromSeconds(30);
        }).ConfigurePrimaryHttpMessageHandler(CreateHandler).RedactLoggedHeaders(_ => true)
            .AddHttpMessageHandler<AuthTokenHandler>();

        builder.Services.AddTransient<LoginViewModel>();
        builder.Services.AddTransient<RegisterViewModel>();
        builder.Services.AddTransient<HomeViewModel>();
        builder.Services.AddSingleton<LoginPage>();
        builder.Services.AddTransient<RegisterPage>();
        builder.Services.AddSingleton<HomePage>();
        builder.Services.AddSingleton<AppShell>();
        return builder.Build();
    }

    // Use Android platform certificate validation; do not override the TLS callback.
    private static HttpMessageHandler CreateHandler()
        => new Xamarin.Android.Net.AndroidMessageHandler { AllowAutoRedirect = false };
}
