using System;
using System.Globalization;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("PeekMat")]
[assembly: AssemblyProduct("PeekMat")]
[assembly: AssemblyDescription("A wallpaper-matched desk mat for Windows")]
[assembly: AssemblyCompany("jackliuqinfen")]
[assembly: AssemblyCopyright("Copyright © 2026 jackliuqinfen")]
[assembly: AssemblyVersion("1.1.1.0")]
[assembly: AssemblyFileVersion("1.1.1.0")]

namespace PeekMat
{
    internal static class Program
    {
        internal const string WindowTitle = "PeekMat.Desktop.1939CD79";
        internal static readonly int LocateMessage = Native.RegisterWindowMessage(WindowTitle + ".Locate");
        private static readonly bool Chinese = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh";
        internal static string T(string en, string zh) { return Chinese ? zh : en; }

        [STAThread]
        private static void Main(string[] args)
        {
            bool first;
            bool quit = args.Length == 1 && args[0].Equals("--quit", StringComparison.OrdinalIgnoreCase);
            using (var gate = new Mutex(true, @"Local\" + WindowTitle, out first))
            {
                if (!first || quit)
                {
                    if (!first)
                    {
                        IntPtr existing = Native.FindWindow(null, WindowTitle);
                        if (existing != IntPtr.Zero)
                            Native.PostMessage(existing, quit ? Native.Close : LocateMessage, IntPtr.Zero, IntPtr.Zero);
                    }
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                try
                {
                    using (var mat = new MatWindow())
                    {
                        mat.Start();
                        Application.Run();
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(T("PeekMat stopped. Your desktop files have not been changed.",
                                      "PeekMat 已停止运行。桌面文件未被改动。") + "\n\n" + ex.Message,
                                      "PeekMat", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                finally { gate.ReleaseMutex(); }
            }
        }
    }
}
