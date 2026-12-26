using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using Meanwhile.Core;

public class TestPlatform : IPlatform
{
    public List<string> Lines = new List<string>();
    public Picture LoadPicture(string path)
    {
        using (var b = new Bitmap(path))
        using (var c = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppArgb))
        {
            for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++) c.SetPixel(x, y, b.GetPixel(x, y));
            var px = new int[b.Width * b.Height];
            BitmapData d = c.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(d.Scan0, px, 0, px.Length);
            c.UnlockBits(d);
            return new Picture(b.Width, b.Height, px);
        }
    }
    public void Log(string key, params object[] args) { Lines.Add(key + " " + string.Join(" ", args)); }

    public static void Save(Painter p, string path)
    {
        using (var b = new Bitmap(Painter.W, Painter.H, PixelFormat.Format32bppRgb))
        {
            BitmapData d = b.LockBits(new Rectangle(0, 0, Painter.W, Painter.H), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
            Marshal.Copy(p.Frame, 0, d.Scan0, p.Frame.Length);
            b.UnlockBits(d);
            b.Save(path, ImageFormat.Png);
        }
    }
}
