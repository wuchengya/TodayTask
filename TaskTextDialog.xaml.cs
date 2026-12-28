using System.Windows;
using TodayTasks.Models;

namespace TodayTasks;

public partial class TaskTextDialog : Window
{
    public string TaskContent => TaskInput.Text.Trim();

    public TaskTextDialog(string title, string? content = null)
    {
        InitializeComponent();
        DialogTitle.Text = title;
        TaskInput.Text = content ?? string.Empty;
        TaskInput.TextChanged += (_, _) => UpdateTaskLength();
        UpdateTaskLength();
        Loaded += (_, _) =>
        {
            TaskInput.Focus();
            TaskInput.CaretIndex = TaskInput.Text.Length;
        };
    }

    private void UpdateTaskLength() => TaskLength.Text = $"{TaskInput.Text.Length} / {TaskItem.MaxContentLength} 字";

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TaskInput.Text))
        {
            AppDialog.Info(this, "任务内容为空", "请输入任务内容后再保存。", "知道了");
            return;
        }

        if (TaskInput.Text.Length > TaskItem.MaxContentLength)
        {
            AppDialog.Info(this, "任务内容过长", $"请把任务内容缩短至 {TaskItem.MaxContentLength} 字以内。");
            return;
        }

        DialogResult = true;
    }
}
