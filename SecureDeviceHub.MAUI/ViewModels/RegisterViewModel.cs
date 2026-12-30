using System.ComponentModel.DataAnnotations;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SecureDeviceHub.MAUI.Models;
using SecureDeviceHub.MAUI.Services;

namespace SecureDeviceHub.MAUI.ViewModels;

public partial class RegisterViewModel(IAuthenticationService auth) : ObservableObject
{
    [ObservableProperty] private string fullName = string.Empty;
    [ObservableProperty] private string email = string.Empty;
    [ObservableProperty] private string password = string.Empty;
    [ObservableProperty] private string statusMessage = string.Empty;
    [ObservableProperty] private bool isBusy;

    [RelayCommand]
    private async Task RegisterAsync()
    {
        if (IsBusy) return;
        if (string.IsNullOrWhiteSpace(FullName) || string.IsNullOrWhiteSpace(Email) ||
            string.IsNullOrWhiteSpace(Password))
        {
            StatusMessage = "Complete all fields.";
            return;
        }
        if (!new EmailAddressAttribute().IsValid(Email.Trim()))
        {
            StatusMessage = "Enter a valid email address.";
            return;
        }
        if (Password.Length < 12)
        {
            StatusMessage = "Password must contain at least 12 characters.";
            return;
        }
        try
        {
            IsBusy = true;
            StatusMessage = string.Empty;
            if (!await auth.RegisterAsync(new RegisterRequest
            {
                FullName = FullName.Trim(), Email = Email.Trim(), Password = Password
            }))
            {
                StatusMessage = "Registration failed. Check details or email.";
                return;
            }
            Password = string.Empty;
            await Shell.Current.DisplayAlertAsync("Account created", "Registration successful. Please log in.", "OK");
            await Shell.Current.GoToAsync("..");
        }
        catch (HttpRequestException) { StatusMessage = "Cannot connect to registration server."; }
        catch (OperationCanceledException) { StatusMessage = "Request timed out. Try again."; }
        catch (Exception) { StatusMessage = "Unable to register. Try again."; }
        finally { IsBusy = false; }
    }
}
