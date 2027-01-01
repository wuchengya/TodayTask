using System.Windows;
using TodayTasks.Models;

namespace TodayTasks;

public partial class TaskTextDialog : Window
{
    public string TaskContent => TaskInput.Text.Trim();
    public int ProgressTotal => (int)ProgressTotalInput.SelectedItem;
    public long TaskTypeId => (long)TaskTypeInput.SelectedValue;

    public TaskTextDialog(IReadOnlyList<TaskType> taskTypes, TaskItem? task = null)
    {
        InitializeComponent();
        Title = DialogTitle.Text = task is null ? "新建任务" : "编辑任务";
        TaskInput.Text = task?.Content ?? string.Empty;
        TaskTypeInput.ItemsSource = taskTypes;
        if (task is not null)
            TaskTypeInput.SelectedValue = task.TaskTypeId;

        ProgressTotalInput.ItemsSource = Enumerable.Range(
            TaskItem.MinProgressTotal, TaskItem.MaxProgressTotal - TaskItem.MinProgressTotal + 1);
        ProgressTotalInput.SelectedItem = task?.ProgressTotal ?? TaskItem.MinProgressTotal;
        ProgressTotalInput.IsEnabled = task?.CanEditProgressTotal ?? true;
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

        if (TaskTypeInput.SelectedValue is not long)
        {
            AppDialog.Info(this, "请选择任务类型", "选择一个任务类型后即可保存。");
            TaskTypeInput.Focus();
            return;
        }

        DialogResult = true;
    }
}
