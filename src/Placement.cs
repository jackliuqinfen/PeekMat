using System;
using System.Drawing;
using System.Globalization;
using System.IO;

namespace PeekMat
{
    [Flags] internal enum Grip { Move = 0, Left = 1, Right = 2, Top = 4, Bottom = 8 }

    internal static class Placement
    {
        private static int Clamp(int value, int min, int max)
        {
            return Math.Max(min, Math.Min(max, value));
        }

        internal static Rectangle Center(Size size, Rectangle area)
        {
            return Fit(new Rectangle(area.Left + (area.Width - size.Width) / 2,
                                     area.Top + (area.Height - size.Height) / 2,
                                     size.Width, size.Height), area, 1);
        }

        internal static Rectangle Fit(Rectangle box, Rectangle area, float scale)
        {
            int w = Math.Min(area.Width, Math.Max((int)(126 * scale), box.Width));
            int h = Math.Min(area.Height, Math.Max((int)(96 * scale), box.Height));
            return new Rectangle(Clamp(box.Left, area.Left, area.Right - w),
                                 Clamp(box.Top, area.Top, area.Bottom - h), w, h);
        }

        internal static Grip Hit(Point point, Size size, float scale)
        {
            int band = Math.Max(6, (int)Math.Round(8 * scale));
            int grab = Math.Min((int)(25 * scale), Math.Min(size.Width, size.Height) / 3);
            int x = point.X, y = point.Y;
            if (Math.Min(x, size.Width - 1 - x) < grab &&
                Math.Min(y, size.Height - 1 - y) < grab) band = grab;
            Grip g = Grip.Move;
            if (x < band) g |= Grip.Left;
            else if (x >= size.Width - band) g |= Grip.Right;
            if (y < band) g |= Grip.Top;
            else if (y >= size.Height - band) g |= Grip.Bottom;
            return g;
        }

        internal static Rectangle Drag(Rectangle start, Point delta, Grip grip, Rectangle area, float scale)
        {
            if (grip == Grip.Move)
            {
                var r = start;
                r.Offset(delta);
                return Fit(r, area, scale);
            }
            int w = Math.Min(area.Width, (int)(126 * scale));
            int h = Math.Min(area.Height, (int)(96 * scale));
            int l = start.Left, rgt = start.Right, t = start.Top, b = start.Bottom;
            if ((grip & Grip.Left) != 0) l = Clamp(l + delta.X, area.Left, rgt - w);
            if ((grip & Grip.Right) != 0) rgt = Clamp(rgt + delta.X, l + w, area.Right);
            if ((grip & Grip.Top) != 0) t = Clamp(t + delta.Y, area.Top, b - h);
            if ((grip & Grip.Bottom) != 0) b = Clamp(b + delta.Y, t + h, area.Bottom);
            return Fit(Rectangle.FromLTRB(l, t, rgt, b), area, scale);
        }
    }

    internal sealed class Preferences
    {
        private readonly string path;
        internal Rectangle Bounds;
        internal Finish Finish = Finish.Soft;
        internal int Transparency = 72;

        internal Preferences(string path) { this.path = path; }

        internal void Load()
        {
            try
            {
                if (!File.Exists(path)) return;
                string[] pieces = File.ReadAllText(path).Trim().Split(',');
                int x, y, w, h, transparency;
                if (pieces.Length != 6 || !Read(pieces[0], out x) || !Read(pieces[1], out y)
                    || !Read(pieces[5], out transparency)
                    || !Read(pieces[2], out w) || !Read(pieces[3], out h)) return;
                if (x < -100000 || x > 100000 || y < -100000 || y > 100000 ||
                    w < 64 || w > 32768 || h < 64 || h > 32768) return;
                Bounds = new Rectangle(x, y, w, h);
                Finish = pieces[4] == "Film" ? Finish.Film :
                    (pieces[4] == "Acrylic" ? Finish.Acrylic : pieces[4] == "Liquid" ? Finish.Liquid : Finish.Soft);
                Transparency = Math.Max(0, Math.Min(100, transparency));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static bool Read(string str, out int val)
        {
            return int.TryParse(str, NumberStyles.Integer, CultureInfo.InvariantCulture, out val);
        }

        internal bool Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string text = string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5}",
                    Bounds.X, Bounds.Y, Bounds.Width, Bounds.Height, Finish, Transparency);
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, text);
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
    }
}
