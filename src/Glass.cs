using System;
using System.Drawing;
using System.Runtime.CompilerServices;

namespace PeekMat
{
    internal enum Finish { Soft, Liquid, Acrylic, Film }

    // Everything is evaluated in screen pixels. The desktop layer is opaque even
    // when the highlight is completely gone, so icons cannot bleed through.
    internal sealed class Glass
    {
        private const int Opaque = unchecked((int)0xff000000);
        private readonly int width, height, radius, lip;
        private readonly float scale;
        private readonly bool acrylic, liquid;
        internal readonly Vinyl Sheet;
        private readonly EdgeProfile[] edgeTable;
        private readonly int mapSize;
        private struct EdgeProfile
        {
            internal int OffsetX, OffsetY, FractionX, FractionY, Coverage;
            internal float Side, Shade, Rim, Line, Caustic;
        }
        private readonly int[] reflection, halo, rowInset;
        internal readonly int[] Pixels;

        internal Glass(Size size, Finish finish, float dpiScale)
        {
            width = size.Width;
            height = size.Height;
            scale = Math.Max(0.75f, Math.Min(4f, dpiScale));
            liquid = finish == Finish.Liquid;
            acrylic = finish != Finish.Film;
            radius = Math.Min(Math.Min(width, height) / 3, (int)((liquid ? 36 : acrylic ? 22 : 13) * scale));
            if (finish == Finish.Soft)
            {
                radius = Vinyl.CornerRadius(width, height, scale);
                Sheet = new Vinyl(size, scale);
            }
            lip = Math.Min(radius, (int)Math.Ceiling((liquid ? 17 : acrylic ? 10 : 6) * scale));
            Pixels = new int[checked(width * height)];
            halo = new int[width];
            reflection = new int[width + (int)Math.Ceiling(height * 0.46) + 2];
            // Only two strips and four corners have distinct cross-sections.
            mapSize = 2 * (radius + 1);
            edgeTable = new EdgeProfile[mapSize * mapSize];
            for (int j = 0; j < mapSize; j++)
                for (int i = 0; i < mapSize; i++)
                    edgeTable[j * mapSize + i] = CrossSection(i, j);
            rowInset = new int[height];
            for (int y = 0; y < height; y++)
            {
                double t = Math.Max(0, radius - Math.Min(y, height - 1 - y) - 0.5);
                rowInset[y] = (int)Math.Round(radius - Math.Sqrt(radius * radius - t * t));
            }
        }

        internal bool Contains(Point p)
        {
            return p.Y >= 0 && p.Y < height && p.X >= rowInset[p.Y] && p.X < width - rowInset[p.Y];
        }

        private static double Bell(double t) { return Math.Exp(-t * t); }
        private static double Smooth(double t)
        {
            t = Math.Max(0.0, Math.Min(1.0, t));
            return t * t * (3.0 - 2.0 * t);
        }

        // Two reflected window panes with a narrow seam and a soft pool of light.
        // Evaluate the expensive functions on 1D strips, not on the entire image.
        private double PrepareLight(PointF mouse, int amount, int tint)
        {
            double spread = Math.Min(285 * scale, Math.Max(82 * scale, Math.Min(height, width) * 0.52));
            double aim = width * 0.16 + mouse.X * 0.68 + (height * 0.22 + mouse.Y * 0.56) * 0.46;
            for (int x = 0; x < reflection.Length; x++)
            {
                double u = (x - aim) / spread;
                double panel = Smooth((u + 0.52) * 10) * Bell((u + 0.46) * 1.28);
                double sliver = Smooth((u + 0.67) * 32) * Smooth((-0.59 - u) * 35);
                double back = Smooth((1.35 - u) * 19) * Bell((u - 1.32) * 2.05);
                double sheen = (acrylic ? 7 : 3) + (acrylic ? 34 : 18) * panel
                    + (acrylic ? 20 : 10) * sliver + (acrylic ? 14 : 7) * back;
                if (liquid) sheen = 5 + 23 * panel + 12 * sliver + 17 * back;
                reflection[x] = Math.Min(212, tint + (int)(sheen * amount / 256.0));
            }
            for (int x = 0; x < width; x++)
                halo[x] = (int)(256 * Bell((x - mouse.X) / (spread * 0.88)));
            return spread;
        }

        // Interpolate packed BGR channels. Amounts are in [0,256].
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int Mix(int a, int b, int amount)
        {
            unchecked
            {
                int inv = 256 - amount;
                int rb = ((a & 0xff00ff) * inv + (b & 0xff00ff) * amount) >> 8;
                int g = ((a & 0xff00) * inv + (b & 0xff00) * amount) >> 8;
                return (rb & 0xff00ff) | (g & 0xff00);
            }
        }

        internal void Draw(Backdrop wallpaper, Point origin, PointF mouse, float strength, int transparency = 72)
        {
            double opacity = 1.0 - Math.Min(100, Math.Max(0, transparency)) * 0.01;
            double fade = Math.Min(1, Math.Max(0, strength));
            // The face becomes clearer faster than its glint. A 100% setting
            // turns off even the glint without ever revealing a desktop icon.
            int amount = (int)Math.Round(fade * (1.0 - Math.Pow(1.0 - opacity, 6)) * 256);
            int tint = (int)Math.Round(fade * opacity * opacity * 171);
            bool lit = amount > 0;
            if (lit && Sheet != null)
            {
                Sheet.Draw(wallpaper, origin, mouse, strength, transparency, Pixels, 0, null);
                return;
            }
            double spread = lit ? PrepareLight(mouse, amount, tint) : 1.0;
            int stride = wallpaper.Bounds.Width;
            int dx = origin.X - wallpaper.Bounds.X;
            int dy = origin.Y - wallpaper.Bounds.Y;
            bool whole = dx >= 0 && dy >= 0 && dx + width <= stride && dy + height <= wallpaper.Bounds.Height;
            int[] colors = wallpaper.Colors;
            for (int y = 0; y < height; y++)
            {
                int dest = y * width, source = (dy + y) * stride + dx;
                int begin = rowInset[y], end = width - begin;
                if (begin != 0)
                {
                    Array.Clear(Pixels, dest, begin);
                    Array.Clear(Pixels, dest + end, begin);
                }
                if (!lit)
                {
                    if (whole)
                        for (int x = begin; x < end; x++) Pixels[dest + x] = colors[source + x] | Opaque;
                    else
                        for (int x = begin; x < end; x++) Pixels[dest + x] = wallpaper.At(origin.X + x, origin.Y + y) | Opaque;
                    continue;
                }

                int bias = (int)(0.46 * y);
                int beam = (int)((acrylic ? 39 : 28) * Bell((y - mouse.Y) / spread) * amount / 256.0);
                int toSide = Math.Min(y, height - 1 - y);
                int border = toSide < lip ? width : (toSide < radius ? radius : lip);
                int left = Math.Min(end, border);
                int right = Math.Max(left, width - border);

                for (int x = begin; x < left; x++)
                    Pixels[dest + x] = Edge(wallpaper, origin, x, y, mouse, spread, amount, reflection[bias+x] + (halo[x]*beam >> 8));
                for (int x = left; x < right; x++)
                {
                    int c = whole ? colors[source + x] : wallpaper.At(origin.X + x, origin.Y + y);
                    int gloss = reflection[bias+x] + (halo[x]*beam >> 8);
                    Pixels[dest+x] = Mix(c, 0xe5f6ff, gloss) | Opaque;
                }
                for (int x = right; x < end; x++)
                    Pixels[dest + x] = Edge(wallpaper, origin, x, y, mouse, spread, amount, reflection[bias+x] + (halo[x]*beam >> 8));
            }
        }

        private EdgeProfile CrossSection(int i, int j)
        {
            double u = Math.Min(i, mapSize - 1 - i) + 0.5;
            double v = Math.Min(j, mapSize - 1 - j) + 0.5;
            double nx = Math.Max(0, radius - u);
            double ny = Math.Max(0, radius - v);
            double len = Math.Sqrt(nx*nx + ny*ny);
            double distance = radius - len;
            if (distance >= lip || len < 0.01) return new EdgeProfile { Coverage = -1 };
            nx = nx / len * (i <= radius ? 1 : -1);
            ny = ny / len * (j <= radius ? 1 : -1);
            double d = distance / scale;
            double side = 0.48 + 0.22 * nx + 0.34 * ny;
            double thickness = liquid ? 7.6 : acrylic ? 4.0 : 2.1;
            double bend = liquid
                ? 11.0 * scale * Math.Pow(Math.Max(0, 1 - d / 16.0), 2.1)
                : thickness * scale * Smooth(1 - d / (thickness + 1.5));
            int offsetX = (int)Math.Round(nx * bend * 256);
            int offsetY = (int)Math.Round(ny * bend * 256);
            double shade = (acrylic ? 83 : 59) * Bell((d - thickness * 0.68) / (thickness * 0.51))
                + (acrylic ? 32 : 14) * Bell((d - thickness * 1.5) / thickness);
            shade *= Smooth((lip - distance) / (lip * 0.42));
            return new EdgeProfile {
                OffsetX = offsetX >> 8, OffsetY = offsetY >> 8,
                FractionX = offsetX & 255, FractionY = offsetY & 255,
                Side = (float)(0.19 + 0.48 * side),
                Shade = (float)(shade * (1.15 - side * 0.45)),
                Rim = (float)((liquid ? 250 : acrylic ? 218 : 166) * Bell((d - 0.7) / (liquid ? 1.5 : acrylic ? 1.0 : 0.86))),
                Line = (float)((liquid ? 71 : acrylic ? 93 : 50) * Bell((d - thickness) / (liquid ? 3.6 : acrylic ? 0.86 : 0.65))),
                Caustic = liquid ? (float)(95 * Bell((d - 3.0) / 1.2)) : 0,
                Coverage = (int)(Smooth(distance + 0.1) * 256)
            };
        }

        private int Edge(Backdrop bg, Point origin, int x, int y, PointF cursor,
                         double spread, int amount, int gloss)
        {
            int i = x < width / 2 ? Math.Min(x, radius) : mapSize - 1 - Math.Min(width - x - 1, radius);
            int j = y < height / 2 ? Math.Min(y, radius) : mapSize - 1 - Math.Min(height - y - 1, radius);
            EdgeProfile profile = edgeTable[j * mapSize + i];
            int sx = origin.X + x, sy = origin.Y + y;
            int background = bg.At(sx, sy);
            if (profile.Coverage < 0) return Mix(background, 0xe5f6ff, gloss) | Opaque;
            double rx = cursor.X - x, ry = cursor.Y - y;
            double near = 1 / (1 + (rx*rx + ry*ry) / (spread*spread));
            double hit = Math.Min(1, profile.Side + 0.8 * near);
            // Fractional coordinates keep curved lines smooth while dragging.
            int bx = sx + profile.OffsetX, by = sy + profile.OffsetY;
            int offset = bg.At(bx, by);
            if (profile.FractionX != 0)
                offset = Mix(offset, bg.At(bx + 1, by), profile.FractionX);
            if (profile.FractionY != 0)
            {
                int below = bg.At(bx, by + 1);
                if (profile.FractionX != 0)
                    below = Mix(below, bg.At(bx + 1, by + 1), profile.FractionX);
                offset = Mix(offset, below, profile.FractionY);
            }
            int c = Mix(Mix(background, offset, amount), 0xe5f6ff, gloss);
            // Dark contact band, bright bevel, thinner secondary caustic.
            c = Mix(c, 0x09182c, (int)(profile.Shade * amount / 256));
            int shine = (int)((profile.Rim * hit + profile.Line * (1.04 - hit * 0.45)) * amount / 256.0);
            if (liquid)
            {
                double along = Math.Abs(profile.OffsetY) >= Math.Abs(profile.OffsetX) ? rx : ry;
                double strip = 1.0 / (1.0 + (along * along) / (spread * spread * 0.18));
                shine += (int)(profile.Caustic * strip * amount / 256.0);
            }
            c = Mix(c, 0xf2fcff, Math.Min(250, shine));
            return Mix(background, c, profile.Coverage) | Opaque;
        }
    }
}
