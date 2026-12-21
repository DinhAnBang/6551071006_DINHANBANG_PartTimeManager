using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using PartTimeManager.Models;

namespace PartTimeManager.Views;

public sealed class PasswordChangeDialog : Window
{
    private readonly Func<string, string, string, OperationResult> _changePassword;
    private readonly TextBox _currentPassword = CreatePasswordBox("Mật khẩu hiện tại");
    private readonly TextBox _newPassword = CreatePasswordBox("Mật khẩu mới");
    private readonly TextBox _confirmPassword = CreatePasswordBox("Nhập lại mật khẩu mới");
    private readonly TextBlock _errorMessage = new()
    {
        Foreground = Brush.Parse("#B83227"),
        TextWrapping = TextWrapping.Wrap,
        IsVisible = false
    };

    public bool WasChanged { get; private set; }

    public PasswordChangeDialog(Func<string, string, string, OperationResult> changePassword)
    {
        _changePassword = changePassword;
        Title = "Đổi mật khẩu";
        Width = 440;
        Height = 440;
        MinWidth = 380;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        RequestedThemeVariant = ThemeVariant.Light;

        var showPassword = new CheckBox { Content = "Hiện mật khẩu" };
        showPassword.IsCheckedChanged += (_, _) =>
        {
            char passwordChar = showPassword.IsChecked == true ? '\0' : '*';
            _currentPassword.PasswordChar = passwordChar;
            _newPassword.PasswordChar = passwordChar;
            _confirmPassword.PasswordChar = passwordChar;
        };

        var cancelButton = new Button
        {
            Content = "Hủy",
            MinWidth = 88
        };
        cancelButton.Click += (_, _) => Close();

        var saveButton = new Button
        {
            Content = "Đổi mật khẩu",
            MinWidth = 120,
            Background = Brush.Parse("#24568C"),
            Foreground = Brushes.White,
            IsDefault = true
        };
        saveButton.Click += OnSaveClick;

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8
        };
        actions.Children.Add(cancelButton);
        actions.Children.Add(saveButton);

        var body = new StackPanel { Spacing = 14 };
        body.Children.Add(new TextBlock
        {
            Text = "Đổi mật khẩu",
            FontSize = 20,
            FontWeight = FontWeight.SemiBold,
            Foreground = Brush.Parse("#0F172A")
        });
        body.Children.Add(CreateField("Mật khẩu hiện tại", _currentPassword));
        body.Children.Add(CreateField("Mật khẩu mới", _newPassword));
        body.Children.Add(CreateField("Xác nhận mật khẩu mới", _confirmPassword));
        body.Children.Add(showPassword);
        body.Children.Add(_errorMessage);
        body.Children.Add(actions);

        Content = new Border
        {
            Background = Brushes.White,
            BorderBrush = Brush.Parse("#E2E8F0"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(22),
            Child = body
        };

        Opened += (_, _) => _currentPassword.Focus();
    }

    protected override void OnClosed(EventArgs e)
    {
        _currentPassword.Text = string.Empty;
        _newPassword.Text = string.Empty;
        _confirmPassword.Text = string.Empty;
        base.OnClosed(e);
    }

    private void OnSaveClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        OperationResult result = _changePassword(
            _currentPassword.Text ?? string.Empty,
            _newPassword.Text ?? string.Empty,
            _confirmPassword.Text ?? string.Empty);

        if (!result.Success)
        {
            _errorMessage.Text = result.Message;
            _errorMessage.IsVisible = true;
            return;
        }

        WasChanged = true;
        Close();
    }

    private static StackPanel CreateField(string label, TextBox input)
    {
        return new StackPanel
        {
            Spacing = 5,
            Children =
            {
                new TextBlock
                {
                    Text = label,
                    FontSize = 12,
                    FontWeight = FontWeight.Medium,
                    Foreground = Brush.Parse("#334155")
                },
                input
            }
        };
    }

    private static TextBox CreatePasswordBox(string placeholder) => new()
    {
        Height = 36,
        MinHeight = 36,
        PasswordChar = '*',
        PlaceholderText = placeholder,
        VerticalContentAlignment = VerticalAlignment.Center
    };
}
