using System;
using System.Drawing;

namespace PeekMat
{
    // BGRA pixels in desktop coordinates. Only acquisition is platform specific.
    internal sealed partial class Backdrop
    {
        internal readonly Rectangle Bounds;
        internal readonly int[] Colors;
        internal Backdrop(Rectangle bounds, int[] colors)
        {
            if (bounds.Width < 1 || bounds.Height < 1 ||
                (long)bounds.Width * bounds.Height != colors.Length) throw new ArgumentException("Invalid wallpaper.");
            Bounds = bounds;
            Colors = colors;
        }

        internal int At(int x, int y)
        {
            int u = Math.Max(0, Math.Min(Bounds.Width - 1, x - Bounds.X));
            int v = Math.Max(0, Math.Min(Bounds.Height - 1, y - Bounds.Y));
            return Colors[v * Bounds.Width + u] & 0xffffff;
        }
    }
}
