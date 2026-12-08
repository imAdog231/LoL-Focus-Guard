using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LoLFocusGuard.Helpers;

public static class IconGenerator
{
    public static Icon CreateTrayIcon(bool isAutoSpamming = false)
    {
        using Bitmap bmp = RenderShieldBitmap(32, isAutoSpamming);
        IntPtr hIcon = bmp.GetHicon();
        try
        {
            using Icon temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    public static ImageSource CreateWindowIcon()
    {
        try
        {
            Uri icoUri = new("pack://application:,,,/Resources/app.ico", UriKind.Absolute);
            BitmapFrame frame = BitmapFrame.Create(icoUri);
            frame.Freeze();
            return frame;
        }
        catch
        {
            using Bitmap bmp = RenderShieldBitmap(64, false);
            using MemoryStream ms = new();
            bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
            ms.Position = 0;

            BitmapImage image = new();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = ms;
            image.EndInit();
            image.Freeze();
            return image;
        }
    }

    private static Bitmap RenderShieldBitmap(int size, bool isAutoSpamming)
    {
        Bitmap bmp = new(size, size);
        using Graphics g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(System.Drawing.Color.Transparent);

        float pad = size * 0.08f;
        float w = size - pad * 2;
        float h = size - pad * 2;

        using GraphicsPath shield = new();
        shield.AddPolygon(new[]
        {
            new PointF(pad + w * 0.50f, pad),
            new PointF(pad + w * 0.92f, pad + h * 0.16f),
            new PointF(pad + w * 0.86f, pad + h * 0.62f),
            new PointF(pad + w * 0.50f, pad + h * 0.96f),
            new PointF(pad + w * 0.14f, pad + h * 0.62f),
            new PointF(pad + w * 0.08f, pad + h * 0.16f)
        });

        using System.Drawing.Drawing2D.LinearGradientBrush bgBrush = new(
            new PointF(0, 0),
            new PointF(size, size),
            System.Drawing.Color.FromArgb(255, 22, 28, 36),
            System.Drawing.Color.FromArgb(255, 15, 20, 25));
        g.FillPath(bgBrush, shield);

        using System.Drawing.Pen borderPen = new(System.Drawing.Color.FromArgb(255, 200, 155, 60), Math.Max(1.5f, size * 0.07f));
        borderPen.LineJoin = LineJoin.Round;
        g.DrawPath(borderPen, shield);

        // Inner window-layers glyph
        using System.Drawing.Brush layerBrush = new SolidBrush(System.Drawing.Color.FromArgb(255, 10, 200, 185));
        float rx = pad + w * 0.30f;
        float ry = pad + h * 0.34f;
        float rw = w * 0.40f;
        float rh = h * 0.28f;
        g.FillRectangle(layerBrush, rx, ry, rw, rh);

        if (isAutoSpamming)
        {
            float dotSize = size * 0.36f;
            float dx = size - dotSize - 1f;
            float dy = size - dotSize - 1f;
            using System.Drawing.Brush ringBrush = new SolidBrush(System.Drawing.Color.White);
            using System.Drawing.Brush dotBrush = new SolidBrush(System.Drawing.Color.FromArgb(255, 239, 68, 68));
            g.FillEllipse(ringBrush, dx - 1.2f, dy - 1.2f, dotSize + 2.4f, dotSize + 2.4f);
            g.FillEllipse(dotBrush, dx, dy, dotSize, dotSize);
        }

        return bmp;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);
}
