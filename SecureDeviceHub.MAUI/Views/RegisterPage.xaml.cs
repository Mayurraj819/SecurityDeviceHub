using SecureDeviceHub.MAUI.ViewModels;

namespace SecureDeviceHub.MAUI.Views;

public partial class RegisterPage : ContentPage
{
    public RegisterPage(RegisterViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
