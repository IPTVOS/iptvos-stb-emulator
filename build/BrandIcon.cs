// MSBuild task (RoslynCodeTaskFactory, see the app project): writes the app
// icon, the IPTV OS mark, as a Windows .ico. The mark is drawn from its vector
// shapes (iptvos-mark.svg of the IPTV OS brand kit, viewBox 0 0 32 32), so the
// repository holds no binary image and every build makes the same file.
using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

public sealed class WriteBrandIcon : Task
{
    private static readonly int[] Sizes = { 16, 20, 24, 32, 40, 48, 64, 256 };

    // #0b1220, the square of the mark; the bar and the play sign are white.
    private const double DarkR = 0x0b, DarkG = 0x12, DarkB = 0x20;

    [Required]
    public string OutputFile { get; set; }

    public override bool Execute()
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(OutputFile));
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.WriteAllBytes(OutputFile, Ico());
        Log.LogMessage(MessageImportance.Low, "Wrote the app icon to " + OutputFile);
        return true;
    }

    private static byte[] Ico()
    {
        var images = new List<byte[]>();
        foreach (var size in Sizes)
        {
            images.Add(Dib(size));
        }

        using (var ms = new MemoryStream())
        using (var w = new BinaryWriter(ms))
        {
            w.Write((ushort)0);
            w.Write((ushort)1); // icon
            w.Write((ushort)Sizes.Length);
            var offset = 6 + 16 * Sizes.Length;
            for (var i = 0; i < Sizes.Length; i++)
            {
                w.Write((byte)(Sizes[i] >= 256 ? 0 : Sizes[i]));
                w.Write((byte)(Sizes[i] >= 256 ? 0 : Sizes[i]));
                w.Write((byte)0); // no palette
                w.Write((byte)0);
                w.Write((ushort)1); // planes
                w.Write((ushort)32); // bits per pixel
                w.Write(images[i].Length);
                w.Write(offset);
                offset += images[i].Length;
            }

            foreach (var image in images)
            {
                w.Write(image);
            }

            w.Flush();
            return ms.ToArray();
        }
    }

    /// <summary>A 32-bit BGRA bitmap with an empty AND mask, as stored in an .ico.</summary>
    private static byte[] Dib(int size)
    {
        var pixels = Render(size);
        var maskRow = ((size + 31) / 32) * 4;
        using (var ms = new MemoryStream())
        using (var w = new BinaryWriter(ms))
        {
            w.Write(40); // BITMAPINFOHEADER
            w.Write(size);
            w.Write(size * 2); // colour and mask
            w.Write((ushort)1);
            w.Write((ushort)32);
            w.Write(0); // BI_RGB
            w.Write(size * size * 4 + maskRow * size);
            w.Write(0);
            w.Write(0);
            w.Write(0);
            w.Write(0);
            for (var y = size - 1; y >= 0; y--) // bottom-up
            {
                w.Write(pixels, y * size * 4, size * 4);
            }

            w.Write(new byte[maskRow * size]);
            w.Flush();
            return ms.ToArray();
        }
    }

    private static byte[] Render(int size)
    {
        var play = PlaySign();
        var n = size >= 128 ? 4 : 8; // samples per axis
        var unit = 32.0 / size;
        var result = new byte[size * size * 4];
        for (var py = 0; py < size; py++)
        {
            for (var px = 0; px < size; px++)
            {
                int inSquare = 0, inWhite = 0;
                for (var sy = 0; sy < n; sy++)
                {
                    for (var sx = 0; sx < n; sx++)
                    {
                        var x = (px + (sx + 0.5) / n) * unit;
                        var y = (py + (sy + 0.5) / n) * unit;
                        if (!InRoundedRect(x, y, 0, 0, 32, 32, 8))
                        {
                            continue;
                        }

                        inSquare++;
                        if (InRoundedRect(x, y, 8, 9, 11.6, 23, 1.2) || InPolygon(x, y, play))
                        {
                            inWhite++;
                        }
                    }
                }

                var i = (py * size + px) * 4;
                if (inSquare == 0)
                {
                    continue;
                }

                var white = (double)inWhite / inSquare;
                result[i] = Channel(DarkB, white);
                result[i + 1] = Channel(DarkG, white);
                result[i + 2] = Channel(DarkR, white);
                result[i + 3] = (byte)Math.Round(255.0 * inSquare / (n * n));
            }
        }

        return result;
    }

    private static byte Channel(double dark, double white) => (byte)Math.Round(dark + (255 - dark) * white);

    private static bool InRoundedRect(double x, double y, double x0, double y0, double x1, double y1, double r)
    {
        if (x < x0 || x > x1 || y < y0 || y > y1)
        {
            return false;
        }

        var dx = Math.Max(Math.Max(x0 + r - x, x - (x1 - r)), 0);
        var dy = Math.Max(Math.Max(y0 + r - y, y - (y1 - r)), 0);
        return dx * dx + dy * dy <= r * r;
    }

    // The play sign of the mark: "M14.4 10.3c0-1 1.1-1.6 1.9-1.1l8.3 5.7c.8.5.8 1.7 0 2.2
    // l-8.3 5.7c-.8.5-1.9-.1-1.9-1.1z", with the curves flattened.
    private static List<double[]> PlaySign()
    {
        var p = new List<double[]>();
        Curve(p, 14.4, 10.3, 14.4, 9.3, 15.5, 8.7, 16.3, 9.2);
        Curve(p, 24.6, 14.9, 25.4, 15.4, 25.4, 16.6, 24.6, 17.1);
        Curve(p, 16.3, 22.8, 15.5, 23.3, 14.4, 22.7, 14.4, 21.7);
        return p;
    }

    private static void Curve(List<double[]> points, double x0, double y0, double x1, double y1, double x2, double y2, double x3, double y3)
    {
        const int Steps = 16;
        for (var s = 0; s <= Steps; s++)
        {
            var t = (double)s / Steps;
            var u = 1 - t;
            points.Add(new[]
            {
                u * u * u * x0 + 3 * u * u * t * x1 + 3 * u * t * t * x2 + t * t * t * x3,
                u * u * u * y0 + 3 * u * u * t * y1 + 3 * u * t * t * y2 + t * t * t * y3,
            });
        }
    }

    private static bool InPolygon(double x, double y, List<double[]> poly)
    {
        var inside = false;
        for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
        {
            double xi = poly[i][0], yi = poly[i][1], xj = poly[j][0], yj = poly[j][1];
            if ((yi > y) != (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi)
            {
                inside = !inside;
            }
        }

        return inside;
    }
}
