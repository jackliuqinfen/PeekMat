using System;
using System.Drawing;

namespace PeekMat
{
    // Material coordinates stay attached to the polymer. Positions and heights
    // evolve separately, so a turned-over corner really exposes the desktop.
    internal sealed class SoftBody
    {
        internal struct Particle
        {
            internal float U, V, X, Y, Z;
            internal float VX, VY, VZ, TargetX, TargetY, TargetZ, Near;
        }

        private readonly int width, height;
        private readonly float scale, lengthX, lengthY, diagonal, span;
        internal readonly int Columns, Rows;
        internal readonly Particle[] Nodes;
        private readonly float gripX, gripY, inwardX, inwardY, edgeWeight;
        private float foldX, foldY, pressTime, releaseTime, stepCarry;
        private float wave, waveSpeed, speedX, speedY;
        private Point previous;
        internal bool Dropping { get; private set; }
        internal bool Done { get; private set; }
        internal PointF Tip { get; private set; }
        internal float Phase { get; private set; }

        private static float Clip(float x, float lo, float hi) { return Math.Max(lo, Math.Min(x, hi)); }
        internal static float Smooth(float x)
        {
            x = Clip(x, 0, 1);
            return x * x * (3 - 2 * x);
        }
        internal static float Norm(float x,float y) { return (float)Math.Sqrt(x*x + y*y); }

        internal SoftBody(Size size, float dpi, Point grip)
        {
            width = size.Width;
            height = size.Height;
            scale = Math.Max(.75f, Math.Min(4f, dpi));
            Columns = (int)Clip((float)Math.Ceiling(width/(15f*scale))+1, 15, 67);
            Rows = (int)Clip((float)Math.Ceiling(height/(15f*scale))+1, 11, 51);
            lengthX = width/(float)(Columns-1);
            lengthY = height/(float)(Rows-1);
            diagonal = Norm(lengthX,lengthY);
            span = Math.Min(Math.Min(width,height)*.39f, 184*scale);
            Nodes = new Particle[Columns*Rows];
            gripX = grip.X;
            gripY = grip.Y;
            Tip = grip;
            float marginX = Math.Min(width * .31f, 171 * scale);
            float marginY = Math.Min(height * .33f, 146 * scale);
            float x = Smooth(1 - gripX/marginX) - Smooth(1 - (width-gripX)/marginX);
            float y = Smooth(1 - gripY/marginY) - Smooth(1 - (height-gripY)/marginY);
            float k = Math.Max(.001f, Norm(x,y));
            inwardX = x/k; inwardY = y/k;
            edgeWeight = Smooth(k*1.33f);
            for (int j=0;j<Rows;j++)
            for (int i=0;i<Columns;i++)
            {
                float u = i * lengthX, v = j * lengthY;
                float d = Norm(u-gripX,v-gripY)/span;
                Nodes[j*Columns+i] = new Particle {
                    U=u,V=v,X=u,Y=v,Near=(float)Math.Exp(-.76f*d*d)
                };
            }
        }

        // Inward motion from the border is spent peeling the mat. An outward
        // pull or a grab near the middle translates it across the desktop.
        internal Point Translation(Point delta)
        {
            float d = Norm(delta.X,delta.Y);
            if (d < .01f) { foldX=foldY=0; return Point.Empty; }
            float direction = (delta.X*inwardX+delta.Y*inwardY)/d;
            float peel = edgeWeight * Smooth((direction - .04f)/.57f);
            float limit = (.86f * (Math.Abs(delta.X)*width + Math.Abs(delta.Y)*height)) / d;
            peel = Math.Min(peel, limit/d);
            foldX = delta.X * peel;
            foldY = delta.Y * peel;
            return new Point(delta.X - (int)Math.Round(foldX), delta.Y - (int)Math.Round(foldY));
        }

        internal void Release()
        {
            if (Dropping) return;
            Dropping = true;
            releaseTime = 0;
            waveSpeed = Clip(waveSpeed - .15f * Norm(speedX, speedY), -420*scale, 420*scale);
        }

        // Moving the local drawing frame must not teleport the particles.
        internal void MoveFrame(Point origin)
        {
            int dx = origin.X - previous.X, dy = origin.Y - previous.Y;
            previous = origin;
            if (dx == 0 && dy == 0) return;
            float limit = 69*scale;
            for (int k=0; k<Nodes.Length; k++)
            {
                Nodes[k].X = Clip(Nodes[k].X - dx, -limit, width+limit);
                Nodes[k].Y = Clip(Nodes[k].Y - dy, -limit, height+limit);
            }
        }

        internal void Advance(float elapsed, Point displacement, PointF travel)
        {
            if (Done) return;
            float dt = Clip(elapsed,.001f,.067f);
            if (Dropping) releaseTime += dt;
            else pressTime = Math.Min(.42f,pressTime+dt);

            float maxSpeed = 2400*scale;
            float mix = Math.Min(1, dt*21);
            float oldSpeed = Norm(speedX, speedY);
            speedX += (Clip(travel.X/dt,-maxSpeed,maxSpeed)-speedX)*mix;
            speedY += (Clip(travel.Y/dt,-maxSpeed,maxSpeed)-speedY)*mix;
            float speed = Norm(speedX,speedY);
            waveSpeed += Clip((speed-oldSpeed)*.12f,-140*scale,140*scale);
            MoveFrame(displacement);
            float level = (1 - (float)Math.Exp(-pressTime*18)) * (1-Smooth(releaseTime/.31f));
            float bend = 1-Smooth(releaseTime/.34f);
            Phase = Math.Max(level, Norm(foldX,foldY)>1 ? bend : 0);
            Goals(foldX*bend, foldY*bend, level);

            // Fixed substeps bound the response even when the compositor stalls.
            const float tick = 1f/120;
            stepCarry += dt;
            while (stepCarry >= tick)
            {
                float accel = -352*wave - 11.5f*waveSpeed;
                waveSpeed += accel*tick;
                wave = Clip(wave+waveSpeed*tick,-13*scale,13*scale);
                Step(tick);
                stepCarry -= tick;
            }
            if (Dropping && releaseTime >= .66f) Done=true;
        }

        private void Goals(float fx,float fy,float level)
        {
            float distance = Norm(fx,fy);
            float ax = distance>.0001f ? fx/distance : inwardX;
            float ay = distance>.0001f ? fy/distance : inwardY;
            float bend = Smooth(distance / (54*scale));
            float radius = Math.Min(.19f*distance + 6*scale, 35*scale);
            float angle = 1.55f + 1.45f*distance/(distance+65*scale);
            float sine = (float)Math.Sin(angle), cosine=(float)Math.Cos(angle);
            float hinge = (distance+radius*(sine-angle*cosine))/(1-cosine);
            float arcLength = angle * radius;
            float height = Math.Min(99*scale,span*.64f) * level;
            float loose = Math.Min(1,Norm(speedX,speedY)/(1050*scale));
            float fade = 1-Smooth(releaseTime/.50f);
            Tip = new PointF(gripX+fx,gripY+fy);
            for(int k=0;k<Nodes.Length;k++)
            {
                float u=Nodes[k].U,v=Nodes[k].V,x=u-gripX,y=v-gripY;
                float near = Nodes[k].Near;
                float normal = x*ax+y*ay, side = y*ax-x*ay;
                // The contact line bows away from the grip instead of making
                // one long, straight paper crease across the entire surface.
                float crease = hinge - side*side*.47f/(102*scale+1.27f*distance);
                float s = crease-normal, curl=0, rise=0;
                if (s>0 && bend>0)
                {
                    if (s<arcLength)
                    {
                        float a=s/radius;
                        curl = s-radius*(float)Math.Sin(a);
                        rise = radius*(1-(float)Math.Cos(a));
                    }
                    else
                    {
                        float free=s-arcLength;
                        curl=s-radius*sine-free*cosine;
                        rise=radius*(1-cosine)+free*sine;
                    }
                    curl*=bend;
                    rise*=bend;
                }

                float lift = height*near*(1-.92f*bend);
                float pull = .17f*near*level*(1-bend);
                float lag = (1-near)*loose;
                float ripple = wave*fade*(.5f+.5f*near) +
                    loose*level*scale*(float)Math.Sin((x+y)/span * 4.8f)*8;
                float tuck = 14*scale*near*edgeWeight*level*(1-bend);
                float wantedX = u + ax*curl - x*pull - lag*.012f*speedX + inwardX*tuck;
                float wantedY = v + ay*curl - y*pull - lag*.012f*speedY + inwardY*tuck;
                float wantedZ = Math.Max(0,rise+lift+ripple);
                Nodes[k].TargetX=wantedX;
                Nodes[k].TargetY=wantedY;
                Nodes[k].TargetZ=Math.Min(230*scale,wantedZ);
            }
        }

        private void Step(float dt)
        {
            for(int k=0;k<Nodes.Length;k++)
            {
                Particle p=Nodes[k];
                float near=p.Near, freq=23+near*45;
                float spring=freq*freq*dt;
                float damping=freq*(1.52f-.23f*near)*dt;
                p.VX += (p.TargetX-p.X)*spring - p.VX*damping;
                p.VY += (p.TargetY-p.Y)*spring - p.VY*damping;
                p.VZ += (p.TargetZ-p.Z)*spring - p.VZ*(damping*.87f);
                p.X+=p.VX*dt;p.Y+=p.VY*dt;p.Z+=p.VZ*dt;
                if(p.Z<0) { p.Z=0; p.VZ=Math.Max(0,-p.VZ*.095f); }
                Nodes[k]=p;
            }

            // Structural and diagonal distance constraints transmit a tug
            // across the sheet and keep the film from stretching like rubber.
            for(int y=0;y<Rows;y++)
            for(int x=0;x<Columns;x++)
            {
                int i=y*Columns+x;
                if(x>0) Link(i,i-1,lengthX,.65f);
                if(y>0) Link(i,i-Columns,lengthY,.65f);
                if(x>0 && y>0) Link(i,i-Columns-1,diagonal,.31f);
                if(x<Columns-1 && y>0) Link(i,i-Columns+1,diagonal,.31f);
            }
        }

        private void Link(int a,int b,float rest,float tension)
        {
            float dx=Nodes[b].X-Nodes[a].X,dy=Nodes[b].Y-Nodes[a].Y,dz=Nodes[b].Z-Nodes[a].Z;
            float len=(float)Math.Sqrt(dx*dx+dy*dy+dz*dz);
            if (len<.01f) return;
            float t=tension*(1-rest/len);
            float m1=.5f+.43f*(Nodes[b].Near-Nodes[a].Near),m2=1-m1;
            dx*=t;dy*=t;dz*=t;
            Nodes[a].X+=m1*dx; Nodes[b].X-=m2*dx;
            Nodes[a].Y+=m1*dy; Nodes[b].Y-=m2*dy;
            Nodes[a].Z=Math.Max(0,Nodes[a].Z+m1*dz);
            Nodes[b].Z=Math.Max(0,Nodes[b].Z-m2*dz);
        }
    }
}
