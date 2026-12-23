using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Drawing = System.Drawing;
using Drawing2D = System.Drawing.Drawing2D;
using Imaging = System.Drawing.Imaging;

namespace MinecraftServerLauncher.Services;

public static class ServerIconService
{
    public static string GetServerIconPath(string serverDir) =>
        Path.Combine(serverDir, "server-icon.png");

    public static ImageSource? LoadPreview(string serverDir)
    {
        var path = GetServerIconPath(serverDir);
        if (!File.Exists(path)) return null;

        try
        {
            var bytes = File.ReadAllBytes(path);
            using var ms = new MemoryStream(bytes);
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = ms;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    public static void SaveResizedIcon(string sourceImagePath, string serverDir)
    {
        Directory.CreateDirectory(serverDir);
        var destPath = GetServerIconPath(serverDir);

        using var src = Drawing.Image.FromFile(sourceImagePath);
        using var dest = new Drawing.Bitmap(64, 64, Imaging.PixelFormat.Format32bppArgb);
        using (var g = Drawing.Graphics.FromImage(dest))
        {
            g.InterpolationMode = Drawing2D.InterpolationMode.HighQualityBicubic;
            g.SmoothingMode = Drawing2D.SmoothingMode.HighQuality;
            g.PixelOffsetMode = Drawing2D.PixelOffsetMode.HighQuality;
            g.CompositingQuality = Drawing2D.CompositingQuality.HighQuality;
            g.Clear(Drawing.Color.Transparent);
            g.DrawImage(src, 0, 0, 64, 64);
        }

        dest.Save(destPath, Imaging.ImageFormat.Png);
    }

    public static void RemoveIcon(string serverDir)
    {
        var path = GetServerIconPath(serverDir);
        if (File.Exists(path))
            File.Delete(path);
    }
}
