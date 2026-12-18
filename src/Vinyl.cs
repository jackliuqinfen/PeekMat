using System;
using System.Drawing;
using System.Runtime.CompilerServices;

namespace PeekMat
{
    // Software rasterizer shared by the flat hover and the moving, folded mesh.
    // Wallpaper is sampled in screen space. The weave travels with the material.
    internal sealed class Vinyl
    {
        private struct Vertex
        {
            internal float X,Y,Z,U,V,Light,DX,DY;
        }

        private readonly int width,height,corner;
        private readonly float scale;
        private readonly sbyte[] grain = new sbyte[128*128];
        private readonly short[] hem;
        private readonly SoftBody flat;
        private readonly Vertex[] vertices;
        private float[] depth;
        private byte[] shadow;
        private int shadowWidth,shadowHeight,screenWidth,screenHeight,pad;
        private int[] frame;
        private Backdrop bg;
        private int ox,oy,power;
        private float clear, dilution;
        private PointF pointer;
        private const int Opaque = unchecked((int)0xff000000);
        internal int Margin { get { return (int)Math.Ceiling(scale*94); } }

        internal Vinyl(Size size,float dpi)
        {
            scale=dpi;
            width=size.Width;height=size.Height;
            corner=CornerRadius(width,height,scale);
            flat=new SoftBody(size,scale,Point.Empty);
            vertices=new Vertex[flat.Nodes.Length];
            var rng = new Random(786);
            for(int y=0;y<128;y++)
            for(int x=0;x<128;x++)
            {
                // Transparent, crossed strands, with a slight variation in tension.
                double a=(x+y)*Math.PI*.5, b=(x-y)*Math.PI*.5;
                double thread = 3.2*Math.Sin(a)+2.4*Math.Cos(b)
                    + 1.5*Math.Cos((x+2*y)*Math.PI*.25) + rng.Next(-2,3);
                grain[(y<<7)|x]=(sbyte)Math.Round(thread);
            }
            hem=new short[(int)Math.Ceiling(scale*12*4)];
            for(int i=0;i<hem.Length;i++)
            {
                double d=i/(4.0*scale);
                hem[i]=(short)(132*Bell((d-.67)/.69)-77*Bell((d-2)/.81)
                    +32*Bell((d-4.1)/1.6)-36*Bell((d-7.7)/.63)
                    +49*Bell((d-8.9)/.7)-10*Bell((d-10.1)/.96));
            }
        }

        private static double Bell(double x) { return Math.Exp(-x*x); }
        private static float Sat(float x) { return x<0 ? 0 : x>1 ? 1 : x; }
        private static float Square(float x) { return x*x; }

        internal void Draw(Backdrop wallpaper,Point origin,PointF mouse,float level,int transparency,
                           int[] pixels,int margin,SoftBody body)
        {
            bool moving=body!=null;
            SoftBody sheet=body??flat;
            pad=margin;
            screenWidth=width+pad*2;
            screenHeight=height+pad*2;
            if (pixels.Length!=screenWidth*screenHeight) throw new ArgumentException("Invalid sheet surface.");
            frame=pixels;bg=wallpaper;pointer=mouse;
            ox=origin.X-pad-bg.Bounds.X;oy=origin.Y-pad-bg.Bounds.Y;
            float opacity=1-Sat(transparency*.01f);
            clear=Sat(level)*(1-(float)Math.Pow(1-opacity,5));
            dilution=Sat(level)*opacity*opacity*153;
            power=(int)(clear*256+.5f);
            Array.Clear(frame,0,frame.Length);
            if (moving)
            {
                if(depth==null || depth.Length!=pixels.Length)depth=new float[pixels.Length];
                Array.Clear(depth,0,depth.Length);
                if (power>0) PrepareShadow(sheet);
            }
            SetLights(sheet,moving);
            for(int j=1;j<sheet.Rows;j++)
            for(int i=1;i<sheet.Columns;i++)
            {
                int d=j*sheet.Columns+i,a=d-sheet.Columns-1,b=a+1,c=d-1;
                Triangle(vertices[a],vertices[b],vertices[c],moving);
                Triangle(vertices[b],vertices[c],vertices[d],moving);
            }
            if (moving && power>0) FinishShadow();
            frame=null;
            bg=null;
        }

        private void SetLights(SoftBody body,bool moving)
        {
            int columns=body.Columns;
            var nodes=body.Nodes;
            float reach=Math.Min(240*scale,Math.Min(width,height)*.50f);
            for (int i=0;i<nodes.Length;i++)
            {
                var p=nodes[i];
                float nx=0,ny=0,nz=1;
                if(moving)
                {
                    var a=nodes[i%columns==0?i:i-1];
                    var b=nodes[i%columns==columns-1?i:i+1];
                    var c=nodes[i<columns?i:i-columns];
                    var d=nodes[i>=nodes.Length-columns?i:i+columns];
                    float ax=b.X-a.X,ay=b.Y-a.Y,az=b.Z-a.Z;
                    float bx=d.X-c.X,by=d.Y-c.Y,bz=d.Z-c.Z;
                    nx=ay*bz-az*by;ny=az*bx-ax*bz;nz=ax*by-ay*bx;
                    float inv=(float)(1/Math.Sqrt(Math.Max(.0001f,nx*nx+ny*ny+nz*nz)));
                    nx*=inv;ny*=inv;nz*=inv;
                }

                float vx=p.X-pointer.X,vy=p.Y-pointer.Y;
                float along=(vx+.43f*vy)/reach;
                float dist=(vx*vx+vy*vy)/(reach*reach);
                float near=1/(1+dist*1.9f);
                float crease=1-Math.Abs(nz);
                float t=p.U/scale,q=p.V/scale;
                float ripples=(float)(Math.Sin(t*.058+q*.024)*.5 + Math.Sin(q*.076-t*.017)*.5);
                float band=1/(1+Square((along+.35f)*3.8f));
                float glint=1/(1+Square((along+.66f)*18));
                float sheen=7+30*near+26*band+12*glint+ripples*(1.3f+near*2.9f);
                if (moving)
                {
                    float tilt=nx*.68f+ny*.73f;
                    // A broad sky reflection and a narrow grazing highlight on the roll.
                    float spec=1/(1+Square((tilt+.37f+along*.065f)*8));
                    float ridge=1/(1+Square((Math.Abs(nz)-.27f)*6));
                    float back=Sat(-nz*3.4f);
                    float high=Sat(p.Z/(85*scale));
                    sheen+=(-64*tilt+spec*107+ridge*124-crease*30)*Sat((1-nz)*8);
                    // The turned-back rim catches light on the reverse side.
                    // Gently frost the double thickness of a folded flap.
                    sheen+=back*(72+high*18+ripples*10)+high*16;
                    float lip=Sat(1-EdgeDistance(p.U,p.V)/(32*scale));
                    sheen+=back*lip*51;
                }
                float edge=EdgeDistance(p.U,p.V);
                float lifted=near*Sat(1-edge/(60*scale));
                sheen+=lifted*(27+15*ripples);
                float refraction=clear*scale*(2+4*crease+Math.Min(6,p.Z/(18*scale)));
                vertices[i]=new Vertex {
                    X=p.X+pad,Y=p.Y+pad,Z=p.Z,U=p.U,V=p.V,
                    Light=dilution+clear*sheen,DX=nx*refraction,DY=ny*refraction
                };
            }
        }

        // A coarser shadow field underneath exposed folds. Only unoccupied
        // pixels receive alpha, leaving the rest of the desktop click-through.
        private void PrepareShadow(SoftBody sheet)
        {
            shadowWidth=(screenWidth+3)/4+1;shadowHeight=(screenHeight+3)/4+1;
            int cells=shadowWidth*shadowHeight;
            if (shadow==null || shadow.Length!=cells)shadow=new byte[cells];
            Array.Clear(shadow,0,cells);
            float spacing=Math.Max(width/(float)(sheet.Columns-1),height/(float)(sheet.Rows-1));
            foreach(var p in sheet.Nodes)
            {
                if (p.Z<1 || EdgeDistance(p.U,p.V)<0) continue;
                float x=(p.X+pad+p.Z*.22f)/4, y=(p.Y+pad+p.Z*.31f)/4;
                float r=(spacing*1.23f+p.Z*.30f)/4;
                int bottom=Math.Min(shadowHeight-1,(int)(y+r)),right=Math.Min(shadowWidth-1,(int)(x+r));
                float strength=Sat(p.Z/(14*scale))*power*.61f/(1+p.Z/(208*scale));
                for(int j=Math.Max(0,(int)(y-r));j<=bottom;j++)
                {
                    for(int i=Math.Max(0,(int)(x-r));i<=right;i++)
                    {
                        float z=1-((j-y)*(j-y)+(i-x)*(i-x))/(r*r);
                        int slot=j*shadowWidth+i;
                        if(z>0 && strength*z*z>shadow[slot])shadow[slot]=(byte)(strength*z*z);
                    }
                }
            }
        }

        private void FinishShadow()
        {
            for(int y=0;y<screenHeight;y++)
            {
                int a=(y>>2)*shadowWidth,b=a+shadowWidth,fy=y&3;
                for(int x=0,k=y*screenWidth;x<screenWidth;x++,k++)
                {
                    if(depth[k]>scale*7)continue;
                    int s=x>>2,fx=x&3;
                    if(shadow[a+s]==0 && shadow[b+s]==0 && shadow[a+s+1]==0 && shadow[b+s+1]==0)continue;
                    int top=shadow[a+s]*(4-fx)+shadow[a+s+1]*fx;
                    int bottom=shadow[b+s]*(4-fx)+shadow[b+s+1]*fx;
                    int alpha=(top*(4-fy)+bottom*fy)>>4;
                    if(frame[k]!=0)
                        frame[k]=Shade(frame[k],-(int)(alpha*Sat(1-depth[k]/(scale*7)))) | Opaque;
                    else
                        frame[k]=(alpha<<24) | ((alpha>>5)<<16) | ((alpha>>4)<<8) | (alpha>>3);
                }
            }
        }

        private static void Swap(ref Vertex a,ref Vertex b) { Vertex tmp=a;a=b;b=tmp; }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int CeilPixel(float t) { return (int)Math.Ceiling(t-.5f); }

        private void Triangle(Vertex a,Vertex b,Vertex c,bool moving)
        {
            if(a.Y>b.Y)Swap(ref a,ref b);
            if(a.Y>c.Y)Swap(ref a,ref c);
            if(b.Y>c.Y)Swap(ref b,ref c);
            float ax=b.X-a.X, ay=b.Y-a.Y, bx=c.X-a.X, by=c.Y-a.Y;
            float area=ax*by-bx*ay;
            if (Math.Abs(area)<.0001f || by<.0001f)return;
            float inv=1/area;
            float du=((b.U-a.U)*by-(c.U-a.U)*ay)*inv;
            float dv=((b.V-a.V)*by-(c.V-a.V)*ay)*inv;
            float dz=((b.Z-a.Z)*by-(c.Z-a.Z)*ay)*inv;
            float dl=((b.Light-a.Light)*by-(c.Light-a.Light)*ay)*inv;
            float dpx=((b.DX-a.DX)*by-(c.DX-a.DX)*ay)*inv;
            float dpy=((b.DY-a.DY)*by-(c.DY-a.DY)*ay)*inv;
            int bottom=Math.Min(screenHeight,CeilPixel(c.Y));
            int stride=bg.Bounds.Width, high=bg.Bounds.Height;
            float r=corner;
            int[] colors=bg.Colors;
            for (int y=Math.Max(0,CeilPixel(a.Y));y<bottom;y++)
            {
                float row=y+.5f-a.Y;
                float start=a.X+row*bx/by;
                float end=row<ay ? a.X+row*ax/ay : b.X+(row-ay)*(c.X-b.X)/(by-ay);
                if(start>end){float tmp=end;end=start;start=tmp;}
                int x0=Math.Max(0,CeilPixel(start)),x1=Math.Min(screenWidth,CeilPixel(end));
                if(x1<=x0)continue;
                float offset=x0+.5f-a.X;
                float u=a.U+offset*du+row*((c.U-a.U)*ax-(b.U-a.U)*bx)*inv;
                float v=a.V+offset*dv+row*((c.V-a.V)*ax-(b.V-a.V)*bx)*inv;
                float z=a.Z+offset*dz+row*((c.Z-a.Z)*ax-(b.Z-a.Z)*bx)*inv;
                float light=a.Light+offset*dl+row*((c.Light-a.Light)*ax-(b.Light-a.Light)*bx)*inv;
                float px=a.DX+offset*dpx+row*((c.DX-a.DX)*ax-(b.DX-a.DX)*bx)*inv;
                float py=a.DY+offset*dpy+row*((c.DY-a.DY)*ax-(b.DY-a.DY)*bx)*inv;
                for(int x=x0,k=y*screenWidth+x;x<x1;x++,k++,u+=du,v+=dv,z+=dz,light+=dl,px+=dpx,py+=dpy)
                {
                    if(moving && frame[k]!=0 && depth[k]>z)continue;
                    float edgeX=u<width-u?u:width-u;
                    float edgeY=v<height-v?v:height-v;
                    bool curved=edgeX<r && edgeY<r;
                    // The silhouette, welded trim and binding share a single
                    // distance in material space, including on the turned side.
                    float edge=curved ? r-SoftBody.Norm(r-edgeX,r-edgeY) : Math.Min(edgeX,edgeY);
                    if(edge<0)continue;
                    int tx=(int)(u/scale),ty=(int)(v/scale);
                    int relief=grain[((ty&127)<<7)|(tx&127)];
                    float samplePos=edge*4;
                    int s=(int)samplePos;
                    if((uint)s<(uint)hem.Length)
                    {
                        int binding=hem[s];
                        if(s+1<hem.Length)binding+=(int)((hem[s+1]-hem[s])*(samplePos-s));
                        relief=binding+relief*2;
                        if(edge>2*scale && edge<7*scale)
                        {
                            int thread=edgeX<edgeY?ty:tx;
                            if(curved)
                            {
                                double arc=Math.Atan2(r-edgeY,r-edgeX);
                                thread=(int)((r-arc*(r-4.5*scale))/scale);
                            }
                            relief+=((thread&3)<2?14:-9);
                        }
                    }
                    int shade=(int)light+((power*relief)>>8);
                    if(edge<.66f)shade=(int)(shade*(.26f+1.12f*edge));
                    int idx=(int)(px+16)-16,idy=(int)(py+16)-16;
                    int ix=ox+x+idx,iy=oy+y+idy;
                    if((uint)ix>=(uint)stride)ix=ix<0?0:stride-1;
                    if((uint)iy>=(uint)high)iy=iy<0?0:high-1;
                    int source=colors[iy*stride+ix];
                    if(moving && (px!=0 || py!=0) && ix<stride-1 && iy<high-1)
                    {
                        int fracX=(int)((px-idx)*256),fracY=(int)((py-idy)*256);
                        int sample=iy*stride+ix;
                        if(fracX>0)source=Blend(source,colors[sample+1],fracX);
                        if(fracY>0)
                        {
                            int rowBelow=colors[sample+stride];
                            if(fracX>0)rowBelow=Blend(rowBelow,colors[sample+stride+1],fracX);
                            source=Blend(source,rowBelow,fracY);
                        }
                    }
                    frame[k]=Shade(source,shade)|Opaque;
                    if(moving)depth[k]=z;
                }
            }
        }

        internal static int CornerRadius(int w,int h,float scale)
        {
            return Math.Min(Math.Min(w,h)/3,Math.Max(12,(int)(36*scale)));
        }

        private float EdgeDistance(float u,float v)
        {
            float x=Math.Min(u,width-u),y=Math.Min(v,height-v);
            return x<corner && y<corner
                ? corner-SoftBody.Norm(corner-x,corner-y) : Math.Min(x,y);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int Shade(int source,int shade)
        {
            int dest=shade<0?0x0a1d2b:0xf4faff;
            int t=shade<0?-shade:shade;
            if(t>242)t=242;
            return Blend(source,dest,t);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int Blend(int source,int dest,int t)
        {
            int other=256-t;
            int rb=((source&0xff00ff)*other+(dest&0xff00ff)*t)>>8;
            int g=((source&0xff00)*other+(dest&0xff00)*t)>>8;
            return (rb&0xff00ff)|(g&0xff00);
        }
    }
}
