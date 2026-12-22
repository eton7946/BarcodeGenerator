using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;

namespace BarcodeOceanLocal.Services;

public static class TrayIconHelper
{
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public static (Icon TrayIcon, BitmapImage WindowIcon) CreateAppIcons()
    {
        using Bitmap bmp64 = DrawBrandBitmap(64);
        using Bitmap bmp32 = DrawBrandBitmap(32);

        IntPtr hIcon = bmp32.GetHicon();
        Icon tempIcon = Icon.FromHandle(hIcon);
        Icon clonedIcon = (Icon)tempIcon.Clone();
        DestroyIcon(hIcon);

        using var ms = new MemoryStream();
        bmp64.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
        ms.Position = 0;

        var wpfImg = new BitmapImage();
        wpfImg.BeginInit();
        wpfImg.CacheOption = BitmapCacheOption.OnLoad;
        wpfImg.StreamSource = ms;
        wpfImg.EndInit();
        wpfImg.Freeze();

        return (clonedIcon, wpfImg);
    }

    private static Bitmap DrawBrandBitmap(int size)
    {
        var bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        float pad = size * 0.04f;
        float box = size - pad * 2f;
        float radius = size * 0.22f;

        using (GraphicsPath path = CreateRoundedRect(pad, pad, box, box, radius))
        using (var brush = new LinearGradientBrush(
                   new PointF(0, 0), new PointF(size, size),
                   Color.FromArgb(37, 99, 235), Color.FromArgb(29, 78, 216)))
        {
            g.FillPath(brush, path);
        }

        // 左半部繪製白色一維條碼線條，右半部繪製 QR 定位塊
        using var whiteBrush = new SolidBrush(Color.White);
        float top = size * 0.23f;
        float h = size * 0.54f;

        g.FillRectangle(whiteBrush, size * 0.19f, top, Math.Max(2f, size * 0.08f), h);
        g.FillRectangle(whiteBrush, size * 0.32f, top, Math.Max(1.5f, size * 0.045f), h);
        g.FillRectangle(whiteBrush, size * 0.42f, top, Math.Max(2f, size * 0.075f), h);

        // 右上 QR 眼框與右下點陣
        float qx = size * 0.56f;
        float qs = size * 0.25f;
        using var whitePen = new Pen(Color.White, Math.Max(1.8f, size * 0.055f));
        g.DrawRectangle(whitePen, qx, top + size * 0.02f, qs, qs);

        float dot = Math.Max(2f, size * 0.09f);
        g.FillRectangle(whiteBrush, qx, top + h - dot, dot, dot);
        g.FillRectangle(whiteBrush, qx + qs - dot + size * 0.02f, top + h - dot, dot, dot);

        return bmp;
    }

    private static GraphicsPath CreateRoundedRect(float x, float y, float width, float height, float radius)
    {
        var path = new GraphicsPath();
        float d = radius * 2f;
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + width - d, y, d, d, 270, 90);
        path.AddArc(x + width - d, y + height - d, d, d, 0, 90);
        path.AddArc(x, y + height - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
