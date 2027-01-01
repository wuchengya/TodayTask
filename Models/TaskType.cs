namespace TodayTasks.Models;

public sealed record TaskType(long Id, string Name)
{
    public const long DefaultId = 1;
    public const string DefaultName = "未分类";
    public const int MaxNameLength = 40;

    public bool IsDefault => Id == DefaultId;
}
