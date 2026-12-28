# 今日任务

Windows x64 桌面任务提醒软件，使用 C#、WPF、.NET 10 和 SQLite。

## 功能

- 今日任务的创建、编辑、删除和查询
- 未做、正在做、已完成三种状态
- 同时只允许一个正在做的任务
- 完成任务时播放提示音
- 每天最多 10 个任务，每项最多 500 字
- 历史任务按日期查询
- 每隔 30 分钟提醒当前正在做的任务
- 任务栏与系统托盘运行
- 点击 X 收进托盘，点击 - 最小化到任务栏
- 一键生成并设置今日任务壁纸，可在设置中更改图片保存文件夹
- 可在设置中切换浅色和暗色主题
- Windows 登录后自动启动

## 构建

```powershell
dotnet build TodayTasks.csproj -c Release
dotnet publish TodayTasks.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

## 数据位置

运行时数据位于 `%LOCALAPPDATA%\TodayTasks`。
