using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SecureDeviceHub.MAUI.Services;

namespace SecureDeviceHub.MAUI.ViewModels;

public partial class HomeViewModel(IAuthenticationService auth) : ObservableObject
{
    [ObservableProperty] private string fullName = string.Empty;
    [ObservableProperty] private string email = string.Empty;
    [ObservableProperty] private string role = string.Empty;
    [ObservableProperty] private string statusMessage = string.Empty;
    [ObservableProperty] private bool isBusy;

    [RelayCommand]
    private async Task LoadProfileAsync()
    {
        if (IsBusy) return;
        try
        {
            IsBusy = true;
            StatusMessage = string.Empty;
            var profile = await auth.GetProfileAsync();
            FullName = profile.FullName;
            Email = profile.Email;
            Role = profile.Role;
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            ClearProfile();
            await Shell.Current.GoToAsync("//LoginPage?expired=true");
        }
        catch (HttpRequestException) { StatusMessage = "Cannot load profile. Check your connection."; }
        catch (OperationCanceledException) { StatusMessage = "Request timed out. Try again."; }
        catch (Exception) { StatusMessage = "Unable to load profile."; }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private async Task LogoutAsync()
    {
        if (IsBusy) return;
        try
        {
            IsBusy = true;
            await auth.LogoutAsync();
            ClearProfile();
            await Shell.Current.GoToAsync("//LoginPage");
        }
        catch (Exception) { StatusMessage = "Unable to complete logout. Try again."; }
        finally { IsBusy = false; }
    }

    private void ClearProfile()
    {
        FullName = Email = Role = StatusMessage = string.Empty;
    }
}
