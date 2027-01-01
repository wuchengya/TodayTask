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
        using var transaction = connection.BeginTransaction(deferred: false);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"""
            CREATE TABLE IF NOT EXISTS TaskTypes (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL COLLATE NOCASE UNIQUE
            );
            INSERT INTO TaskTypes(Id, Name) VALUES($defaultTypeId, $defaultTypeName) ON CONFLICT(Id) DO NOTHING;
            CREATE TABLE IF NOT EXISTS Tasks (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                TaskDate TEXT NOT NULL,
                Content TEXT NOT NULL,
                Status INTEGER NOT NULL DEFAULT 0,
                CreatedAt TEXT NOT NULL,
                ProgressTotal INTEGER NOT NULL DEFAULT 1,
                ProgressDone INTEGER NOT NULL DEFAULT 0,
                Learning TEXT NOT NULL DEFAULT '',
                TaskTypeId INTEGER NOT NULL DEFAULT {TaskType.DefaultId}
            );
            CREATE INDEX IF NOT EXISTS IX_Tasks_TaskDate ON Tasks(TaskDate, Id);
            """;
        command.Parameters.AddWithValue("$defaultTypeId", TaskType.DefaultId);
        command.Parameters.AddWithValue("$defaultTypeName", TaskType.DefaultName);
        command.ExecuteNonQuery();

        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var columnCommand = connection.CreateCommand())
        {
            columnCommand.Transaction = transaction;
            columnCommand.CommandText = "PRAGMA table_info(Tasks)";
            using var reader = columnCommand.ExecuteReader();
            while (reader.Read()) columns.Add(reader.GetString(1));
        }

        foreach (var (name, definition) in new[]
                 {
                     ("ProgressTotal", "INTEGER NOT NULL DEFAULT 1"),
                     ("ProgressDone", "INTEGER NOT NULL DEFAULT 0"),
                     ("Learning", "TEXT NOT NULL DEFAULT ''"),
                     ("TaskTypeId", $"INTEGER NOT NULL DEFAULT {TaskType.DefaultId}")
                 })
        {
            if (columns.Contains(name)) continue;
            using var alterCommand = connection.CreateCommand();
            alterCommand.Transaction = transaction;
            alterCommand.CommandText = $"ALTER TABLE Tasks ADD COLUMN {name} {definition}";
            alterCommand.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    public List<TaskType> GetTaskTypes()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Name FROM TaskTypes ORDER BY Id <> $defaultTypeId, Name";
        command.Parameters.AddWithValue("$defaultTypeId", TaskType.DefaultId);
        using var reader = command.ExecuteReader();
        var types = new List<TaskType>();
        while (reader.Read()) types.Add(new TaskType(reader.GetInt64(0), reader.GetString(1)));
        return types;
    }

    public bool AddTaskType(string name)
    {
        name = name.Trim();
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(name.Length, TaskType.MaxNameLength);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO TaskTypes(Name) VALUES($name) ON CONFLICT(Name) DO NOTHING";
        command.Parameters.AddWithValue("$name", name);
        return command.ExecuteNonQuery() > 0;
    }

    public bool RenameTaskType(long id, string name)
    {
        if (id == TaskType.DefaultId) return false;
        name = name.Trim();
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(name.Length, TaskType.MaxNameLength);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE TaskTypes SET Name = $name
            WHERE Id = $id AND NOT EXISTS (SELECT 1 FROM TaskTypes WHERE Name = $name AND Id <> $id)
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$name", name);
        return command.ExecuteNonQuery() > 0;
    }

    public bool DeleteTaskType(long id)
    {
        if (id == TaskType.DefaultId) return false;
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using (var reassign = connection.CreateCommand())
        {
            reassign.Transaction = transaction;
            reassign.CommandText = "UPDATE Tasks SET TaskTypeId = $defaultTypeId WHERE TaskTypeId = $id";
            reassign.Parameters.AddWithValue("$defaultTypeId", TaskType.DefaultId);
            reassign.Parameters.AddWithValue("$id", id);
            reassign.ExecuteNonQuery();
        }

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "DELETE FROM TaskTypes WHERE Id = $id";
        command.Parameters.AddWithValue("$id", id);
        var deleted = command.ExecuteNonQuery() > 0;
        transaction.Commit();
        return deleted;
    }

    public List<TaskItem> GetForDate(DateOnly date)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectTasks + " WHERE t.TaskDate = $date ORDER BY t.Id";
        command.Parameters.AddWithValue("$date", date.ToString("yyyy-MM-dd"));
        using var reader = command.ExecuteReader();
        var tasks = new List<TaskItem>();
        while (reader.Read())
        {
            tasks.Add(ReadTask(reader));
        }
        return tasks;
    }

    public TaskItem? GetInProgress(DateOnly date)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectTasks + " WHERE t.Status = $status AND t.TaskDate = $date ORDER BY t.Id DESC LIMIT 1";
        command.Parameters.AddWithValue("$status", (int)TaskState.InProgress);
        command.Parameters.AddWithValue("$date", date.ToString("yyyy-MM-dd"));
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadTask(reader) : null;
    }

    private const string SelectTasks = """
        SELECT t.Id, t.TaskDate, t.Content, t.Status, t.CreatedAt, t.ProgressTotal, t.ProgressDone,
               t.Learning, tt.Id, tt.Name
        FROM Tasks AS t LEFT JOIN TaskTypes AS tt ON tt.Id = t.TaskTypeId
        """;

    private static TaskItem ReadTask(SqliteDataReader reader)
    {
        var learning = reader.GetString(7);
        return new TaskItem
        {
            Id = reader.GetInt64(0),
            TaskDate = reader.GetString(1),
            Content = reader.GetString(2),
            Status = (TaskState)reader.GetInt32(3),
            CreatedAt = reader.GetString(4),
            ProgressTotal = reader.GetInt32(5),
            ProgressDone = reader.GetInt32(6),
            Learning = string.IsNullOrWhiteSpace(learning) ? null : learning,
            TaskTypeId = reader.IsDBNull(8) ? TaskType.DefaultId : reader.GetInt64(8),
            TaskTypeName = reader.IsDBNull(9) ? TaskType.DefaultName : reader.GetString(9)
        };
    }

    public bool Add(DateOnly date, string content, int progressTotal, long taskTypeId)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(content.Length, TaskItem.MaxContentLength, nameof(content));
        ArgumentOutOfRangeException.ThrowIfLessThan(progressTotal, TaskItem.MinProgressTotal, nameof(progressTotal));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(progressTotal, TaskItem.MaxProgressTotal, nameof(progressTotal));
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Tasks(TaskDate, Content, Status, CreatedAt, ProgressTotal, TaskTypeId)
            SELECT $date, $content, $status, $created, $progressTotal, Id
            FROM TaskTypes WHERE Id = $taskTypeId
            """;
        command.Parameters.AddWithValue("$date", date.ToString("yyyy-MM-dd"));
        command.Parameters.AddWithValue("$content", content);
        command.Parameters.AddWithValue("$status", (int)TaskState.Pending);
        command.Parameters.AddWithValue("$created", DateTimeOffset.Now.ToString("O"));
        command.Parameters.AddWithValue("$progressTotal", progressTotal);
        command.Parameters.AddWithValue("$taskTypeId", taskTypeId);
        return command.ExecuteNonQuery() > 0;
    }

    public int? UpdateProgress(TaskItem task, int progressDone)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(progressDone, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(progressDone, task.ProgressTotal);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE Tasks SET ProgressDone = MIN($progressDone, ProgressTotal)
            WHERE Id = $id AND Status = $active
            RETURNING ProgressDone
            """;
        command.Parameters.AddWithValue("$progressDone", progressDone);
        command.Parameters.AddWithValue("$id", task.Id);
        command.Parameters.AddWithValue("$active", (int)TaskState.InProgress);
        return command.ExecuteScalar() is long savedProgress ? (int)savedProgress : null;
    }

    public bool UpdateTask(long id, string content, int progressTotal, long taskTypeId)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(content.Length, TaskItem.MaxContentLength, nameof(content));
        ArgumentOutOfRangeException.ThrowIfLessThan(progressTotal, TaskItem.MinProgressTotal, nameof(progressTotal));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(progressTotal, TaskItem.MaxProgressTotal, nameof(progressTotal));
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE Tasks
            SET Content = $content, TaskTypeId = $taskTypeId,
                ProgressTotal = CASE
                    WHEN Status = $active OR (Status = $pending AND ProgressDone = 0) THEN $progressTotal
                    ELSE ProgressTotal
                END,
                ProgressDone = CASE WHEN Status = $active THEN MIN(ProgressDone, $progressTotal) ELSE ProgressDone END
            WHERE Id = $id AND EXISTS (SELECT 1 FROM TaskTypes WHERE Id = $taskTypeId)
            """;
        command.Parameters.AddWithValue("$content", content);
        command.Parameters.AddWithValue("$taskTypeId", taskTypeId);
        command.Parameters.AddWithValue("$active", (int)TaskState.InProgress);
        command.Parameters.AddWithValue("$pending", (int)TaskState.Pending);
        command.Parameters.AddWithValue("$progressTotal", progressTotal);
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteNonQuery() > 0;
    }

    public void Delete(long id)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Tasks WHERE Id = $id";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public void SetStatus(TaskItem task, TaskState status, string? learning = null)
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
        command.CommandText = """
            UPDATE Tasks SET Status = $status,
                Learning = CASE WHEN $status = $completed THEN COALESCE($learning, Learning) ELSE Learning END
            WHERE Id = $id
            """;
        command.Parameters.AddWithValue("$status", (int)status);
        command.Parameters.AddWithValue("$completed", (int)TaskState.Completed);
        command.Parameters.AddWithValue("$learning", string.IsNullOrWhiteSpace(learning) ? DBNull.Value : (object)learning.Trim());
        command.Parameters.AddWithValue("$id", task.Id);
        command.ExecuteNonQuery();
        transaction.Commit();
    }
}
