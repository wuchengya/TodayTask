using System.Windows;
using Microsoft.Data.Sqlite;
using TodayTasks.Models;

namespace TodayTasks;

public partial class TaskTypeDialog : Window
{
    private readonly Func<string, bool> _saveType;
    private readonly string _conflictMessage;

    public TaskTypeDialog(TaskType? taskType, Func<string, bool> saveType)
    {
        InitializeComponent();
        Title = taskType is null ? "新增任务类型" : "编辑任务类型";
        TypeNameInput.Text = taskType?.Name ?? string.Empty;
        _saveType = saveType;
        _conflictMessage = taskType is null ? "该类型名称已存在。" : "该类型名称已存在，或要编辑的类型已被删除。";
        Loaded += (_, _) =>
        {
            TypeNameInput.Focus();
            TypeNameInput.SelectAll();
        };
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var name = TypeNameInput.Text.Trim();
        if (name.Length == 0)
        {
            ShowValidation("请输入类型名称。");
            return;
        }

        try
        {
            if (_saveType(name))
                DialogResult = true;
            else
                ShowValidation(_conflictMessage);
        }
        catch (SqliteException exception)
        {
            ShowValidation($"保存失败。{exception.Message}");
        }
    }

    private void ShowValidation(string message)
    {
        ValidationMessage.Text = message;
        ValidationMessage.Visibility = Visibility.Visible;
        TypeNameInput.Focus();
    }
}
