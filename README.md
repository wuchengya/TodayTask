# 今日任务

Windows x64 桌面任务提醒软件，使用 C#、WPF、.NET 10 和 SQLite。

## 功能

- 今日任务的创建、编辑、删除和查询
- 未做、正在做、已完成三种状态
- 同时只允许一个正在做的任务
- 完成任务时播放提示音
- 每天最多 10 个任务，每项最多 500 字
- 新建任务时选择类型和 1 到 10 份的任务份数。可在「任务类型」中搜索、添加、改名和删除自定义类型
- 任务开始后可用加减按钮或进度条更新进度。提醒和壁纸会显示进度
- 完成任务时可记录收获，并在历史记录中查看
- 历史任务按日期查询
- 定时提醒当前正在做的任务，默认每 30 分钟，可在设置中调整为 1 到 1440 分钟
- 任务栏与系统托盘运行
- 点击 X 收进托盘，点击 - 最小化到任务栏
- 一键生成并设置今日任务壁纸，可在设置中更改图片保存文件夹
- 可在设置中切换浅色和暗色主题
- 默认在登录 Windows 后自动打开主窗口，可通过左下方的开关关闭

## 构建

```powershell
dotnet build TodayTasks.csproj -c Release
dotnet publish TodayTasks.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

## 数据位置

运行时数据位于 `%LOCALAPPDATA%\TodayTasks`。
