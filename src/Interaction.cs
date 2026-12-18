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
        private SoftBody cloth;
        private Point priorPointer, lastPressPoint;
        private long lastClothTime, lastChange, lastPress = -5000;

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
            if (!Showing || dragging || cloth != null || glass == null) return;
            Native.PointI p;
            if (!Native.GetCursorPos(out p)) { Leave(); return; }
            Point local = Local(new Point(p.X, p.Y));
            if (glass.Contains(local) && Native.WindowFromPoint(p) == Handle && (tray == null || !tray.MenuOpen))
                Hover(local);
            else Leave();
        }

        private void Hover(Point local)
        {
            if (!Showing || dragging || cloth != null || glass == null || !glass.Contains(local)) return;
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
            if (cloth != null && Box.Contains(Cursor.Position)) return;
            cloth = null;
            hovering = false;
            glow = 0;
            frame.Stop();
            // Do not fade out. Even one stale frame would leave a visible seam.
            Paint();
        }

        private Grip GripAt(Point p, bool shift)
        {
            return Material == Finish.Soft && !shift ? Grip.Move : Placement.Hit(Local(p), Box.Size, scale);
        }

        private void StartDrag(Point p, bool shift = false)
        {
            if (dragging || glass == null || !glass.Contains(Local(p))) return;
            long now = clock.ElapsedMilliseconds;
            if (cloth != null) EndMotion();
            bool flatten = Material == Finish.Soft && !shift && now - lastPress < SystemInformation.DoubleClickTime &&
                    Math.Abs(p.X-lastPressPoint.X)<SystemInformation.DoubleClickSize.Width &&
                    Math.Abs(p.Y-lastPressPoint.Y)<SystemInformation.DoubleClickSize.Height;
            lastPress = now;
            lastPressPoint = p;
            if (flatten)
            {
                lastPress = -5000;
                CheckPointer();
                Paint();
                return;
            }
            downPoint = p;
            dragStart = Box;
            dragArea = Screen.FromRectangle(dragStart).WorkingArea;
            grip = GripAt(p,shift);
            if (Material == Finish.Soft && grip == Grip.Move)
            {
                cloth = new SoftBody(Box.Size,scale,Local(p));
                priorPointer = p;
                lastClothTime = lastChange = now;
            }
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
            if (cloth != null)
            {
                long now = clock.ElapsedMilliseconds;
                if (p != priorPointer) lastChange = now;
                else if (now - lastChange > 780) return;
                Point translation = cloth.Translation(delta);
                Rectangle placed = Placement.Drag(dragStart, translation, Grip.Move, area, scale);
                if (placed.Size != dragStart.Size)
                {
                    // A smaller display cannot fit the previous grid.
                    EndMotion();
                    Box = placed;
                    SaveSoon();
                    Paint();
                    return;
                }
                Box = placed;
                AdvanceSheet(now, new PointF(p.X-priorPointer.X, p.Y-priorPointer.Y));
                priorPointer = p;
                Paint();
                return;
            }
            Rectangle next = Placement.Drag(dragStart, delta, grip, area, scale);
            if (next == Box && light == (PointF)Local(p)) return;
            Box = next;
            light = Local(p);
            Paint();
        }

        private void AdvanceSheet(long now, PointF travel)
        {
            Point displacement = new Point(Box.X-dragStart.X, Box.Y-dragStart.Y);
            cloth.Advance((now-lastClothTime)*.001f,displacement,travel);
            lastClothTime = now;
        }

        private void EndMotion()
        {
            if (dragging) SaveSoon();
            dragging = false;
            cloth = null;
            if (Native.GetCapture() == Handle) Native.ReleaseCapture();
            frame.Stop();
            hovering = false;
            glow = 0;
        }

        private void StopDrag()
        {
            if (!dragging) return;
            dragging = false;
            if (Native.GetCapture() == Handle) Native.ReleaseCapture();
            SaveSoon();
            if (cloth != null)
            {
                cloth.Release();
                lastClothTime = clock.ElapsedMilliseconds;
                frame.Start();
                return;
            }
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
            if (cloth != null)
            {
                AdvanceSheet(clock.ElapsedMilliseconds,PointF.Empty);
                if (cloth.Done)
                {
                    cloth=null;
                    frame.Stop();
                    hovering=false;
                    glow=0;
                    CheckPointer();
                    if (hovering)
                    {
                        glow=1;
                        light=lastPoint;
                        enteredAt=clock.ElapsedMilliseconds-200;
                    }
                }
                Paint();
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
                    Grip over = dragging ? grip : GripAt(Cursor.Position, (Control.ModifierKeys & Keys.Shift) != 0);
                    Cursor.Current = Material == Finish.Soft && over == Grip.Move && !dragging
                        ? Cursors.Hand : CursorFor(over);
                    message.Result = new IntPtr(1);
                    return;
                case Native.MouseMove:
                    if (!dragging && (tray == null || !tray.MenuOpen)) Hover(Local(Cursor.Position));
                    return;
                case Native.MouseLeave:
                    Leave();
                    return;
                case Native.LeftDown:
                    StartDrag(Cursor.Position, (message.WParam.ToInt64() & 4) != 0);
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
                    if (!dragging && tray != null) { EndMotion(); Paint(); tray.OpenAt(Cursor.Position); }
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
