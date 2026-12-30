using SecureDeviceHub.MAUI.ViewModels;

namespace SecureDeviceHub.MAUI.Views;

public partial class LoginPage : ContentPage
{
    public LoginPage(LoginViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
