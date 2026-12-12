// SPDX-License-Identifier: GPL-3.0-only
namespace EasyNote.Presentation.Shell;

/// <summary>
/// 主窗口内的层序。数值越大越靠上。
/// </summary>
public static class ZOrder
{
    public const int Canvas = 0;
    public const int Dock = 10;
    public const int Timer = 15;
    public const int Flyout = 20;
    public const int Sidebar = 30;
    public const int SelectionBar = 40;
    public const int Fullscreen = 100;
    public const int TestWatermark = 1000;
}
