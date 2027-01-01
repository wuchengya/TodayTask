using System.Windows;

namespace TodayTasks;

public partial class TaskCompletionDialog : Window
{
    public string? Learning { get; private set; }

    public TaskCompletionDialog() => InitializeComponent();

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        Learning = string.IsNullOrWhiteSpace(LearningInput.Text) ? null : LearningInput.Text.Trim();
        DialogResult = true;
    }

    private void Skip_Click(object sender, RoutedEventArgs e)
    {
        Learning = null;
        DialogResult = true;
    }
}
