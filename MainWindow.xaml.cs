using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using TodayTasks.Models;
using TodayTasks.Services;
using Forms = System.Windows.Forms;
using WpfButton = System.Windows.Controls.Button;

namespace TodayTasks;

public partial class MainWindow : Window
{
    private const string RunKeyPath = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";
    private const string RunValueName = "TodayTasks";
    private readonly TaskRepository _repository = new();
    private readonly WallpaperService _wallpaperService = new();
    private readonly DispatcherTimer _reminderTimer = new() { Interval = TimeSpan.FromMinutes(30) };
    private readonly Forms.NotifyIcon _trayIcon;
    private DateOnly _viewDate = DateOnly.FromDateTime(DateTime.Today);
    private bool _showingHistory;
    private bool _allowClose;
    private bool _initialized;

    public MainWindow()
    {
        InitializeComponent();
        _trayIcon = CreateTrayIcon();
        _reminderTimer.Tick += ReminderTimer_Tick;
        _reminderTimer.Start();

        AutoStartCheck.IsChecked = ReadAutoStart();
        if (ReadAutoStart() is null)
        {
            AutoStartCheck.IsChecked = true;
            SetAutoStart(true);
        }
        _initialized = true;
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
        _trayIcon.ShowBalloonTip(7000, "正在进行", activeTask.Content, Forms.ToolTipIcon.Info);
    }

    private void AddButton_Click(object sender, RoutedEventArgs e)
    {
        if (_repository.GetForDate(_viewDate).Count >= 10)
        {
            AppDialog.Info(this, "今天的任务已满", "每天最多添加 10 个任务。完成或删除现有任务后，可以继续管理今天的清单。", "知道了");
            return;
        }

        var dialog = new TaskTextDialog("新建任务") { Owner = this };
        if (dialog.ShowDialog() != true) return;
        _repository.Add(_viewDate, dialog.TaskContent);
        RefreshTasks();
    }

    private void EditTask_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not WpfButton { Tag: long id }) return;
        var task = _repository.GetForDate(_viewDate).FirstOrDefault(item => item.Id == id);
        if (task is null) return;
        var dialog = new TaskTextDialog("编辑任务", task.Content) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        _repository.UpdateContent(id, dialog.TaskContent);
        RefreshTasks();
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

        var nextStatus = task.Status switch
        {
            TaskState.Pending => TaskState.InProgress,
            TaskState.InProgress => TaskState.Completed,
            _ => TaskState.Pending
        };
        _repository.SetStatus(task, nextStatus);
        if (nextStatus == TaskState.Completed) SystemSounds.Asterisk.Play();
        RefreshTasks();
    }

    private void WallpaperButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = _wallpaperService.CreateAndSet(_viewDate, _repository.GetForDate(_viewDate));
            AppDialog.Info(this, "壁纸已更新", "当天任务已经重新排版并设置为桌面壁纸。\n\n旧的任务壁纸已清理，只保留当前这一张。", "知道了");
        }
        catch (Exception exception)
        {
            AppDialog.Info(this, "壁纸设置失败", exception.Message, "知道了", true);
        }
    }

    private void TodayNav_Click(object sender, RoutedEventArgs e)
    {
        _showingHistory = false;
        _viewDate = DateOnly.FromDateTime(DateTime.Today);
        RefreshTasks();
    }

    private void HistoryNav_Click(object sender, RoutedEventArgs e)
    {
        _showingHistory = true;
        _viewDate = DateOnly.FromDateTime(DateTime.Today).AddDays(-1);
        HistoryDatePicker.SelectedDate = _viewDate.ToDateTime(TimeOnly.MinValue);
        RefreshTasks();
    }

    private void HistoryDatePicker_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_showingHistory || HistoryDatePicker.SelectedDate is not DateTime date) return;
        _viewDate = DateOnly.FromDateTime(date);
        RefreshTasks();
    }

    private void AutoStartCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (!_initialized) return;
        SetAutoStart(AutoStartCheck.IsChecked == true);
    }

    private bool? ReadAutoStart()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
        return key?.GetValue(RunValueName) is string ? true : null;
    }

    private static void SetAutoStart(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
        if (!enabled)
        {
            key.DeleteValue(RunValueName, throwOnMissingValue: false);
            return;
        }

        var executable = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(executable)) return;
        key.SetValue(RunValueName, $"\"{executable}\"", RegistryValueKind.String);
    }

    private void RefreshTasks()
    {
        var tasks = _repository.GetForDate(_viewDate);
        TaskList.ItemsSource = tasks;
        TaskList.IsEnabled = !_showingHistory;
        var done = tasks.Count(task => task.Status == TaskState.Completed);
        var active = tasks.Count(task => task.Status == TaskState.InProgress);
        TotalCount.Text = tasks.Count.ToString();
        ActiveCount.Text = active.ToString();
        DoneCount.Text = done.ToString();

        var dateText = _viewDate.ToDateTime(TimeOnly.MinValue).ToString("yyyy年M月d日  dddd");
        DateSubtitle.Text = dateText;
        PageTitle.Text = _showingHistory ? "历史记录" : "今天";
        ListHeading.Text = _showingHistory ? "这一天的任务" : "今天要做";
        ListSubheading.Text = _showingHistory ? "按日期回看每天完成的事情" : "先专注于眼前的一件事";
        HistoryControls.Visibility = _showingHistory ? Visibility.Visible : Visibility.Collapsed;
        WallpaperButton.Visibility = _showingHistory ? Visibility.Collapsed : Visibility.Visible;
        AddButton.Visibility = _showingHistory ? Visibility.Collapsed : Visibility.Visible;
        AddButton.IsEnabled = !_showingHistory && tasks.Count < 10;
        AddButton.Content = tasks.Count >= 10 ? "已达 10 项上限" : "＋  新建任务";
        EmptyState.Visibility = tasks.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyTitle.Text = _showingHistory ? "这天没有任务记录" : "今天还没有任务";
        EmptyDescription.Text = _showingHistory ? "试试其他日期。" : "把想完成的事情记下来，开始今天的节奏。";
        UpdateNavigationState();
    }

    private void UpdateNavigationState()
    {
        var selectedBackground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(52, 58, 80));
        var selectedForeground = System.Windows.Media.Brushes.White;
        var normalBackground = System.Windows.Media.Brushes.Transparent;
        var normalForeground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(197, 202, 215));
        TodayNav.Background = _showingHistory ? normalBackground : selectedBackground;
        TodayNav.Foreground = _showingHistory ? normalForeground : selectedForeground;
        HistoryNav.Background = _showingHistory ? selectedBackground : normalBackground;
        HistoryNav.Foreground = _showingHistory ? selectedForeground : normalForeground;
    }
}
