using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Continuous Silence")]
[assembly: AssemblyProduct("Continuous Silence")]
[assembly: AssemblyDescription("Keeps optical/HDMI receivers, DACs and powered speakers awake with an inaudible signal.")]
[assembly: AssemblyCopyright("JohnMark Alpers 2026 (modernized from VetterSoft Continuous Silence, 2008)")]
[assembly: AssemblyVersion("2.0.1.0")]
[assembly: AssemblyFileVersion("2.0.1.0")]
[assembly: ComVisible(false)]

namespace ContinuousSilence
{
    internal static class Program
    {
        [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main()
        {
            bool created;
            using (var mutex = new Mutex(true, @"Local\ContinuousSilence2.SingleInstance", out created))
            {
                if (!created)
                {
                    MessageBox.Show("Continuous Silence is already running. Look for its icon in the system tray.",
                        "Continuous Silence", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                try { SetProcessDPIAware(); } catch { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += (s, e) => Log.Write("UI error: " + e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Write("Fatal error: " + e.ExceptionObject);
                Application.Run(new TrayApp());
                GC.KeepAlive(mutex);
            }
        }
    }
}
