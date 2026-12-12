// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using EasyNote.Features.Drawing;

namespace EasyNote.Features.Pages;

/// <summary>
/// 把一页笔迹按比例画成缩略图。
/// </summary>
public static class ThumbnailRenderer
{
    public const double Width = 178;
    public const double Height = 100;

    public static BitmapSource Render(NotePage page, Size canvasSize)
    {
        var width = canvasSize.Width > 1 ? canvasSize.Width : 1920;
        var height = canvasSize.Height > 1 ? canvasSize.Height : 1080;
        var scale = Math.Min(Width / width, Height / height);
        var offsetX = (Width - width * scale) / 2;
        var offsetY = (Height - height * scale) / 2;

        var visual = new DrawingVisual();

        using (var dc = visual.RenderOpen())
        {
            var background = new SolidColorBrush(StrokePainter.CanvasColor);
            background.Freeze();
            dc.DrawRectangle(background, null, new Rect(0, 0, Width, Height));

            dc.PushTransform(new TranslateTransform(offsetX, offsetY));
            dc.PushTransform(new ScaleTransform(scale, scale));

            foreach (var stroke in page.Strokes)
            {
                StrokePainter.Draw(dc, stroke.Points, stroke.Color, stroke.Width);
            }

            dc.Pop();
            dc.Pop();
        }

        var bitmap = new RenderTargetBitmap((int)Width, (int)Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }
}
