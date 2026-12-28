using Microsoft.Data.Sqlite;
using System.IO;
using TodayTasks.Models;

namespace TodayTasks.Services;

public sealed class TaskRepository
{
    private readonly string _connectionString;

    public TaskRepository()
    {
        Directory.CreateDirectory(AppSettings.DataDirectory);
        var databasePath = Path.Combine(AppSettings.DataDirectory, "tasks.db");
        _connectionString = new SqliteConnectionStringBuilder { DataSource = databasePath }.ToString();
        Initialize();
    }

    private void Initialize()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS Tasks (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                TaskDate TEXT NOT NULL,
                Content TEXT NOT NULL,
                Status INTEGER NOT NULL DEFAULT 0,
                CreatedAt TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS IX_Tasks_TaskDate ON Tasks(TaskDate, Id);
            """;
        command.ExecuteNonQuery();
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    public List<TaskItem> GetForDate(DateOnly date)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, TaskDate, Content, Status, CreatedAt FROM Tasks WHERE TaskDate = $date ORDER BY Id";
        command.Parameters.AddWithValue("$date", date.ToString("yyyy-MM-dd"));
        using var reader = command.ExecuteReader();
        var tasks = new List<TaskItem>();
        while (reader.Read())
        {
            tasks.Add(new TaskItem
            {
                Id = reader.GetInt64(0),
                TaskDate = reader.GetString(1),
                Content = reader.GetString(2),
                Status = (TaskState)reader.GetInt32(3),
                CreatedAt = reader.GetString(4)
            });
        }
        return tasks;
    }

    public TaskItem? GetInProgress(DateOnly date)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, TaskDate, Content, Status, CreatedAt FROM Tasks WHERE Status = $status AND TaskDate = $date ORDER BY Id DESC LIMIT 1";
        command.Parameters.AddWithValue("$status", (int)TaskState.InProgress);
        command.Parameters.AddWithValue("$date", date.ToString("yyyy-MM-dd"));
        using var reader = command.ExecuteReader();
        return reader.Read() ? new TaskItem
        {
            Id = reader.GetInt64(0),
            TaskDate = reader.GetString(1),
            Content = reader.GetString(2),
            Status = (TaskState)reader.GetInt32(3),
            CreatedAt = reader.GetString(4)
        } : null;
    }

    public void Add(DateOnly date, string content)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(content.Length, TaskItem.MaxContentLength, nameof(content));
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO Tasks(TaskDate, Content, Status, CreatedAt) VALUES($date, $content, $status, $created)";
        command.Parameters.AddWithValue("$date", date.ToString("yyyy-MM-dd"));
        command.Parameters.AddWithValue("$content", content);
        command.Parameters.AddWithValue("$status", (int)TaskState.Pending);
        command.Parameters.AddWithValue("$created", DateTimeOffset.Now.ToString("O"));
        command.ExecuteNonQuery();
    }

    public void UpdateContent(long id, string content)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(content.Length, TaskItem.MaxContentLength, nameof(content));
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Tasks SET Content = $content WHERE Id = $id";
        command.Parameters.AddWithValue("$content", content);
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public void Delete(long id)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Tasks WHERE Id = $id";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public void SetStatus(TaskItem task, TaskState status)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        if (status == TaskState.InProgress)
        {
            using var reset = connection.CreateCommand();
            reset.Transaction = transaction;
            reset.CommandText = "UPDATE Tasks SET Status = $pending WHERE Status = $active AND TaskDate = $date";
            reset.Parameters.AddWithValue("$pending", (int)TaskState.Pending);
            reset.Parameters.AddWithValue("$active", (int)TaskState.InProgress);
            reset.Parameters.AddWithValue("$date", task.TaskDate);
            reset.ExecuteNonQuery();
        }

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "UPDATE Tasks SET Status = $status WHERE Id = $id";
        command.Parameters.AddWithValue("$status", (int)status);
        command.Parameters.AddWithValue("$id", task.Id);
        command.ExecuteNonQuery();
        transaction.Commit();
    }
}
