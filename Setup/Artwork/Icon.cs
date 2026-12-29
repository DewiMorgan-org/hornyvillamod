using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Original vector artwork. Rasterize each Windows size independently, using
// a simplified drawing at small sizes. The ICO contains transparent PNGs.
internal sealed partial class IconArt
{
    readonly DrawingContext dc;
    readonly bool small;
    public IconArt(DrawingContext context, int size)
    {
        dc = context;
        small = size <= 40;
    }

    static Color ColorOf(string hex) => (Color)ColorConverter.ConvertFromString("#" + hex);
    static Brush Ink(string hex) => new SolidColorBrush(ColorOf(hex));
    static Brush Fade(string top, string bottom) => new LinearGradientBrush(ColorOf(top), ColorOf(bottom), new Point(0, 0), new Point(0.2, 1));
    void Path(string shape, string top, string? bottom = null) =>
        dc.DrawGeometry(bottom == null ? Ink(top) : Fade(top, bottom), null, Geometry.Parse(shape));
    void Box(double x, double y, double w, double h, double r, string color, string? bottom = null) =>
        dc.DrawRoundedRectangle(bottom == null ? Ink(color) : Fade(color, bottom), null, new Rect(x, y, w, h), r, r);
    void Dot(double x, double y, double w, double h, string color) =>
        dc.DrawEllipse(Ink(color), null, new Point(x, y), w, h);
    void Star(double x, double y, double r, string color)
    {
        dc.PushTransform(new MatrixTransform(r, 0, 0, r, x, y));
        Path("M0,-1 Q.15,-.16 .88,0 Q.15,.16 0,1 Q-.15,.16 -.88,0 Q-.15,-.16 0,-1Z", color);
        dc.Pop();
    }
    public static BitmapSource Render(int size, Action<IconArt> draw)
    {
        var visual = new DrawingVisual();
        int pixels = size * 4;
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(pixels / 256d, pixels / 256d));
            draw(new IconArt(dc, size));
            dc.Pop();
        }
        var source = new RenderTargetBitmap(pixels, pixels, 96, 96, PixelFormats.Pbgra32);
        source.Render(visual);
        source.Freeze();
        var result = new TransformedBitmap(source, new ScaleTransform(.25, .25));
        result.Freeze();
        return result;
    }
    public static byte[] Png(BitmapSource image)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var data = new MemoryStream();
        encoder.Save(data);
        return data.ToArray();
    }
    public static void Write(string destination, Action<IconArt> draw)
    {
        int[] sizes = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256];
        var images = sizes.Select(size => Png(Render(size, draw))).ToArray();
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(destination))!);
        using var file = new BinaryWriter(File.Create(destination));
        file.Write((ushort)0);
        file.Write((ushort)1);
        file.Write((ushort)sizes.Length);
        int offset = 6 + sizes.Length * 16;
        for (int i = 0; i < sizes.Length; i++)
        {
            byte dimension = (byte)(sizes[i] % 256);
            file.Write(dimension);
            file.Write(dimension);
            file.Write((ushort)0);
            file.Write((ushort)1);
            file.Write((ushort)32);
            file.Write(images[i].Length);
            file.Write(offset);
            offset += images[i].Length;
        }
        foreach (var bytes in images) file.Write(bytes);
    }
}
