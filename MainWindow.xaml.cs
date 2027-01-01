using System.IO;
using System.Media;
using System.Security;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;
using TodayTasks.Models;
using TodayTasks.Services;
using Forms = System.Windows.Forms;
using WpfButton = System.Windows.Controls.Button;

namespace TodayTasks;

public partial class MainWindow : Window
{
    private enum Page
    {
        Today,
        History,
        TaskTypes,
        Settings
    }

    private readonly TaskRepository _repository = new();
    private readonly WallpaperService _wallpaperService = new();
    private readonly DispatcherTimer _reminderTimer = new();
    private readonly Forms.NotifyIcon _trayIcon;
    private IReadOnlyList<TaskType> _taskTypes = [];
    private DateOnly _viewDate = DateOnly.FromDateTime(DateTime.Today);
    private Page _page;
    private bool _allowClose;

    public MainWindow()
    {
        InitializeComponent();
        _trayIcon = CreateTrayIcon();
        var reminderMinutes = AppSettings.ReminderIntervalMinutes;
        ReminderIntervalInput.Text = reminderMinutes.ToString();
        _reminderTimer.Interval = TimeSpan.FromMinutes(reminderMinutes);
        _reminderTimer.Tick += ReminderTimer_Tick;
        _reminderTimer.Start();
        InitializeAutoStart();
        RefreshTasks();
    }

    private Forms.NotifyIcon CreateTrayIcon()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("打开今日任务", null, (_, _) => RestoreWindow());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("退出程序", null, (_, _) => ExitApplication());

        var trayIcon = Environment.ProcessPath is { Length: > 0 } processPath
            ? System.Drawing.Icon.ExtractAssociatedIcon(processPath)
            : null;
        var icon = new Forms.NotifyIcon
        {
            Icon = trayIcon ?? System.Drawing.SystemIcons.Application,
            Text = "今日任务提醒",
            ContextMenuStrip = menu,
            Visible = true
        };
        icon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) RestoreWindow();
        };
        return icon;
    }

    private void RestoreWindow()
    {
        ShowInTaskbar = true;
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void ExitApplication()
    {
        _allowClose = true;
        _reminderTimer.Stop();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        Close();
    }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_allowClose) return;
        e.Cancel = true;
        CloseToTray();
    }

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized) MinimizeToTray();
    }

    private void MinimizeToTray()
    {
        ShowInTaskbar = true;
        _trayIcon.Visible = true;
        if (WindowState != WindowState.Minimized)
        {
            WindowState = WindowState.Minimized;
        }
    }

    private void CloseToTray()
    {
        ShowInTaskbar = false;
        _trayIcon.Visible = true;
        Hide();
    }

    private void ReminderTimer_Tick(object? sender, EventArgs e)
    {
        var activeTask = _repository.GetInProgress(DateOnly.FromDateTime(DateTime.Today));
        if (activeTask is null) return;
        _trayIcon.Visible = true;
        _trayIcon.ShowBalloonTip(7000, $"任务进度 {activeTask.ProgressText}", activeTask.Content, Forms.ToolTipIcon.Info);
    }

    private void AddButton_Click(object sender, RoutedEventArgs e)
    {
        if (_repository.GetForDate(_viewDate).Count >= 10)
        {
            AppDialog.Info(this, "今天的任务已满", "每天最多添加 10 个任务。删除一项后，可以继续添加新任务。", "知道了");
            return;
        }

        var dialog = new TaskTextDialog(_repository.GetTaskTypes()) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        if (!_repository.Add(_viewDate, dialog.TaskContent, dialog.ProgressTotal, dialog.TaskTypeId))
            AppDialog.Info(this, "无法保存任务", "选中的类型已被删除，请重新选择。", isError: true);
        RefreshTasks();
    }

    private void EditTask_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not WpfButton { Tag: long id }) return;
        var task = _repository.GetForDate(_viewDate).FirstOrDefault(item => item.Id == id);
        if (task is null) return;
        var dialog = new TaskTextDialog(_repository.GetTaskTypes(), task) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        if (!_repository.UpdateTask(id, dialog.TaskContent, dialog.ProgressTotal, dialog.TaskTypeId))
            AppDialog.Info(this, "无法保存任务", "任务或选中的类型已被删除，请刷新后再试。", isError: true);
        RefreshTasks();
    }

    private void DecreaseTaskProgress_Click(object sender, RoutedEventArgs e)
    {
        if (GetProgressTask(sender) is { } task) SaveTaskProgress(task, task.ProgressDone - 1);
    }

    private void IncreaseTaskProgress_Click(object sender, RoutedEventArgs e)
    {
        if (GetProgressTask(sender) is { } task) SaveTaskProgress(task, task.ProgressDone + 1);
    }

    private TaskItem? GetProgressTask(object sender) =>
        _page == Page.Today && sender is FrameworkElement { DataContext: TaskItem { CanUpdateProgress: true } task }
            ? task
            : null;

    private void TaskProgress_MouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
    {
        if (e.Delta == 0 || GetProgressTask(sender) is not { } task) return;
        e.Handled = true;
        SaveTaskProgress(task, task.ProgressDone + Math.Sign(e.Delta));
    }

    private void TaskProgress_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (GetProgressTask(sender) is not { } task || sender is not FrameworkElement track || track.ActualWidth <= 0)
            return;

        var fraction = e.GetPosition(track).X / track.ActualWidth;
        SaveTaskProgress(task, (int)Math.Ceiling(fraction * task.ProgressTotal));
        e.Handled = true;
    }

    private void SaveTaskProgress(TaskItem task, int progress)
    {
        var nextProgress = Math.Clamp(progress, 0, task.ProgressTotal);
        if (nextProgress == task.ProgressDone) return;

        try
        {
            if (_repository.UpdateProgress(task, nextProgress) is int savedProgress)
                task.ProgressDone = savedProgress;
            else
                RefreshTasks();
        }
        catch (SqliteException exception)
        {
            AppDialog.Info(this, "无法保存进度", exception.Message, isError: true);
        }
    }

    private void DeleteTask_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not WpfButton { Tag: long id }) return;
        var task = _repository.GetForDate(_viewDate).FirstOrDefault(item => item.Id == id);
        if (task is null) return;
        if (!AppDialog.Confirm(this, "删除任务", $"确定删除“{task.Content}”吗？", "删除", "保留")) return;
        _repository.Delete(id);
        RefreshTasks();
    }

    private void TaskAction_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not WpfButton { Tag: long id }) return;
        var task = _repository.GetForDate(_viewDate).FirstOrDefault(item => item.Id == id);
        if (task is null) return;

        if (task.Status == TaskState.InProgress)
        {
            var completionDialog = new TaskCompletionDialog { Owner = this };
            if (completionDialog.ShowDialog() != true) return;
            _repository.SetStatus(task, TaskState.Completed, completionDialog.Learning);
            SystemSounds.Asterisk.Play();
            RefreshTasks();
            return;
        }

        var nextStatus = task.Status switch
        {
            TaskState.Pending => TaskState.InProgress,
            _ => TaskState.Pending
        };
        _repository.SetStatus(task, nextStatus);
        RefreshTasks();
    }

    private void WallpaperButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = _wallpaperService.CreateAndSet(_viewDate, _repository.GetForDate(_viewDate), AppSettings.WallpaperDirectory);
            AppDialog.Info(this, "壁纸已更新", $"桌面壁纸已设置。图片保存在以下位置。\n\n{path}");
        }
        catch (Exception exception)
        {
            AppDialog.Info(this, "壁纸设置失败", exception.Message, "知道了", true);
        }
    }

    private void TodayNav_Click(object sender, RoutedEventArgs e)
    {
        ShowPage(Page.Today);
        _viewDate = DateOnly.FromDateTime(DateTime.Today);
        RefreshTasks();
    }

    private void HistoryNav_Click(object sender, RoutedEventArgs e)
    {
        ShowPage(Page.History);
        _viewDate = DateOnly.FromDateTime(DateTime.Today).AddDays(-1);
        HistoryDatePicker.SelectedDate = _viewDate.ToDateTime(TimeOnly.MinValue);
        RefreshTasks();
    }

    private void HistoryDatePicker_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_page != Page.History || HistoryDatePicker.SelectedDate is not DateTime date) return;
        _viewDate = DateOnly.FromDateTime(date);
        RefreshTasks();
    }

    private void TaskTypesNav_Click(object sender, RoutedEventArgs e)
    {
        RefreshTaskTypes();
        ShowPage(Page.TaskTypes);
    }

    private void AddTaskType_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new TaskTypeDialog(null, _repository.AddTaskType) { Owner = this };
        if (dialog.ShowDialog() == true) RefreshTaskTypes();
    }

    private void EditTaskType_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: TaskType { IsDefault: false } taskType }) return;
        var dialog = new TaskTypeDialog(taskType, name => _repository.RenameTaskType(taskType.Id, name)) { Owner = this };
        if (dialog.ShowDialog() == true) RefreshTaskTypes();
    }

    private void DeleteTaskType_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: TaskType { IsDefault: false } taskType }) return;
        var message = $"删除“{taskType.Name}”后，该类型下的任务会移到“{TaskType.DefaultName}”。";
        if (!AppDialog.Confirm(this, "删除任务类型", message, "删除", "取消")) return;

        try
        {
            _repository.DeleteTaskType(taskType.Id);
            RefreshTaskTypes();
        }
        catch (SqliteException exception)
        {
            AppDialog.Info(this, "无法删除任务类型", exception.Message, isError: true);
        }
    }

    private void RefreshTaskTypes()
    {
        _taskTypes = _repository.GetTaskTypes();
        FilterTaskTypes();
    }

    private void TaskTypeSearch_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (TaskTypesList is not null) FilterTaskTypes();
    }

    private void FilterTaskTypes()
    {
        var search = TaskTypeSearch.Text.Trim();
        TaskTypesList.ItemsSource = _taskTypes
            .Where(type => type.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase))
            .ToArray();
    }

    private void SettingsNav_Click(object sender, RoutedEventArgs e)
    {
        RefreshWallpaperFolder();
        RefreshThemeOptions();
        ShowPage(Page.Settings);
    }

    private void ChooseWallpaperFolder_Click(object sender, RoutedEventArgs e)
    {
        var currentFolder = AppSettings.WallpaperDirectory;
        var dialog = new OpenFolderDialog { Title = "选择图片保存文件夹" };
        if (Directory.Exists(currentFolder)) dialog.InitialDirectory = currentFolder;
        if (dialog.ShowDialog(this) == true) SaveWallpaperFolder(dialog.FolderName);
    }

    private void ResetWallpaperFolder_Click(object sender, RoutedEventArgs e) => SaveWallpaperFolder(null);

    private void SaveWallpaperFolder(string? path)
    {
        try
        {
            AppSettings.SetWallpaperDirectory(path);
            RefreshWallpaperFolder();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SecurityException)
        {
            AppDialog.Info(this, "无法保存图片位置", exception.Message, isError: true);
        }
    }

    private void RefreshWallpaperFolder()
    {
        var folder = AppSettings.WallpaperDirectory;
        WallpaperFolderPath.Text = folder;
        ResetWallpaperFolder.IsEnabled = !string.Equals(folder, AppSettings.DataDirectory, StringComparison.OrdinalIgnoreCase);
    }

    private void SaveReminderInterval_Click(object sender, RoutedEventArgs e)
    {
        ReminderIntervalStatus.Text = "";
        if (!int.TryParse(ReminderIntervalInput.Text, out var minutes) ||
            minutes is < AppSettings.MinReminderMinutes or > AppSettings.MaxReminderMinutes)
        {
            AppDialog.Info(this, "提醒间隔无效",
                $"请输入 {AppSettings.MinReminderMinutes} 到 {AppSettings.MaxReminderMinutes} 之间的整数分钟。", isError: true);
            ReminderIntervalInput.Focus();
            ReminderIntervalInput.SelectAll();
            return;
        }

        try
        {
            AppSettings.ReminderIntervalMinutes = minutes;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SecurityException)
        {
            AppDialog.Info(this, "无法保存提醒间隔", exception.Message, isError: true);
            return;
        }

        _reminderTimer.Stop();
        _reminderTimer.Interval = TimeSpan.FromMinutes(minutes);
        _reminderTimer.Start();
        ReminderIntervalInput.Text = minutes.ToString();
        ReminderIntervalStatus.Text = "已保存";
    }

    private void ReminderIntervalInput_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (ReminderIntervalStatus is not null) ReminderIntervalStatus.Text = "";
    }

    private void ThemeOption_Click(object sender, RoutedEventArgs e)
    {
        var app = (App)System.Windows.Application.Current;
        var useDarkTheme = DarkThemeOption.IsChecked == true;
        if (useDarkTheme == app.IsDarkTheme) return;

        try
        {
            AppSettings.UseDarkTheme = useDarkTheme;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SecurityException)
        {
            RefreshThemeOptions();
            AppDialog.Info(this, "无法保存主题", exception.Message, isError: true);
            return;
        }

        app.ApplyTheme(useDarkTheme);
    }

    private void RefreshThemeOptions()
    {
        var app = (App)System.Windows.Application.Current;
        LightThemeOption.IsChecked = !app.IsDarkTheme;
        DarkThemeOption.IsChecked = app.IsDarkTheme;
    }

    private void ShowPage(Page page)
    {
        _page = page;
        TasksPage.Visibility = page is Page.Today or Page.History ? Visibility.Visible : Visibility.Collapsed;
        TaskTypesPage.Visibility = page == Page.TaskTypes ? Visibility.Visible : Visibility.Collapsed;
        SettingsPage.Visibility = page == Page.Settings ? Visibility.Visible : Visibility.Collapsed;
        SetNavSelected(TodayNav, page == Page.Today);
        SetNavSelected(HistoryNav, page == Page.History);
        SetNavSelected(TaskTypesNav, page == Page.TaskTypes);
        SetNavSelected(SettingsNav, page == Page.Settings);
    }

    private void InitializeAutoStart()
    {
        try
        {
            var enabled = AppSettings.AutoStartEnabled;
            AppSettings.SyncAutoStart(enabled);
            AutoStartCheck.IsChecked = enabled;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SecurityException)
        {
            Loaded += (_, _) => AppDialog.Info(this, "无法配置开机启动", exception.Message, isError: true);
        }
    }

    private void AutoStartCheck_Click(object sender, RoutedEventArgs e)
    {
        var enabled = AutoStartCheck.IsChecked == true;
        try
        {
            AppSettings.SetAutoStart(enabled);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SecurityException)
        {
            AutoStartCheck.IsChecked = !enabled;
            AppDialog.Info(this, "无法保存开机启动设置", exception.Message, isError: true);
        }
    }

    private void RefreshTasks()
    {
        var showingHistory = _page == Page.History;
        var tasks = _repository.GetForDate(_viewDate);
        TaskList.ItemsSource = tasks;
        TaskList.IsEnabled = !showingHistory;
        var done = tasks.Count(task => task.Status == TaskState.Completed);
        var active = tasks.Count(task => task.Status == TaskState.InProgress);
        TotalCount.Text = tasks.Count.ToString();
        ActiveCount.Text = active.ToString();
        DoneCount.Text = done.ToString();

        var dateText = _viewDate.ToDateTime(TimeOnly.MinValue).ToString("yyyy年M月d日  dddd");
        DateSubtitle.Text = dateText;
        PageTitle.Text = showingHistory ? "历史记录" : "今天";
        ListHeading.Text = showingHistory ? "这一天的任务" : "今天要做";
        ListSubheading.Text = showingHistory ? "按日期回看每天完成的事情" : "先专注于眼前的一件事";
        HistoryControls.Visibility = showingHistory ? Visibility.Visible : Visibility.Collapsed;
        WallpaperButton.Visibility = showingHistory ? Visibility.Collapsed : Visibility.Visible;
        AddButton.Visibility = showingHistory ? Visibility.Collapsed : Visibility.Visible;
        AddButton.IsEnabled = !showingHistory && tasks.Count < 10;
        AddButton.Content = tasks.Count >= 10 ? "已达 10 项上限" : "＋  新建任务";
        EmptyState.Visibility = tasks.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyTitle.Text = showingHistory ? "这天没有任务记录" : "今天还没有任务";
        EmptyDescription.Text = showingHistory ? "试试其他日期。" : "把想完成的事情记下来，开始今天的节奏。";
    }

    private static void SetNavSelected(WpfButton button, bool selected)
    {
        if (selected) button.SetResourceReference(WpfButton.BackgroundProperty, "AccentLightBrush");
        else button.Background = System.Windows.Media.Brushes.Transparent;
        button.SetResourceReference(WpfButton.ForegroundProperty, selected ? "AccentBrush" : "MutedBrush");
    }
}
