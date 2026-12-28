namespace TodayTasks.Models;

public enum TaskState
{
    Pending,
    InProgress,
    Completed
}

public sealed class TaskItem
{
    public const int MaxContentLength = 500;

    public long Id { get; init; }
    public required string TaskDate { get; init; }
    public required string Content { get; init; }
    public TaskState Status { get; init; }
    public required string CreatedAt { get; init; }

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
