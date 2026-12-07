using System;
using Avalonia.Controls;

namespace PartTimeManager.Views;

public partial class AdminWindow : Window
{
    public AdminWindow()
    {
        InitializeComponent();
        txtCurrentDate.Text = DateTime.Now.ToString("dd/MM/yyyy");
    }
}
