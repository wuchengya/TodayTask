using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Linq;
using TodayTasks.Models;
using DrawingFont = System.Drawing.Font;
using DrawingColor = System.Drawing.Color;
using DrawingPointF = System.Drawing.PointF;
using DrawingRectangleF = System.Drawing.RectangleF;

namespace TodayTasks.Services;

public sealed class WallpaperService
{
    private const uint SetDesktopWallpaper = 0x0014;
    private const uint UpdateIniFile = 0x0001;
    private const uint SendChange = 0x0002;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SystemParametersInfo(uint action, uint parameter, string value, uint flags);

    public string CreateAndSet(DateOnly date, IReadOnlyList<TaskItem> tasks, string outputDirectory)
    {
        var path = SaveImage(date, tasks, outputDirectory);
        if (!SystemParametersInfo(SetDesktopWallpaper, 0, path, UpdateIniFile | SendChange))
        {
            throw new InvalidOperationException($"Windows 没能设置壁纸。错误码 {Marshal.GetLastWin32Error()}。\n图片已保存到 {path}");
        }
        return path;
    }

    internal static string SaveImage(DateOnly date, IReadOnlyList<TaskItem> tasks, string outputDirectory)
    {
        var bounds = System.Windows.Forms.Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, 1920, 1080);
        Directory.CreateDirectory(outputDirectory);
        var path = Path.Combine(outputDirectory, "today-wallpaper.jpg");

        using var bitmap = new Bitmap(bounds.Width, bounds.Height);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        using var background = new LinearGradientBrush(new Rectangle(0, 0, bounds.Width, bounds.Height),
            DrawingColor.FromArgb(20, 27, 47), DrawingColor.FromArgb(48, 47, 91), 25f);
        graphics.FillRectangle(background, 0, 0, bounds.Width, bounds.Height);
        using var glow = new SolidBrush(DrawingColor.FromArgb(28, 125, 113, 219));
        graphics.FillEllipse(glow, bounds.Width - bounds.Width / 2, -bounds.Height / 2, bounds.Width, bounds.Height);

        var marginX = Math.Max(64, bounds.Width * 0.075f);
        var marginY = Math.Max(60, bounds.Height * 0.08f);
        using var titleFont = new DrawingFont("Segoe UI", Math.Max(23, bounds.Height / 34f), FontStyle.Bold);
        using var dateFont = new DrawingFont("Segoe UI", Math.Max(12, bounds.Height / 82f), FontStyle.Regular);
        using var textBrush = new SolidBrush(DrawingColor.FromArgb(245, 247, 255));
        using var mutedBrush = new SolidBrush(DrawingColor.FromArgb(170, 191, 205, 230));
        graphics.DrawString("TODAY'S TASKS", titleFont, textBrush, marginX, marginY);
        graphics.DrawString(date.ToString("yyyy年M月d日  dddd"), dateFont, mutedBrush, marginX + 2, marginY + titleFont.GetHeight(graphics) + 9);

        if (tasks.Count == 0)
        {
            using var emptyFont = new DrawingFont("Segoe UI", Math.Max(16, bounds.Height / 55f), FontStyle.Regular);
            graphics.DrawString("今天还没有任务", emptyFont, mutedBrush, marginX, marginY + 120);
        }
        else
        {
            DrawTasks(graphics, bounds, tasks, marginX, marginY, titleFont, textBrush, mutedBrush);
        }

        var temporaryPath = Path.Combine(outputDirectory, $".today-wallpaper-{Guid.NewGuid():N}.tmp");
        try
        {
            bitmap.Save(temporaryPath, ImageFormat.Jpeg);
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }

        var normalizedDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(outputDirectory));
        if (string.Equals(normalizedDirectory, AppSettings.DataDirectory, StringComparison.OrdinalIgnoreCase))
        {
            ClearPreviousWallpapers(outputDirectory, path);
        }

        return path;
    }

    private static void ClearPreviousWallpapers(string directory, string currentPath)
    {
        var candidates = Directory.EnumerateFiles(directory, "today-wallpaper*.jpg")
            .Concat(Directory.EnumerateFiles(directory, "wallpaper-*.jpg"));
        foreach (var candidate in candidates)
        {
            if (string.Equals(candidate, currentPath, StringComparison.OrdinalIgnoreCase)) continue;
            try { File.Delete(candidate); } catch (IOException) { }
        }
    }

    private static void DrawTasks(Graphics graphics, Rectangle bounds, IReadOnlyList<TaskItem> tasks,
        float marginX, float marginY, DrawingFont titleFont, Brush textBrush, Brush mutedBrush)
    {
        var top = marginY + titleFont.GetHeight(graphics) + Math.Max(58, bounds.Height * 0.095f);
        var bottom = bounds.Height - marginY;
        var horizontalGap = Math.Max(16, bounds.Width * 0.015f);
        var verticalGap = Math.Max(14, bounds.Height * 0.014f);
        var availableWidth = bounds.Width - 2 * marginX;
        var availableHeight = bottom - top;
        var initialFontSize = Math.Clamp(bounds.Height / 48f, 15f, 25f);

        for (var fontSize = initialFontSize; fontSize >= 8; fontSize -= 0.5f)
        {
            using var taskFont = new DrawingFont("Segoe UI", fontSize, FontStyle.Regular);
            using var statusFont = new DrawingFont("Segoe UI", Math.Max(8, fontSize * 0.68f), FontStyle.Regular);

            for (var columns = 1; columns <= Math.Min(4, tasks.Count); columns++)
            {
                var rows = (int)Math.Ceiling(tasks.Count / (double)columns);
                var cardWidth = (availableWidth - horizontalGap * (columns - 1)) / columns;
                var cardHeights = new float[tasks.Count];
                var columnHeights = new float[columns];

                for (var index = 0; index < tasks.Count; index++)
                {
                    var textWidth = Math.Max(80, cardWidth - 46);
                    var contentSize = graphics.MeasureString(tasks[index].Content, taskFont, (int)textWidth);
                    cardHeights[index] = Math.Max(82, contentSize.Height + statusFont.GetHeight(graphics) * 2 + 32);
                    columnHeights[index % columns] += cardHeights[index];
                }

                var fits = columnHeights.All(height => height + verticalGap * Math.Max(0, rows - 1) <= availableHeight);
                if (!fits) continue;

                DrawTaskCards(graphics, tasks, columns, rows, cardWidth, cardHeights, marginX, top,
                    horizontalGap, verticalGap, taskFont, statusFont, textBrush, mutedBrush);
                return;
            }
        }

        using var fallbackFont = new DrawingFont("Segoe UI", 8, FontStyle.Regular);
        var fallbackY = top;
        foreach (var task in tasks)
        {
            var text = $"• [{task.StatusText} · 进度 {task.ProgressText}]   {task.Content}";
            graphics.DrawString(text, fallbackFont, textBrush, new DrawingRectangleF(marginX, fallbackY, availableWidth, fallbackFont.GetHeight(graphics) * 2));
            fallbackY += fallbackFont.GetHeight(graphics) * 2;
        }
    }

    private static void DrawTaskCards(Graphics graphics, IReadOnlyList<TaskItem> tasks, int columns, int rows,
        float cardWidth, IReadOnlyList<float> cardHeights, float marginX, float top, float horizontalGap,
        float verticalGap, DrawingFont taskFont, DrawingFont statusFont, Brush textBrush, Brush mutedBrush)
    {
        var columnY = Enumerable.Repeat(top, columns).ToArray();
        for (var index = 0; index < tasks.Count; index++)
        {
            var task = tasks[index];
            var column = index % columns;
            var x = marginX + column * (cardWidth + horizontalGap);
            var y = columnY[column];
            var cardHeight = cardHeights[index];
            var card = new RectangleF(x, y, cardWidth, cardHeight);
            var cardColor = DrawingColor.FromArgb(40, 255, 255, 255);
            using var cardBrush = new SolidBrush(cardColor);
            using var cardPath = RoundedRectangle(card, 14);
            graphics.FillPath(cardBrush, cardPath);

            var statusColor = task.Status switch
            {
                TaskState.InProgress => DrawingColor.FromArgb(177, 158, 255),
                TaskState.Completed => DrawingColor.FromArgb(126, 215, 184),
                _ => DrawingColor.FromArgb(202, 209, 226)
            };
            using var statusBrush = new SolidBrush(statusColor);
            graphics.FillEllipse(statusBrush, x + 15, y + 18, 9, 9);
            var content = $"{index + 1:00}   {task.Content}";
            graphics.DrawString(content, taskFont, textBrush,
                new RectangleF(x + 34, y + 12, cardWidth - 48, cardHeight - statusFont.GetHeight(graphics) - 19));
            var statusY = y + cardHeight - statusFont.GetHeight(graphics) * 2 - 14;
            graphics.DrawString($"{task.StatusText}  进度 {task.ProgressText}", statusFont, statusBrush,
                new PointF(x + 34, statusY));

            var track = new RectangleF(x + 34, y + cardHeight - 9, cardWidth - 50, 4);
            using var trackBrush = new SolidBrush(DrawingColor.FromArgb(65, 230, 239, 233));
            graphics.FillRectangle(trackBrush, track);
            if (task.ProgressDone > 0)
            {
                var progress = new RectangleF(track.X, track.Y,
                    track.Width * task.ProgressDone / task.ProgressTotal, track.Height);
                using var progressBrush = new SolidBrush(statusColor);
                graphics.FillRectangle(progressBrush, progress);
            }

            columnY[column] += cardHeight + verticalGap;
        }
    }

    private static GraphicsPath RoundedRectangle(RectangleF rectangle, float radius)
    {
        var path = new GraphicsPath();
        var diameter = radius * 2;
        path.AddArc(rectangle.X, rectangle.Y, diameter, diameter, 180, 90);
        path.AddArc(rectangle.Right - diameter, rectangle.Y, diameter, diameter, 270, 90);
        path.AddArc(rectangle.Right - diameter, rectangle.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(rectangle.X, rectangle.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}
