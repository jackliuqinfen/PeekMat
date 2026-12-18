using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;

namespace PeekMat
{
    // A top-down 32 bpp DIB. The DC never contains pixels copied from the screen.
    internal sealed class Surface : IDisposable
    {
        private IntPtr dc, bitmap, old, bits;
        internal readonly int Width, Height;

        internal Surface(int width, int height)
        {
            Width = width;
            Height = height;
            if (width < 1 || height < 1 || (long)width * height > 64000000)
                throw new ArgumentOutOfRangeException("width", "Unsupported desktop dimensions.");

            var info = new Native.BitmapInfo {
                Size = (uint)Marshal.SizeOf(typeof(Native.BitmapInfo)),
                Width = width, Height = -height, Planes = 1, Bits = 32
            };
            try
            {
                dc = Native.CreateCompatibleDC(IntPtr.Zero);
                if (dc == IntPtr.Zero) throw new Win32Exception();
                bitmap = Native.CreateDIBSection(dc, ref info, 0, out bits, IntPtr.Zero, 0);
                if (bitmap == IntPtr.Zero || bits == IntPtr.Zero) throw new Win32Exception();
                old = Native.SelectObject(dc, bitmap);
                if (old == IntPtr.Zero || old == new IntPtr(-1)) throw new Win32Exception();
            }
            catch { Dispose(); throw; }
        }

        internal int[] Wallpaper(Point origin)
        {
            if (!Native.SetViewportOrgEx(dc, -origin.X, -origin.Y, IntPtr.Zero) ||
                !Native.PaintDesktop(dc)) throw new Win32Exception();
            Native.GdiFlush();
            var data = new int[Width * Height];
            Marshal.Copy(bits, data, 0, data.Length);
            return data;
        }

        internal void Present(IntPtr target, Point position, int[] premultipliedPixels)
        {
            if (premultipliedPixels.Length != Width * Height) throw new ArgumentException("Invalid frame.");
            Marshal.Copy(premultipliedPixels, 0, bits, premultipliedPixels.Length);
            var dest = new Native.PointI(position.X, position.Y);
            var size = new Native.PointI(Width, Height);
            var src = new Native.PointI();
            var blend = new Native.Blend { Alpha = 255, Format = 1 };
            if (!Native.UpdateLayeredWindow(target, IntPtr.Zero, ref dest, ref size, dc,
                                              ref src, 0, ref blend, 2)) throw new Win32Exception();
        }

        public void Dispose()
        {
            if (dc != IntPtr.Zero && old != IntPtr.Zero && old != new IntPtr(-1)) Native.SelectObject(dc, old);
            if (bitmap != IntPtr.Zero) Native.DeleteObject(bitmap);
            if (dc != IntPtr.Zero) Native.DeleteDC(dc);
            old = bitmap = dc = bits = IntPtr.Zero;
        }
    }

    internal sealed class Backdrop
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

        internal static Backdrop Read(Rectangle virtualDesktop)
        {
            using (var surface = new Surface(virtualDesktop.Width, virtualDesktop.Height))
                return new Backdrop(virtualDesktop, surface.Wallpaper(virtualDesktop.Location));
        }

        internal int At(int x, int y)
        {
            int u = Math.Max(0, Math.Min(Bounds.Width - 1, x - Bounds.X));
            int v = Math.Max(0, Math.Min(Bounds.Height - 1, y - Bounds.Y));
            return Colors[v * Bounds.Width + u] & 0xffffff;
        }
    }
}
