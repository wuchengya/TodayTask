using System.Windows;
using Brush = System.Windows.Media.Brush;

namespace TodayTasks;

public partial class AppDialog : Window
{
    private AppDialog(string title, string message, string primaryText, string? secondaryText, bool isError)
    {
        InitializeComponent();
        DialogTitle.Text = title;
        DialogMessage.Text = message;
        PrimaryButton.Content = primaryText;
        SecondaryButton.Visibility = secondaryText is null ? Visibility.Collapsed : Visibility.Visible;
        if (secondaryText is not null) SecondaryButton.Content = secondaryText;
        if (isError)
        {
            var dangerBrush = (Brush)FindResource("DangerBrush");
            DialogGlyph.Text = "!";
            DialogGlyph.Foreground = (Brush)FindResource("AccentTextBrush");
            DialogBadge.Background = dangerBrush;
            PrimaryButton.Background = dangerBrush;
        }
    }

    public static void Info(Window owner, string title, string message, string primaryText = "知道了", bool isError = false)
    {
        var dialog = new AppDialog(title, message, primaryText, null, isError) { Owner = owner };
        dialog.ShowDialog();
    }

    public static bool Confirm(Window owner, string title, string message, string primaryText = "确定", string secondaryText = "取消")
    {
        var dialog = new AppDialog(title, message, primaryText, secondaryText, false) { Owner = owner };
        return dialog.ShowDialog() == true;
    }

    private void PrimaryButton_Click(object sender, RoutedEventArgs e) => DialogResult = true;
    private void SecondaryButton_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
