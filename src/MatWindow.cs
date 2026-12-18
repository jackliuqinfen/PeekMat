using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace PeekMat
{
    internal sealed partial class MatWindow : NativeWindow, IDisposable
    {
        private readonly Preferences prefs;
        private readonly Timer frame = new Timer { Interval = 15 };
        private readonly Timer maintenance = new Timer { Interval = 1500 };
        private readonly Timer refreshDelay = new Timer { Interval = 480 };
        private readonly Timer saveDelay = new Timer { Interval = 350 };
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private Tray tray;
        private Surface canvas;
        private Surface movingCanvas;
        private int[] movingPixels;
        private Glass glass;
        private Backdrop background;
        private float scale = 1;
        private bool hotkey, disposed, ready, notified;
        private IntPtr desktop;
        private int taskbarCreated;
        private const int ToggleKey = 1;

        internal bool Showing { get; private set; }
        internal Finish Material { get { return prefs.Finish; } }
        internal int Transparency { get { return prefs.Transparency; } }
        private Rectangle Box { get { return prefs.Bounds; } set { prefs.Bounds = value; } }

        internal MatWindow()
        {
            prefs = new Preferences(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "PeekMat", "placement.txt"));
            prefs.Load();
        }

        internal void Start()
        {
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            if (Box.IsEmpty || !SystemInformation.VirtualScreen.IntersectsWith(Box))
                Box = Placement.Center(new Size(700, 444), work);
            CreateHandle(new CreateParams {
                Caption = Program.WindowTitle, Style = Native.Popup,
                ExStyle = Native.Layered | Native.NoActivate | Native.ToolWindow,
                X = Box.X, Y = Box.Y, Width = Box.Width, Height = Box.Height
            });
            scale = WindowScale();
            taskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");
            hotkey = Native.RegisterHotKey(Handle, ToggleKey, Native.CtrlAltOnce, (uint)Keys.M);
            frame.Tick += delegate { Animate(); };
            maintenance.Tick += delegate { Maintain(); };
            refreshDelay.Tick += delegate { Refresh(); };
            saveDelay.Tick += delegate { Save(); };
            ready = true;
            Showing = true;
            Refresh();
            tray = new Tray(this, hotkey);
            maintenance.Start();
            if (!hotkey) tray.Warn(Program.T("Ctrl+Alt+M is in use. Click the tray icon instead.",
                                              "Ctrl+Alt+M 已被占用。可以单击托盘图标切换。"));
        }

        private float WindowScale()
        {
            try { return Math.Max(96u, Native.GetDpiForWindow(Handle)) / 96f; }
            catch (EntryPointNotFoundException) { return 1; }
        }

        private void SaveSoon()
        {
            saveDelay.Stop();
            saveDelay.Start();
        }

        private void Save()
        {
            saveDelay.Stop();
            if (!prefs.Save() && !notified && tray != null)
            {
                notified = true;
                tray.Warn(Program.T("Could not save your settings.", "无法保存桌垫设置。"));
            }
        }

        private void ScheduleRefresh()
        {
            refreshDelay.Stop();
            refreshDelay.Start();
        }

        internal void Refresh()
        {
            refreshDelay.Stop();
            EndMotion();
            scale = WindowScale();
            Rectangle area = Screen.FromRectangle(Box).WorkingArea;
            Box = Placement.Fit(Box, area, scale);
            background = Backdrop.Read(SystemInformation.VirtualScreen);
            glass = null;
            if (Showing) ShowAtDesktop();
        }

        private void Paint()
        {
            if (!Showing || background == null || disposed) return;
            if (canvas == null || canvas.Width != Box.Width || canvas.Height != Box.Height)
            {
                if (canvas != null) canvas.Dispose();
                canvas = new Surface(Box.Width, Box.Height);
                glass = null;
            }
            if (glass == null) glass = new Glass(Box.Size, Material, scale);
            if (cloth != null && glass.Sheet != null)
            {
                int pad = glass.Sheet.Margin;
                int w = Box.Width + pad*2, h = Box.Height + pad*2;
                if (movingCanvas == null || movingCanvas.Width != w || movingCanvas.Height != h)
                {
                    ClearMovingCanvas();
                    movingCanvas = new Surface(w,h);
                    movingPixels = new int[checked(w*h)];
                }
                glass.Sheet.Draw(background,Box.Location,cloth.Tip,1,Transparency,movingPixels,pad,cloth);
                movingCanvas.Present(Handle,new Point(Box.Left-pad,Box.Top-pad),movingPixels);
                return;
            }
            glass.Draw(background, Box.Location, light, hovering || dragging ? glow : 0, Transparency);
            canvas.Present(Handle, Box.Location, glass.Pixels);
        }

        private void ClearMovingCanvas()
        {
            if (movingCanvas != null) movingCanvas.Dispose();
            movingCanvas = null;
            movingPixels = null;
        }

        // Sit immediately above the Explorer desktop. No parent change, injected
        // code, topmost flag or modification to the shell's icon list is needed.
        private void PlaceBehindApps()
        {
            if (!Native.IsWindow(desktop) || !Native.IsWindowVisible(desktop) ||
                Native.FindWindowEx(desktop, IntPtr.Zero, "SHELLDLL_DefView", null) == IntPtr.Zero)
            {
                desktop = Native.GetShellWindow();
                if (Native.FindWindowEx(desktop, IntPtr.Zero, "SHELLDLL_DefView", null) == IntPtr.Zero)
                {
                    IntPtr worker = IntPtr.Zero;
                    while ((worker = Native.FindWindowEx(IntPtr.Zero, worker, "WorkerW", null)) != IntPtr.Zero)
                    {
                        if (Native.IsWindowVisible(worker) &&
                            Native.FindWindowEx(worker, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
                        { desktop = worker; break; }
                    }
                }
            }
            // GW_HWNDPREV is the window just above the desktop in Z order.
            IntPtr above = desktop != IntPtr.Zero ? Native.GetWindow(desktop, 3) : new IntPtr(1);
            if (above != Handle)
                Native.SetWindowPos(Handle, above, 0, 0, 0, 0, Native.PositionOnly);
        }

        private void ShowAtDesktop()
        {
            hovering = false;
            glow = 0;
            frame.Stop();
            PlaceBehindApps();
            Paint();
            Native.ShowWindow(Handle, Native.ShowNoActivate);
            PlaceBehindApps();
            CheckPointer();
        }

        private void Maintain()
        {
            if (!Showing) return;
            if (Native.IsIconic(Handle) || !Native.IsWindowVisible(Handle))
                Native.ShowWindow(Handle, Native.ShowNoActivate);
            if (!dragging) PlaceBehindApps();
            CheckPointer();
        }

        internal void Toggle()
        {
            if (Showing)
            {
                EndMotion();
                frame.Stop();
                hovering = false;
                glow = 0;
                Showing = false;
                Native.ShowWindow(Handle, Native.Hide);
            }
            else
            {
                Showing = true;
                ShowAtDesktop();
            }
            tray.Update();
        }

        internal void Locate()
        {
            if (!Showing) Toggle();
            Cursor.Position = new Point(Box.Left + Box.Width / 2, Box.Top + Box.Height / 2);
            CheckPointer();
        }

        internal void Center()
        {
            EndMotion();
            Box = Placement.Center(Box.Size, Screen.FromPoint(Cursor.Position).WorkingArea);
            if (!Showing) Toggle();
            else ShowAtDesktop();
            SaveSoon();
        }

        internal void ChangeFinish(Finish finish)
        {
            if (Material == finish) return;
            EndMotion();
            prefs.Finish = finish;
            glass = null;
            Paint();
            SaveSoon();
        }

        internal void ChangeTransparency(int transparency)
        {
            int next = Math.Min(100, Math.Max(0, transparency));
            if (next == Transparency) return;
            prefs.Transparency = next;
            if (hovering || dragging) Paint();
            SaveSoon();
        }

        internal void Quit()
        {
            if (!disposed) Application.ExitThread();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            ready = false;
            if (Native.GetCapture() == Handle) Native.ReleaseCapture();
            if (hotkey) Native.UnregisterHotKey(Handle, ToggleKey);
            if (saveDelay.Enabled || dragging) Save();
            frame.Dispose();
            maintenance.Dispose();
            refreshDelay.Dispose();
            saveDelay.Dispose();
            if (tray != null) tray.Dispose();
            if (Handle != IntPtr.Zero) DestroyHandle();
            ClearMovingCanvas();
            if (canvas != null) canvas.Dispose();
        }
    }
}
