using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PeekMat
{
    internal sealed partial class MatWindow
    {
        private bool dragging, hovering;
        private Rectangle dragStart, dragArea;
        private Point downPoint, lastPoint;
        private Grip grip;
        private PointF light;
        private float glow;
        private long enteredAt, lastFrame;
        private int wheel;

        private Point Local(Point p) { return new Point(p.X - Box.X, p.Y - Box.Y); }

        private static Cursor CursorFor(Grip g)
        {
            if (g == Grip.Left || g == Grip.Right) return Cursors.SizeWE;
            if (g == Grip.Top || g == Grip.Bottom) return Cursors.SizeNS;
            if (g == (Grip.Top | Grip.Left) || g == (Grip.Bottom | Grip.Right)) return Cursors.SizeNWSE;
            if (g != Grip.Move) return Cursors.SizeNESW;
            return Cursors.SizeAll;
        }

        private void Track()
        {
            var t = new Native.Tracking { Size = Marshal.SizeOf(typeof(Native.Tracking)),
                                          Flags = 2, Window = Handle };
            Native.TrackMouseEvent(ref t);
        }

        private void CheckPointer()
        {
            if (!Showing || dragging || glass == null) return;
            Native.PointI p;
            if (!Native.GetCursorPos(out p)) { Leave(); return; }
            Point local = Local(new Point(p.X, p.Y));
            if (glass.Contains(local) && Native.WindowFromPoint(p) == Handle && (tray == null || !tray.MenuOpen))
                Hover(local);
            else Leave();
        }

        private void Hover(Point local)
        {
            if (!Showing || dragging || glass == null || !glass.Contains(local)) return;
            if (!hovering)
            {
                hovering = true;
                enteredAt = lastFrame = clock.ElapsedMilliseconds;
                light = local;
                glow = 0;
                Track();
            }
            else if (local == lastPoint && glow == 1) return;
            lastPoint = local;
            if (!frame.Enabled) frame.Start();
        }

        private void Leave()
        {
            if (dragging || !hovering) return;
            hovering = false;
            glow = 0;
            frame.Stop();
            // Do not fade out. Even one stale frame would leave a visible seam.
            Paint();
        }

        private void StartDrag(Point p)
        {
            if (dragging || glass == null || !glass.Contains(Local(p))) return;
            downPoint = p;
            dragStart = Box;
            dragArea = Screen.FromRectangle(dragStart).WorkingArea;
            grip = Placement.Hit(Local(p), Box.Size, scale);
            hovering = true;
            dragging = true;
            glow = 1;
            light = Local(p);
            Native.SetCapture(Handle);
            frame.Start();
            Paint();
        }

        private void MoveDrag(Point p)
        {
            Rectangle area = grip == Grip.Move ? Screen.FromPoint(p).WorkingArea : dragArea;
            Point delta = new Point(p.X - downPoint.X, p.Y - downPoint.Y);
            Rectangle next = Placement.Drag(dragStart, delta, grip, area, scale);
            if (next == Box && light == (PointF)Local(p)) return;
            Box = next;
            light = Local(p);
            Paint();
        }

        private void StopDrag()
        {
            if (!dragging) return;
            dragging = false;
            if (Native.GetCapture() == Handle) Native.ReleaseCapture();
            SaveSoon();
            Track();
            CheckPointer();
        }

        private void Animate()
        {
            if (dragging)
            {
                MoveDrag(Cursor.Position);
                // A non-activating window can lose button-up during a fast drag.
                if (Native.GetAsyncKeyState(1) >= 0) StopDrag();
                return;
            }
            CheckPointer();
            if (!hovering) { frame.Stop(); return; }
            long now = clock.ElapsedMilliseconds;
            float t = (float)Math.Min(1.0, (now - enteredAt) / 115.0);
            glow = t * (2 - t);
            float factor = (float)(1 - Math.Exp(-Math.Max(1, now - lastFrame) / 36.0));
            lastFrame = now;
            float dx = lastPoint.X - light.X, dy = lastPoint.Y - light.Y;
            if (dx * dx + dy * dy < 0.20f)
            {
                light = lastPoint;
                if (glow == 1) frame.Stop();
            }
            else light = new PointF(light.X + dx * factor, light.Y + dy * factor);
            Paint();
        }

        protected override void WndProc(ref Message message)
        {
            if (!ready) { base.WndProc(ref message); return; }
            if (message.Msg == Program.LocateMessage && tray != null) { Locate(); return; }
            if (message.Msg == taskbarCreated) { desktop = IntPtr.Zero; ScheduleRefresh(); return; }
            switch (message.Msg)
            {
                case Native.MouseActivate:
                    message.Result = new IntPtr(3); // MA_NOACTIVATE
                    return;
                case Native.SetCursor:
                    Cursor.Current = CursorFor(dragging ? grip : Placement.Hit(Local(Cursor.Position), Box.Size, scale));
                    message.Result = new IntPtr(1);
                    return;
                case Native.MouseMove:
                    if (!dragging && (tray == null || !tray.MenuOpen)) Hover(Local(Cursor.Position));
                    return;
                case Native.MouseLeave:
                    Leave();
                    return;
                case Native.LeftDown:
                    StartDrag(Cursor.Position);
                    return;
                case Native.LeftUp:
                    if (dragging) MoveDrag(Cursor.Position);
                    StopDrag();
                    return;
                case Native.CaptureChanged:
                case Native.CancelMode:
                    StopDrag();
                    return;
                case Native.RightUp:
                    if (!dragging && tray != null) { Leave(); tray.OpenAt(Cursor.Position); }
                    return;
                case Native.MouseWheel:
                    if ((message.WParam.ToInt64() & 8) != 0)
                    {
                        wheel += (short)(message.WParam.ToInt64() >> 16);
                        int ticks = wheel / 120;
                        wheel %= 120;
                        ChangeTransparency(Transparency + 5 * ticks);
                    }
                    return;
                case Native.HotKey:
                    if (message.WParam.ToInt32() == ToggleKey && tray != null) Toggle();
                    return;
                case Native.SettingsChanged:
                case Native.ThemeChanged:
                case Native.DisplayChanged:
                case Native.DpiChanged:
                    ScheduleRefresh();
                    return;
                case Native.PowerBroadcast:
                    if (message.WParam.ToInt64() == 18) ScheduleRefresh();
                    break;
                case Native.Close:
                    Quit();
                    return;
                case Native.EndSession:
                    if (message.WParam != IntPtr.Zero) Save();
                    break;
            }
            base.WndProc(ref message);
        }
    }
}
