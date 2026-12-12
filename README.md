# EasyNote

[![License: GPL-3.0](https://img.shields.io/badge/license-GPL--3.0-blue.svg?style=flat-square)](LICENSE)
![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white&style=flat-square)
![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011-0078D4?logo=windows&logoColor=white&style=flat-square)
![WPF](https://img.shields.io/badge/UI-WPF-512BD4?style=flat-square)
![Touch](https://img.shields.io/badge/Input-Multi--Touch-00C46A?style=flat-square)
![Release](https://img.shields.io/github/v/release/AeYunDian/EasyNote?style=flat-square)

EasyNote 是一个为触屏教学一体机（如希沃智慧黑板）设计的课堂白板应用，基于 WPF / .NET 10。支持最多 10 指同时书写、矩形足迹橡皮、套索选择（移动/缩放/旋转/复制/删除）、页面缩略图侧栏与翻页、以及带全屏倒计时和提示音的课堂计时器。界面全屏无边框，深绿画布配悬浮 Dock，专为 1920×1080、无压感的红外触摸框调校。

## 功能

- **书写**：支持多点同时书写（受 Windows 触摸驱动限制，通常最多 10 指），12 种颜色 × 3 档粗细，圆头笔迹
- **橡皮**：矩形足迹，擦到哪断到哪（部分擦除），滑动到底可清除当前页
- **选择**：套索框选，支持拖动、缩放、旋转、复制、删除、全选
- **页面**：单文档最多 200 页，右侧缩略图侧栏定位跳页，支持加页
- **撤销 / 恢复**：按页快照，支持整段擦除与变换的回退
- **计时器**：六位 HH:MM:SS，逐位加减（不进位），倒计时到 0，剩余 3/2/1 秒与结束时提示音；5 秒无操作自动收成横条，可切换背景透明度
- **全屏倒计时**：整屏显示剩余时间，点击任意处退出
- **其他**：单实例运行（重复启动会唤醒已有窗口）、无边框全屏、深绿画布

## 环境要求

| 项 | 要求 |
| --- | --- |
| 系统 | Windows 10 / 11 |
| SDK | .NET 10 SDK |
| 显示 | 1920×1080，建议 100% 缩放 |
| 输入 | 支持多点触控的屏幕（鼠标可用） |

## 构建与运行

```powershell
dotnet build EasyNote.slnx -c Debug
dotnet run --project .\EasyNote\EasyNote.csproj
```

发布为单目录：

```powershell
dotnet publish .\EasyNote\EasyNote.csproj -c Release -r win-x64 --self-contained false
```

## 目录结构

```
EasyNote/
├─ App.xaml(.cs)                应用入口、单实例、启动画面
├─ Infrastructure/              单实例管道
├─ Features/
│  ├─ Drawing/                  InkSurface（笔迹/橡皮/套索）、InkModel、StrokePainter
│  ├─ Pages/                    缩略图渲染、页面侧栏
│  └─ Timer/                    倒计时模型
├─ Presentation/
│  ├─ Shell/                    ShellWindow（Dock/浮层/侧栏/层序）
│  ├─ Timer/                    计时器面板
│  └─ Splash/                   启动画面
├─ UI/                          自绘控件、图标、主题、音效
├─ Assets/Audio/                提示音
└─ docs/                        设计文档
```

代码按 `partial` 拆分为「主文件 + 输入 / 橡皮 / 选区 / 面板 / 侧栏 / 计时器」等部分，层序集中定义在 `Presentation/Shell/ZOrder.cs`。


## 说明

- 图标使用 Material Design Icons。
- 提示音文件位于 `EasyNote/Assets/Audio/`，随生成复制到输出目录。
- 本程序使用 GPLv3 协议开源。

Copyright 2026 AeYunDian. Licensed under GPL-3.0-only.
