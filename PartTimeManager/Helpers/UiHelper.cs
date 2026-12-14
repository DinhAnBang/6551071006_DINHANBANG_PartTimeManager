using Avalonia.Controls;
using Avalonia.Media;

namespace PartTimeManager.Helpers;

public static class UiHelper
{
    private static readonly IBrush SuccessDotBrush = Brush.Parse("#22C55E");
    private static readonly IBrush ErrorDotBrush = Brush.Parse("#DC2626");
    private static readonly IBrush NormalTextBrush = Brush.Parse("#475569");
    private static readonly IBrush ErrorTextBrush = Brush.Parse("#B83227");

    public static readonly IBrush PaidStatusBrush = Brush.Parse("#15803D");
    public static readonly IBrush UnpaidStatusBrush = Brush.Parse("#B45309");
    public static readonly IBrush NeutralStatusBrush = Brush.Parse("#64748B");
    public static readonly IBrush SidebarActiveBorderBrush = Brush.Parse("#60A5FA");
    public static readonly IBrush SidebarDefaultBorderBrush = Brush.Parse("#22466B");

    public static string DisplayOrUnset(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "Chưa cập nhật" : value;

    public static void SetStatusMessage(TextBlock label, Border dot, string message, bool isError = false)
    {
        label.Text = message;
        dot.Background = isError ? ErrorDotBrush : SuccessDotBrush;
        label.Foreground = isError ? ErrorTextBrush : NormalTextBrush;
    }

    public static string? GetSelectedComboBoxText(ComboBox comboBox)
    {
        return comboBox.SelectedItem switch
        {
            ComboBoxItem item => item.Content?.ToString(),
            string str => str,
            _ => comboBox.SelectedItem?.ToString()
        };
    }

    public static int GetGenderIndex(string? gender) => gender switch
    {
        "Nam" => 0,
        "Nữ" => 1,
        "Khác" => 2,
        _ => -1
    };
}
