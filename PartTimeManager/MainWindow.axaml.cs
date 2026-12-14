using Avalonia.Controls;
using Avalonia.Interactivity;
using PartTimeManager.Models;
using PartTimeManager.Services;
using PartTimeManager.Views;

namespace PartTimeManager;

public partial class MainWindow : Window
{
    private readonly AuthService _authService = new();

    public MainWindow()
    {
        InitializeComponent();
        Opened += (_, _) => txtUsername.Focus();
    }

    private void OnShowPasswordChanged(object? sender, RoutedEventArgs e)
    {
        txtPassword.PasswordChar = chkShowPassword.IsChecked == true ? '\0' : '*';
    }

    private void OnLoginClick(object? sender, RoutedEventArgs e)
    {
        txtLoginError.IsVisible = false;
        txtLoginError.Text = string.Empty;

        string username = txtUsername.Text ?? string.Empty;
        string password = txtPassword.Text ?? string.Empty;

        AuthResult result = _authService.Login(username, password);
        if (!result.Success || result.Account is null)
        {
            txtLoginError.Text = result.ErrorMessage;
            txtLoginError.IsVisible = true;

            if (string.IsNullOrWhiteSpace(username))
            {
                txtUsername.Focus();
            }
            else
            {
                txtPassword.Focus();
            }
            return;
        }

        Window? nextWindow = result.Account.Role switch
        {
            UserRoles.Admin => new AdminWindow(result.Account),
            UserRoles.Employee => new EmployeeWindow(result.Account),
            _ => null
        };

        if (nextWindow is null)
        {
            txtLoginError.Text = "Vai trò tài khoản không hợp lệ.";
            txtLoginError.IsVisible = true;
            return;
        }

        App.SwitchMainWindow(this, nextWindow);
    }

    private void OnExitClick(object? sender, RoutedEventArgs e)
    {
        Close();
    }
}
