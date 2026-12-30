using SecureDeviceHub.MAUI.Services;
using SecureDeviceHub.MAUI.Views;

namespace SecureDeviceHub.MAUI;

public partial class AppShell : Shell
{
    private readonly ITokenStorageService _storage;
    public AppShell(LoginPage loginPage, HomePage homePage, ITokenStorageService storage)
    {
        InitializeComponent();
        _storage = storage;
        Items.Add(new ShellContent { Route = nameof(LoginPage), Content = loginPage });
        Items.Add(new ShellContent { Route = nameof(HomePage), Content = homePage });
        Routing.RegisterRoute(nameof(RegisterPage), typeof(RegisterPage));
        Loaded += RestoreSession;
    }

    private async void RestoreSession(object? sender, EventArgs e)
    {
        Loaded -= RestoreSession;
        try
        {
            if (!string.IsNullOrWhiteSpace(await _storage.GetRefreshTokenAsync()) &&
                CurrentPage is LoginPage)
                await GoToAsync("//HomePage");
        }
        catch (Exception)
        {
            // Stay on Login if secure storage cannot be read.
        }
    }
}
