// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace EasyNote.Features.Drawing;

/// <summary>
/// 输入层：触摸 / 鼠标事件，以及按当前工具分发到笔、橡皮、选择。
/// </summary>
public sealed partial class InkSurface
{
    // ---------------------------------------------------------------- 输入

    protected override void OnTouchDown(TouchEventArgs e)
    {
        e.Handled = true;
        CaptureTouch(e.TouchDevice);
        Begin(e.TouchDevice.Id, e.GetTouchPoint(this).Position);
    }

    protected override void OnTouchMove(TouchEventArgs e)
    {
        e.Handled = true;
        Move(e.TouchDevice.Id, e.GetTouchPoint(this).Position);
    }

    protected override void OnTouchUp(TouchEventArgs e)
    {
        e.Handled = true;
        ReleaseTouchCapture(e.TouchDevice);
        End(e.TouchDevice.Id, e.GetTouchPoint(this).Position);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (e.StylusDevice != null)
        {
            return;
        }

        e.Handled = true;
        CaptureMouse();
        Begin(-1, e.GetPosition(this));
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!IsMouseCaptured)
        {
            return;
        }

        Move(-1, e.GetPosition(this));
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (!IsMouseCaptured)
        {
            return;
        }

        e.Handled = true;
        ReleaseMouseCapture();
        End(-1, e.GetPosition(this));
    }

    private void Begin(int id, Point p)
    {
        switch (_tool)
        {
            case ToolKind.Pen:
                BeginStroke(id, p);
                break;
            case ToolKind.Eraser:
                BeginErase(id, p);
                break;
            case ToolKind.Select:
                BeginSelect(id, p);
                break;
        }
    }

    private void Move(int id, Point p)
    {
        switch (_tool)
        {
            case ToolKind.Pen:
                MoveStroke(id, p);
                break;
            case ToolKind.Eraser:
                MoveErase(id, p);
                break;
            case ToolKind.Select:
                MoveSelect(id, p);
                break;
        }
    }

    private void End(int id, Point p)
    {
        switch (_tool)
        {
            case ToolKind.Pen:
                EndStroke(id);
                break;
            case ToolKind.Eraser:
                EndErase(id);
                break;
            case ToolKind.Select:
                EndSelect(id, p);
                break;
        }
    }
}
