using System.ComponentModel;

namespace TodayTasks.Models;

public enum TaskState
{
    Pending,
    InProgress,
    Completed
}

public sealed class TaskItem : INotifyPropertyChanged
{
    public const int MaxContentLength = 500;
    public const int MinProgressTotal = 1;
    public const int MaxProgressTotal = 10;

    private int _progressDone;

    public event PropertyChangedEventHandler? PropertyChanged;

    public long Id { get; init; }
    public required string TaskDate { get; init; }
    public required string Content { get; init; }
    public TaskState Status { get; init; }
    public int ProgressTotal { get; init; } = MinProgressTotal;
    public int ProgressDone
    {
        get => _progressDone;
        set
        {
            if (_progressDone == value) return;
            _progressDone = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ProgressDone)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ProgressText)));
        }
    }
    public string? Learning { get; init; }
    public long TaskTypeId { get; init; } = TaskType.DefaultId;
    public string TaskTypeName { get; init; } = TaskType.DefaultName;
    public required string CreatedAt { get; init; }

    public string ProgressText => $"{ProgressDone}/{ProgressTotal}";
    public bool CanUpdateProgress => Status == TaskState.InProgress;
    public bool CanEditProgressTotal => CanUpdateProgress || (Status == TaskState.Pending && ProgressDone == 0);

    public string StatusText => Status switch
    {
        TaskState.InProgress => "正在做",
        TaskState.Completed => "已完成",
        _ => "未做"
    };

    public string ActionText => Status switch
    {
        TaskState.InProgress => "完成",
        TaskState.Completed => "恢复",
        _ => "开始"
    };
}
