using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SecureDeviceHub.MAUI.Models;
using SecureDeviceHub.MAUI.Services;
using SecureDeviceHub.MAUI.Views;

namespace SecureDeviceHub.MAUI.ViewModels;

public partial class LoginViewModel(IAuthenticationService auth) : ObservableObject, IQueryAttributable
{
    [ObservableProperty] private string email = string.Empty;
    [ObservableProperty] private string password = string.Empty;
    [ObservableProperty] private string statusMessage = string.Empty;
    [ObservableProperty] private bool isBusy;

    [RelayCommand]
    private async Task LoginAsync()
    {
        if (IsBusy) return;
        if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password))
        {
            StatusMessage = "Enter your email and password.";
            return;
        }
        try
        {
            IsBusy = true;
            StatusMessage = string.Empty;
            if (!await auth.LoginAsync(new LoginRequest { Email = Email.Trim(), Password = Password }))
            {
                StatusMessage = "Login failed. Check your credentials.";
                return;
            }
            Password = string.Empty;
            await Shell.Current.GoToAsync("//HomePage");
        }
        catch (HttpRequestException) { StatusMessage = "Cannot connect to authentication server."; }
        catch (OperationCanceledException) { StatusMessage = "Request timed out. Try again."; }
        catch (Exception) { StatusMessage = "Unable to sign in. Try again."; }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private async Task OpenRegisterAsync()
    {
        if (!IsBusy)
        {
            Password = string.Empty;
            StatusMessage = string.Empty;
            await Shell.Current.GoToAsync(nameof(RegisterPage));
        }
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.ContainsKey("expired"))
        {
            Password = string.Empty;
            StatusMessage = "Your session expired. Please sign in again.";
        }
    }
}
