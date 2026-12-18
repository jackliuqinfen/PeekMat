using System;
using System.Drawing;
using System.IO;

namespace PeekMat
{
    internal static class Tests
    {
        private static int assertions;
        private static long compared;

        private static void Require(bool success, string message)
        {
            assertions++;
            if (!success) throw new InvalidOperationException(message);
        }

        private static Backdrop Pattern(Rectangle bounds)
        {
            var data = new int[bounds.Width * bounds.Height];
            var random = new Random(1218);
            for (int i = 0; i < data.Length; i++) data[i] = random.Next(0x1000000);
            return new Backdrop(bounds, data);
        }

        private static void Exact(Glass glass, Backdrop source, Point origin, Size size)
        {
            int count = 0;
            for (int y = 0; y < size.Height; y++)
            for (int x = 0; x < size.Width; x++)
            {
                bool inside = glass.Contains(new Point(x, y));
                int expected = inside ? source.At(origin.X + x, origin.Y + y) | unchecked((int)0xff000000) : 0;
                if (expected != glass.Pixels[y * size.Width + x])
                    throw new InvalidOperationException("Pixel mismatch at " + new Point(x,y));
                if (inside) count++;
            }
            Require(count > ((long)size.Width * size.Height * 0.85), "Mat unexpectedly small.");
            compared += count;
        }

        private static long Difference(int[] a, int[] b)
        {
            long total = 0;
            for (int i = 0; i < a.Length; i++)
            {
                if ((a[i] >> 24) != (b[i] >> 24)) throw new Exception("Hover changed coverage.");
                for (int shift = 0; shift < 24; shift += 8)
                    total += Math.Abs(((a[i] >> shift) & 255) - ((b[i] >> shift) & 255));
            }
            return total;
        }

        private static void TestGlass()
        {
            var backdrop = Pattern(new Rectangle(-870, -120, 2048, 1152));
            foreach (Finish finish in Enum.GetValues(typeof(Finish)))
            foreach (float dpi in new float[] { 1, 1.25f, 1.5f, 2, 3 })
            foreach (Size size in new Size[] { new Size(126,96), new Size(307,185), new Size(700,444) })
            {
                var g = new Glass(size, finish, dpi);
                var a = new PointF(size.Width * 0.15f, size.Height * 0.24f);
                var b = new PointF(size.Width * 0.80f, size.Height * 0.72f);
                var p = new Point(-432, 47);
                Require(!g.Contains(new Point(-1,1)) && !g.Contains(new Point(0,0)) &&
                    g.Contains(new Point(size.Width/2,size.Height/2)), "Incorrect hit area.");
                g.Draw(backdrop, p, a, 0, 0);
                int[] initial = (int[])g.Pixels.Clone();
                Exact(g, backdrop, p, size);
                g.Draw(backdrop, p, a, 1, 72);
                int[] active = (int[])g.Pixels.Clone();
                long baseDelta = Difference(initial, active);
                Require(baseDelta > size.Width * size.Height * 4, "Missing reflection.");
                g.Draw(backdrop, p, b, 1, 72);
                Require(Difference(active, g.Pixels) > 5000, "Highlight did not follow the pointer.");
                g.Draw(backdrop, p, a, 1, 12);
                Require(Difference(initial, g.Pixels) > baseDelta, "Transparency slider is reversed.");
                g.Draw(backdrop, p, a, 1, 98);
                Require(Difference(initial, g.Pixels) < baseDelta, "High transparency is too bright.");
                g.Draw(backdrop, p, a, 1, 100);
                Exact(g, backdrop, p, size);
                g.Draw(backdrop, p, b, 0.65f, 34);
                g.Draw(backdrop, p, b, 0, 34);
                Exact(g, backdrop, p, size);
                foreach (Point moved in new[] { new Point(-870,-120), new Point(6,28),
                    new Point(backdrop.Bounds.Right - size.Width, backdrop.Bounds.Bottom - size.Height),
                    new Point(-881,-124) })
                {
                    g.Draw(backdrop, moved, a, 1, 60);
                    g.Draw(backdrop, moved, b, 0, 60);
                    Exact(g, backdrop, moved, size);
                }
            }
        }

        private static void TestPlacement()
        {
            var screen = new Rectangle(-1920, 0, 1920, 1080);
            var start = Placement.Center(new Size(700,444), screen);
            Require(start.X == -1310 && start.Y == 318, "Center on secondary screen.");
            var r = Placement.Drag(start, new Point(-2000, -500), Grip.Move, screen, 1);
            Require(r.Location == screen.Location, "Clamp movement.");
            r = Placement.Drag(start, new Point(50, 80), Grip.Left | Grip.Top, screen, 1);
            Require(r.Width == 650 && r.Height == 364 && r.Right == start.Right &&
                r.Bottom == start.Bottom, "Keep opposite corner fixed.");
            r = Placement.Drag(start, new Point(-4000, -4000), Grip.Right | Grip.Bottom, screen, 1.5f);
            Require(r.Width == 189 && r.Height == 144, "Minimum dimensions at 150% DPI.");
            Require(Placement.Hit(new Point(14,14), start.Size, 1) == (Grip.Left | Grip.Top), "Corner grip.");
            Require(Placement.Hit(new Point(300,125), start.Size, 1) == Grip.Move, "Body grip.");
            var small = new Rectangle(0,0,110,90);
            Require(Placement.Fit(start, small, 2) == small, "Tiny work area.");
        }

        private static void TestSoftBody()
        {
            var backdrop = Pattern(new Rectangle(-300, -220, 1300, 920));
            var size = new Size(720,430);
            var sheet = new Glass(size, Finish.Soft, 1);
            int pad=sheet.Sheet.Margin, stride=size.Width+pad*2;
            int[] map=new int[stride*(size.Height+2*pad)];
            var origin=new Point(-100,40);
            foreach (var grip in new [] { new Point(12,12), new Point(708,12),
                       new Point(12,418), new Point(708,418), new Point(360,10), new Point(10,215) })
            {
                var body=new SoftBody(size,1,grip);
                var target=new Point(size.Width/2-grip.X,size.Height/2-grip.Y);
                for(int i=0;i<50;i++)
                {
                    int k=Math.Min(30,i);
                    var d=new Point(k*target.X/30,k*target.Y/30);
                    var shift=body.Translation(d);
                    Require(shift==Point.Empty,"Peeking should leave the rug in place.");
                    body.Advance(1f/60,shift,PointF.Empty);
                }
                sheet.Sheet.Draw(backdrop,origin,body.Tip,1,72,map,pad,body);
                Require((uint)map[(pad+grip.Y)*stride+pad+grip.X]>>24<128,"No exposed corner.");
                int opposite=(pad+size.Height-grip.Y)*stride+pad+size.Width-grip.X;
                Require((uint)map[opposite]>>24==255,"The far side lifted unexpectedly.");
                Require(Array.Exists(body.Nodes,delegate(SoftBody.Particle p){return p.Z>48;}),"No depth.");
                int litShadow=0;
                foreach(int color in map)
                {
                    int a=(int)((uint)color>>24);
                    if(a>0 && a<255) litShadow++;
                    if(a<(color&255)||a<((color>>8)&255)||a<((color>>16)&255))
                        throw new Exception("Shadow alpha is not premultiplied.");
                }
                Require(litShadow>0,"Missing soft shadow.");
                body.Release();
                for(int j=0;j<48 && !body.Done;j++)body.Advance(1f/60,Point.Empty,PointF.Empty);
                Require(body.Done,"Rug failed to settle.");
                float maxHeight=0;
                foreach(var p in body.Nodes)maxHeight=Math.Max(maxHeight,p.Z);
                Require(maxHeight<1,"Residual buckle.");
                sheet.Draw(backdrop,origin,grip,0,72);
                Exact(sheet,backdrop,origin,size);
            }
            var mid=new SoftBody(size,1,new Point(360,215));
            var pull=new Point(280,75);
            Require(mid.Translation(pull)==pull,"Center drag must translate.");
            mid.Advance(1f/60,pull,pull);
            Require(mid.Nodes[0].X<-10,"Missing inertia.");
            var rng=new Random(42);
            for(int i=0;i<90;i++)
            {
                var move=new Point(rng.Next(-1600,1601),rng.Next(-900,901));
                mid.Advance(i%3==0?.125f:1f/120,mid.Translation(move),move);
                foreach(var p in mid.Nodes)
                    if (float.IsNaN(p.X+p.Y+p.Z)||p.Z<0||Math.Abs(p.X)>2500||Math.Abs(p.Y)>2000)
                        throw new Exception("Unstable high-speed drag.");
            }
            foreach(float scale in new[]{1f,1.5f,2f})
            {
                var small=new SoftBody(new Size(180,135),scale,new Point(12,11));
                for(int i=0;i<24;i++)
                {
                    var delta=new Point(5*i,3*i);
                    small.Advance(1f/30,small.Translation(delta),new PointF(5,3));
                }
                small.Release();
                for(int i=0;i<22;i++)small.Advance(1f/30,Point.Empty,PointF.Empty);
                Require(small.Done,"Small mat did not settle.");
            }
        }

        private static void TestPreferences()
        {
            string p = Path.Combine(Path.GetTempPath(), "PeekMat-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                var r = new Preferences(p) {
                    Bounds = new Rectangle(-100,22,751,469), Finish = Finish.Film, Transparency = 81
                };
                Require(r.Save(), "Settings not written.");
                r.Transparency = 38;
                Require(r.Save(), "Could not update settings.");
                var copy = new Preferences(p);
                copy.Load();
                Require(copy.Bounds == r.Bounds && copy.Finish == r.Finish && copy.Transparency == 38,
                    "Settings did not survive restart.");
                File.WriteAllText(p, "1,2,2147483647,-200,Film,50");
                var corrupt = new Preferences(p);
                corrupt.Load();
                Require(corrupt.Bounds.IsEmpty && corrupt.Finish == Finish.Soft, "Unsafe geometry accepted.");
            }
            finally
            {
                if (File.Exists(p)) File.Delete(p);
                if (File.Exists(p + ".tmp")) File.Delete(p + ".tmp");
            }
        }

        [STAThread]
        private static int Main()
        {
            try
            {
                TestGlass();
                TestPlacement();
                TestSoftBody();
                TestPreferences();
                Console.WriteLine("PASS: {0} checks, {1:N0} covered pixels verified.", assertions, compared);
                return 0;
            }
            catch (Exception error) { Console.Error.WriteLine(error); return 1; }
        }
    }
}
