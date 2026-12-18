// Deterministic example desktop. No file, icon or wallpaper is read from the user's machine.
// Build with .\build.ps1 -Demo. With no path argument this writes 1600x900 BGRA frames to stdout.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;

namespace PeekMat
{
    internal static class Demo
    {
        private const int W = 1600, H = 900, Fps = 30;
        private const double Duration = 14.0;
        private const int MatW = 648, MatH = 516, MatY = 169;
        private const int FirstX = 113, LastX = 821;
        private static readonly Size MatSize = new Size(MatW, MatH);
        private static readonly Glass Pane = new Glass(MatSize, Finish.Soft, 1.44f);
        private static readonly int[] Wall = new int[W*H], Desktop = new int[W*H];
        private static readonly Backdrop Source = new Backdrop(new Rectangle(0,0,W,H), Wall);
        private static readonly string[] Labels = { "Projects", "Photos", "Archive", "Design",
                                                      "Invoices", "Drafts", "Notes", "Screenshots", "2026" };
        private static bool zh, clean;
        private static Bitmap logo;
        private static double Sat(double x) { return Math.Max(0, Math.Min(1, x)); }
        private static double Ease(double t)
        {
            t = Sat(t);
            return t*t*t*(10+t*(6*t-15));
        }
        private static double Range(double t, double begin, double end)
        {
            return Ease((t - begin) / (end - begin));
        }
        private static int Byte(double x) { return (int)Math.Max(0, Math.Min(255, x + .5)); }

        private struct Rgb
        {
            public double R,G,B;
            public Rgb(double r, double g, double b) { R=r;G=g;B=b; }
            public Rgb(int color) { R=(color>>16)&255;G=(color>>8)&255;B=color&255; }
            public Rgb To(int b,double a)
            {
                a=Sat(a);
                return new Rgb(R+(((b>>16)&255)-R)*a,G+(((b>>8)&255)-G)*a,B+((b&255)-B)*a);
            }
            public int Pack(double noise)
            {
                return unchecked((int)0xff000000) | Byte(R+noise)<<16 | Byte(G+noise)<<8 | Byte(B+noise);
            }
        }

        // A stack of curved, finely ridged sheets. Thin lines make misalignment easy to spot.
        private static void Wallpaper()
        {
            var random = new Random(139);
            for (int x=0;x<W;x++)
            {
                double u=(double)x/W;
                double a=.405+.145*Math.Sin((u-.06)*5.65)-.145*u+.052*Math.Cos(u*8.8);
                double b=.59+.13*Math.Sin((u-.20)*5.4)-.22*u-.048*Math.Cos(u*8.1);
                double c=.75-.22*u+.085*Math.Sin((u-.35)*5.25)-.095*Math.Cos(u*7.7);
                double d=.94-.27*u+.10*Math.Sin((u-.57)*5.2)-.09*Math.Cos(u*5.2);
                double hot= Math.Exp(-Math.Pow((u-.72)/.165,2));
                double cool=Math.Exp(-Math.Pow((u-.50)/.36,2));
                for (int y=0;y<H;y++)
                {
                    double v=(double)y/H;
                    Rgb color=new Rgb(0x10162d).To(0x274d86,.74*cool+.24*u);
                    color=color.To(0x0a1328,.67*(1-Sat(v*2.1)));
                    color=color.To(0x6fcddd,.35*Math.Exp(-Math.Pow((v-a)/.15,2))*cool);
                    for(int j=0;j<4;j++)
                    {
                        double h=j==0?a:j==1?b:j==2?c:d;
                        double q=v-h;
                        if(q<-.002)continue;
                        double f=Math.Max(0,q);
                        double wave=.5+.5*Math.Cos(410*f/(1+1.3*f)+3.6*u+j);
                        double edge=Math.Exp(-f*(j==3?16:9));
                        double rib=Math.Pow(wave,3.2)*(.09+.19*edge)*Math.Exp(-f*6);
                        int dark=j==0?0x244c9b:j==1?0x12386d:j==2?0x132b57:0x081a34;
                        int tint=j==0?0x92eeff:j==1?0x418eeb:j==2?0x6fc6db:0x386fa0;
                        Rgb layer=new Rgb(dark).To(tint,edge*.94);
                        layer=layer.To(0x766cd0,(1-hot)*(.42+.23*cool)*Math.Exp(-f*6)*((j%2==0)?1:.48));
                        layer=layer.To(j==1?0xffac83:0xffdfb4,(j==1?.97:.64)*hot*edge);
                        layer=layer.To(0xeaffff,rib+.38*Math.Exp(-f*405));
                        layer=layer.To(0x031023, .58*Ease(f/.31)+.22*(1-cool));
                        double m=Ease((q+.00125)/.0025);
                        color=new Rgb(color.R+(layer.R-color.R)*m,color.G+(layer.G-color.G)*m,color.B+(layer.B-color.B)*m);
                    }
                    color=color.To(0x050e1e, .73*Ease((v-.67)/.31));
                    Wall[y*W+x]=color.Pack((random.NextDouble()-.5)*2.2);
                }
            }
        }

        private static GraphicsPath Round(float x,float y,float w,float h,float r)
        {
            var p = new GraphicsPath();
            p.AddArc(x,y,2*r,2*r,180,90);p.AddArc(x+w-2*r,y,2*r,2*r,270,90);
            p.AddArc(x+w-2*r,y+h-2*r,2*r,2*r,0,90);p.AddArc(x,y+h-2*r,2*r,2*r,90,90);
            p.CloseFigure();return p;
        }

        private static void Fill(Graphics g, GraphicsPath path, int top, int bottom)
        {
            using(var brush=new LinearGradientBrush(path.GetBounds(),
                         Color.FromArgb(top|unchecked((int)0xff000000)),Color.FromArgb(bottom|unchecked((int)0xff000000)),90f))
                g.FillPath(brush,path);
        }

        private static void Label(Graphics g,string text,float x,float y,float pixels,bool bold,bool centered,int alpha)
        {
            string font = zh && text.Length>0 && text[0]>127 ? "Microsoft YaHei UI" : "Segoe UI";
            using(var f=new Font(font,pixels,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
            using(var format=new StringFormat { Alignment=centered?StringAlignment.Center:StringAlignment.Near,
                                                LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap })
            using(var ink=new SolidBrush(Color.FromArgb(alpha,250,253,255)))
            using(var shadow=new SolidBrush(Color.FromArgb((int)(alpha*.53),1,9,29)))
            {
                g.DrawString(text,f,shadow,x,y+2,format);
                g.DrawString(text,f,ink,x,y,format);
            }
        }

        private static void Folder(Graphics g, float x, float y, string title)
        {
            var state=g.Save();
            g.TranslateTransform(x,y);
            for(int j=6;j>0;j--)
            using(var r=Round(-39-j*.75f,-18-j*.25f,78+j*1.5f,51+j,7+j))
            using(var shadow=new SolidBrush(Color.FromArgb(12,9,16,32)))g.FillPath(shadow,r);
            using(var back=new GraphicsPath())
            {
                back.AddArc(-39,-31,11,11,180,90);
                back.AddLine(-33,-31,-12,-31);
                back.AddBezier(-12,-31,-8,-31,-7,-24,-2,-24);
                back.AddLine(-2,-24,33,-24);
                back.AddArc(28,-24,11,11,270,90);
                back.AddArc(28,19,11,11,0,90);back.AddArc(-39,19,11,11,90,90);
                back.CloseFigure();Fill(g,back,0xffbc28,0xe89005);
            }
            using(var paper=Round(-33,-18,66,40,3))Fill(g,paper,0xfff9ee,0xf5c362);
            using(var front=new GraphicsPath())
            {
                front.AddArc(-40,-11,10,10,180,90);
                front.AddLine(-35,-11,-9,-11);
                front.AddBezier(-9,-11,-4,-11,-4,-16,1,-16);
                front.AddLine(1,-16,35,-16);
                front.AddArc(30,-16,10,10,270,90);
                front.AddArc(30,21,10,10,0,90);front.AddArc(-40,21,10,10,90,90);
                front.CloseFigure();Fill(g,front,0xffea98,0xffbd31);
                using(var pen=new Pen(Color.FromArgb(175,255,233,153),1.35f))g.DrawPath(pen,front);
            }
            Label(g,title,0,55,21,false,true,255);
            g.Restore(state);
        }

        private static void Pointer(Graphics g, float x,float y,float press)
        {
            var state=g.Save();g.TranslateTransform(x,y);
            float z=1-.12f*press;g.ScaleTransform(z,z);
            using(var pointer=new GraphicsPath())
            {
                pointer.AddPolygon(new PointF[]{new PointF(0,0),new PointF(1,34),new PointF(10,26),
                    new PointF(17,41),new PointF(23,38),new PointF(16,24),new PointF(29,24)});
                using(var edge=new Pen(Color.FromArgb(216,9,20,36),4){LineJoin=LineJoin.Round})g.DrawPath(edge,pointer);
                g.FillPath(Brushes.White,pointer);
            }
            g.Restore(state);
        }

        private static void Setup(Graphics g)
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        }

        private static void Prepare()
        {
            Wallpaper();
            Array.Copy(Wall,Desktop,Wall.Length);
            GCHandle handle=GCHandle.Alloc(Desktop,GCHandleType.Pinned);
            using (var b=new Bitmap(W,H,4*W,PixelFormat.Format32bppRgb,handle.AddrOfPinnedObject()))
            using (var g=Graphics.FromImage(b))
            {
                Setup(g);
                for(int i=0;i<9;i++)Folder(g,962+183*(i%3),262+145*(i/3),Labels[i]);
            }
            handle.Free();
            using(var ico=new Icon(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,@"..\assets\PeekMat.ico"),64,64))
                logo=ico.ToBitmap();
        }

        private static void Caption(Graphics g,double t,int transparency)
        {
            g.DrawImage(logo,54,43,53,53);
            Label(g,"PeekMat",119,68,32,true,false,255);
            Label(g,zh?"示例桌面":"Demo desktop",1405,68,20,false,false,176);
            if(clean)return;
            string label;
            double start,end;
            if(t<3.38) { start=0;end=3.38;label=zh?"把桌面图标藏进壁纸里":"Slide the mat over the icons"; }
            else if(t<5.23) { start=3.38;end=5.23;label=zh?"鼠标移开，桌垫隐形":"Move away and the mat disappears"; }
            else if(t<6.61) { start=5.23;end=6.61;label=zh?"悬停，光就出现了":"Hover to catch the light"; }
            else if(t<9.05) { start=6.61;end=9.05;label=zh?"拉开一角，松手自动铺平":"Pull a corner to peek, then let go"; }
            else if(t<11.52) { start=9.05;end=11.52;label=(zh?"悬停透明度    ":"Hover transparency    ")+transparency+"%"; }
            else { start=11.52;end=Duration+1;label=zh?"文件都在原处":"Everything is still in place"; }
            double alpha=(start==0?1:Range(t,start,start+.2))*(1-Range(t,end-.16,end));
            Label(g,label,W/2,779,40,true,true,Byte(255*alpha));
            string key=t<9.05?"":t<11.52?(zh?"Ctrl  +  滚轮":"Ctrl  +  Scroll"):
                (zh?"Windows  Ctrl + Alt + M      /      Mac  Control + Option + M":"Windows  Ctrl + Alt + M      /      Mac  Control + Option + M");
            if(key.Length>0)
                Label(g,key,W/2,835,25,false,true,Byte(217*alpha));
        }

        private static readonly int Pad=Pane.Sheet.Margin;
        private static readonly int[] Moving=new int[(MatW+2*Pad)*(MatH+2*Pad)];
        private static SoftBody body;
        private static int step=-1, phase;

        private static int BoxX(double t)
        {
            return (int)Math.Round(FirstX+(LastX-FirstX)*Range(t,.48,2.44));
        }

        private static Point Fingertip(double t)
        {
            double away=Range(t,2.88,3.75), enter=Range(t,4.75,5.86), reach=Range(t,5.8,6.54);
            double pull=Range(t,6.66,7.79), turn=Range(t,8.36,9.24);
            double leave=Range(t,11,11.91), back=Range(t,12.78,13.86);
            double x=BoxX(t)+322-542*away+559*enter+277*reach-486*pull+192*turn-732*leave+24*back;
            double y=MatY+229+162*away-118*enter-241*reach+362*pull-154*turn+207*leave-192*back;
            y-=65*Math.Sin(enter*Math.PI)+30*Math.Sin(pull*Math.PI);
            return new Point((int)Math.Round(x),(int)Math.Round(y));
        }

        // Advance skipped frames too, so stills use the same cloth trajectory as the movie.
        private static void Simulate(double t)
        {
            int frame=(int)Math.Round(t*Fps);
            while(step<frame)
            {
                double now=(double)++step/Fps;
                int next=now<.33?0:now<3.22?1:now<6.6?0:now<9.03?2:0;
                if(phase!=next)
                {
                    phase=next;
                    body=phase==0?null:new SoftBody(MatSize,1.44f,
                        phase==1?new Point(322,229):new Point(MatW-32,32));
                }
                if(body==null)continue;
                if(now>=(phase==1?2.5:8.3))body.Release();
                Point p=Fingertip(now), last=Fingertip(now-1.0/Fps);
                if(!body.Dropping)
                    body.Translation(phase==1?new Point(BoxX(now)-FirstX,0):
                        new Point(p.X-LastX-MatW+32,p.Y-MatY-32));
                body.Advance(1f/Fps,phase==1?new Point(BoxX(now)-FirstX,0):Point.Empty,
                    body.Dropping?PointF.Empty:new PointF(p.X-last.X,p.Y-last.Y));
                if(body.Done)body=null;
            }
        }

        private static int Over(int src,int dest)
        {
            int a=(int)((uint)src>>24);
            if(a==255)return src;
            if(a==0)return dest;
            int d=255-a;
            int rb=(((dest&0xff00ff)*d)>>8)&0xff00ff;
            int g=(((dest&0xff00)*d)>>8)&0xff00;
            return src+rb+g;
        }

        private static void Compose(int[] canvas, Graphics g, double t)
        {
            Array.Copy(Desktop,canvas,Desktop.Length);
            Simulate(t);
            int x=BoxX(t);
            Point p=Fingertip(t);
            int transparency=72-5*(int)Math.Round(9*Range(t,9.35,9.96))+5*(int)Math.Round(9*Range(t,10.3,10.92));
            if(t<12.02)
            {
                int[] colors=Pane.Pixels;
                int margin=0;
                if(body!=null)
                {
                    margin=Pad;
                    colors=Moving;
                    Pane.Sheet.Draw(Source,new Point(x,MatY),body.Tip,1,transparency,Moving,Pad,body);
                }
                else
                {
                    Point local=new Point(p.X-x,p.Y-MatY);
                    float power=Pane.Contains(local)?(float)(t>4.7?Range(t,5.22,5.38):1):0;
                    Pane.Draw(Source,new Point(x,MatY),local,power,transparency);
                }
                int width=MatW+2*margin;
                for(int v=0;v<MatH+2*margin;v++)
                for(int u=0;u<width;u++)
                {
                    int dx=x+u-margin,dy=MatY+v-margin;
                    if(dx<0||dx>=W||dy<0||dy>=H)continue;
                    int index=dy*W+dx;
                    canvas[index]=Over(colors[v*width+u],canvas[index]);
                }
            }
            Caption(g,t,transparency);
            float pressed=(float)(Range(t,.25,.4)*(1-Range(t,2.5,2.63))+
                                   Range(t,6.49,6.61)*(1-Range(t,8.3,8.43)));
            Pointer(g,p.X,p.Y,pressed);
            g.Flush(FlushIntention.Sync);
        }

        private static void Main(string[] args)
        {
            zh=Array.IndexOf(args,"--zh")>=0;
            clean=Array.IndexOf(args,"--clean")>=0;
            int target=Array.IndexOf(args,"--stills");
            Prepare();
            var canvas=new int[W*H];
            var bytes=new byte[4*W*H];
            GCHandle handle=GCHandle.Alloc(canvas,GCHandleType.Pinned);
            using (var b=new Bitmap(W,H,4*W,PixelFormat.Format32bppRgb,handle.AddrOfPinnedObject()))
            using (var g=Graphics.FromImage(b))
            {
                Setup(g);
                if(target>=0)
                {
                    string folder=args[target+1];
                    Directory.CreateDirectory(folder);
                    foreach(double t in new double[]{0,1.52,2.52,4.10,5.88,7.24,7.96,8.6,9.96,11.90,13.80})
                    {
                        Compose(canvas,g,t);
                        b.Save(Path.Combine(folder,((int)Math.Round(t*100)).ToString("D4")+".png"),ImageFormat.Png);
                    }
                }
                else
                {
                    using (var output=Console.OpenStandardOutput())
                    for(int i=0;i<(int)(Fps*Duration);i++)
                    {
                        Compose(canvas,g,(double)i/Fps);
                        Buffer.BlockCopy(canvas,0,bytes,0,bytes.Length);
                        output.Write(bytes,0,bytes.Length);
                    }
                }
            }
            logo.Dispose();handle.Free();
        }
    }
}
