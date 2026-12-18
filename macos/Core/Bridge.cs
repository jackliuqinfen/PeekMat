using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace PeekMat
{
    // Single instance. Nothing in the renderer keeps a pointer to AppKit memory.
    internal static unsafe class Bridge
    {
        private static Backdrop wall;
        private static Rectangle area, box, start;
        private static Point down, previous;
        private static float scale;
        private static Finish material;
        private static Glass glass;
        private static SoftBody cloth;
        private static Grip grip;
        private static int[] motion;
        private static bool held;
        private static int Pad => cloth == null ? 0 : glass.Sheet.Margin;
        private static Point Local(Point p) => new Point(p.X - box.X, p.Y - box.Y);

        [UnmanagedCallersOnly(EntryPoint = "pm_background")]
        internal static int Background(IntPtr pixels, int w, int h, float dpi,
                                       int left, int top, int width, int height)
        {
            try
            {
                if (pixels == IntPtr.Zero || w < 1 || h < 1 || (long)w * h > 64000000 ||
                    !float.IsFinite(dpi) || dpi < .75f || dpi > 4f) return 0;
                Rectangle screen = new Rectangle(0, 0, w, h);
                Rectangle visible = Rectangle.Intersect(screen, new Rectangle(left, top, width, height));
                if (visible.Width < 126 * dpi || visible.Height < 96 * dpi) return 0;
                var colors = new int[w * h];
                Marshal.Copy(pixels, colors, 0, colors.Length);
                wall = new Backdrop(screen, colors);
                area = visible;
                scale = dpi;
                Reset();
                glass = null;
                return 1;
            }
            catch (Exception) { return 0; }
        }

        private static void Reset()
        {
            held = false;
            cloth = null;
            motion = null;
        }

        [UnmanagedCallersOnly(EntryPoint = "pm_place")]
        internal static int Place(int x, int y, int w, int h, int finish)
        {
            if (wall == null || finish < 0 || finish > 3) return 0;
            try
            {
                Reset();
                material = (Finish)finish;
                box = Placement.Fit(new Rectangle(x, y, w, h), area, scale);
                glass = new Glass(box.Size, material, scale);
                return 1;
            }
            catch (Exception) { glass = null; return 0; }
        }

        [UnmanagedCallersOnly(EntryPoint = "pm_box")]
        internal static int Bounds(int* output)
        {
            if (output == null || glass == null) return 0;
            output[0] = box.X;
            output[1] = box.Y;
            output[2] = box.Width;
            output[3] = box.Height;
            output[4] = Pad;
            return 1;
        }

        [UnmanagedCallersOnly(EntryPoint = "pm_hit")]
        internal static int Hit(int x, int y)
        {
            return glass != null && glass.Contains(Local(new Point(x, y))) ? 1 : 0;
        }

        [UnmanagedCallersOnly(EntryPoint = "pm_begin")]
        internal static int Begin(int x, int y, int shift)
        {
            try
            {
                Point p = Local(new Point(x, y));
                if (glass == null || !glass.Contains(p)) return 0;
                Reset();
                start = box;
                down = previous = new Point(x, y);
                grip = material == Finish.Soft && shift == 0 ? Grip.Move : Placement.Hit(p, box.Size, scale);
                if (material == Finish.Soft && grip == Grip.Move)
                    cloth = new SoftBody(box.Size, scale, p);
                held = true;
                return 1;
            }
            catch (Exception) { Reset(); return 0; }
        }

        // 1 = in motion, 0 = settled, -1 = invalid step.
        [UnmanagedCallersOnly(EntryPoint = "pm_step")]
        internal static int Step(int x, int y, float seconds)
        {
            try
            {
                if (glass == null || !float.IsFinite(seconds)) return -1;
                if (held)
                {
                    Point delta = new Point(x - down.X, y - down.Y);
                    Point move = cloth != null ? cloth.Translation(delta) : delta;
                    Rectangle next = Placement.Drag(start, move, grip, area, scale);
                    if (next.Size != box.Size)
                        glass = new Glass(next.Size, material, scale);
                    box = next;
                }
                if (cloth != null)
                {
                    cloth.Advance(seconds, new Point(box.X - start.X, box.Y - start.Y),
                        held ? new PointF(x - previous.X, y - previous.Y) : PointF.Empty);
                    if (cloth.Done) Reset();
                }
                previous = new Point(x, y);
                return held || cloth != null ? 1 : 0;
            }
            catch (Exception) { Reset(); return -1; }
        }

        [UnmanagedCallersOnly(EntryPoint = "pm_release")]
        internal static void Release()
        {
            held = false;
            if (cloth != null) cloth.Release();
        }

        [UnmanagedCallersOnly(EntryPoint = "pm_flatten")]
        internal static void Flatten() { Reset(); }

        [UnmanagedCallersOnly(EntryPoint = "pm_render")]
        internal static int Render(IntPtr destination, int count, float x, float y, float glow, int transparency)
        {
            try
            {
                if (glass == null || destination == IntPtr.Zero || !float.IsFinite(x + y + glow)) return 0;
                int pad = Pad;
                if (count != (box.Width + 2 * pad) * (box.Height + 2 * pad)) return 0;
                if (cloth != null)
                {
                    if (motion == null || motion.Length != count) motion = new int[count];
                    glass.Sheet.Draw(wall, box.Location, cloth.Tip, 1, transparency, motion, pad, cloth);
                    Marshal.Copy(motion, 0, destination, count);
                }
                else
                {
                    glass.Draw(wall, box.Location, new PointF(x - box.X, y - box.Y), glow, transparency);
                    Marshal.Copy(glass.Pixels, 0, destination, count);
                }
                return 1;
            }
            catch (Exception) { return 0; }
        }
    }
}
