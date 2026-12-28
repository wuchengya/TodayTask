using System.Windows;

namespace TodayTasks;

public partial class TaskTextDialog : Window
{
    public string TaskContent => TaskInput.Text.Trim();

    public TaskTextDialog(string title, string? content = null)
    {
        InitializeComponent();
        DialogTitle.Text = title;
        TaskInput.Text = content ?? string.Empty;
        Loaded += (_, _) =>
        {
            TaskInput.Focus();
            TaskInput.CaretIndex = TaskInput.Text.Length;
        };
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TaskInput.Text))
        {
            AppDialog.Info(this, "任务内容为空", "请输入任务内容后再保存。", "知道了");
            return;
        }

        DialogResult = true;
    }
}
