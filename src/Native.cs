using System;
using System.Runtime.InteropServices;

namespace PeekMat
{
    internal static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        internal struct PointI
        {
            internal int X, Y;
            internal PointI(int x, int y) { X = x; Y = y; }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        internal struct Blend
        {
            internal byte Op, Flags, Alpha, Format;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct BitmapInfo
        {
            internal uint Size;
            internal int Width, Height;
            internal ushort Planes, Bits;
            internal uint Compression, ImageSize;
            internal int XResolution, YResolution;
            internal uint Colors, Important;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct Tracking
        {
            internal int Size, Flags;
            internal IntPtr Window;
            internal int Time;
        }

        internal const int Popup = unchecked((int)0x80000000);
        internal const int Layered = 0x80000, ToolWindow = 0x80, NoActivate = 0x08000000;
        internal const int Hide = 0, ShowNoActivate = 4;
        internal const int MouseMove = 0x0200, LeftDown = 0x0201, LeftUp = 0x0202;
        internal const int RightUp = 0x0205, MouseWheel = 0x020a, MouseLeave = 0x02a3;
        internal const int CaptureChanged = 0x215, MouseActivate = 0x21, CancelMode = 0x1f;
        internal const int HotKey = 0x0312, SettingsChanged = 0x001a, DisplayChanged = 0x007e;
        internal const int ThemeChanged = 0x031a, DpiChanged = 0x02e0, PowerBroadcast = 0x0218;
        internal const int Close = 0x0010, EndSession = 0x0016, SetCursor = 0x20;
        internal const int CtrlAltOnce = 0x4003;
        internal const int PositionOnly = 0x0001 | 0x0002 | 0x0010 | 0x0200;

        [DllImport("user32.dll", SetLastError = true)] internal static extern bool PaintDesktop(IntPtr dc);
        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool UpdateLayeredWindow(IntPtr window, IntPtr destDC, ref PointI location,
            ref PointI dimensions, IntPtr srcDC, ref PointI offset, uint key, ref Blend blend, uint flags);
        [DllImport("gdi32.dll", SetLastError = true)] internal static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll", SetLastError = true)]
        internal static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfo info, uint usage,
            out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll")] internal static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] internal static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] internal static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll", SetLastError = true)]
        internal static extern bool SetViewportOrgEx(IntPtr dc, int x, int y, IntPtr old);
        [DllImport("gdi32.dll")] internal static extern bool GdiFlush();

        [DllImport("user32.dll")] internal static extern bool ShowWindow(IntPtr hwnd, int command);
        [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern IntPtr WindowFromPoint(PointI pt);
        [DllImport("user32.dll")] internal static extern bool GetCursorPos(out PointI point);
        [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] internal static extern IntPtr GetCapture();
        [DllImport("user32.dll")] internal static extern IntPtr SetCapture(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern bool ReleaseCapture();
        [DllImport("user32.dll")] internal static extern bool TrackMouseEvent(ref Tracking tracking);
        [DllImport("user32.dll")] internal static extern IntPtr GetWindow(IntPtr hwnd, uint command);
        [DllImport("user32.dll")] internal static extern IntPtr GetShellWindow();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        internal static extern IntPtr FindWindow(string className, string windowName);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        internal static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string name);
        [DllImport("user32.dll")] internal static extern bool SetWindowPos(
            IntPtr hwnd, IntPtr after, int x, int y, int width, int height, int flags);
        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        internal static extern int RegisterWindowMessage(string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        internal static extern bool PostMessage(IntPtr hwnd, int message, IntPtr wp, IntPtr lp);
        [DllImport("user32.dll")] internal static extern uint GetDpiForWindow(IntPtr hwnd);
    }
}
