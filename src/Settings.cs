using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Microsoft.Win32;

namespace ContinuousSilence
{
    internal enum SignalMode { Noise, Tone, Silence }

    internal sealed class AppSettings
    {
        public string DeviceId = "";          // empty = follow Windows default
        public SignalMode Mode = SignalMode.Noise;
        public int LevelDb = -80;             // dBFS, peak
        public double ToneHz = 15.0;
        public bool CompensateVolume = true;

        public static string Folder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ContinuousSilence"); }
        }
        private static string FilePath { get { return Path.Combine(Folder, "settings.ini"); } }
        public static bool Exists { get { return File.Exists(FilePath); } }

        public AppSettings Clone() { return (AppSettings)MemberwiseClone(); }

        public static AppSettings Load()
        {
            var s = new AppSettings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    int i = line.IndexOf('=');
                    if (i > 0) d[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
                }
                string v;
                if (d.TryGetValue("DeviceId", out v)) s.DeviceId = v;
                if (d.TryGetValue("Mode", out v)) { SignalMode m; if (Enum.TryParse(v, true, out m)) s.Mode = m; }
                if (d.TryGetValue("LevelDb", out v)) { int x; if (int.TryParse(v, out x)) s.LevelDb = Math.Max(-100, Math.Min(-40, x)); }
                if (d.TryGetValue("ToneHz", out v)) { double x; if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out x)) s.ToneHz = Math.Max(5, Math.Min(30, x)); }
                if (d.TryGetValue("CompensateVolume", out v)) s.CompensateVolume = v != "0" && !v.Equals("false", StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception ex) { Log.Write("Settings load failed: " + ex.Message); }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllLines(FilePath, new[]
                {
                    "DeviceId=" + DeviceId,
                    "Mode=" + Mode,
                    "LevelDb=" + LevelDb.ToString(CultureInfo.InvariantCulture),
                    "ToneHz=" + ToneHz.ToString(CultureInfo.InvariantCulture),
                    "CompensateVolume=" + (CompensateVolume ? "1" : "0"),
                });
            }
            catch (Exception ex) { Log.Write("Settings save failed: " + ex.Message); }
        }
    }

    internal static class Autostart
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "ContinuousSilence";

        private static string Command { get { return "\"" + System.Windows.Forms.Application.ExecutablePath + "\""; } }

        public static bool Enabled
        {
            get
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                {
                    var v = k == null ? null : k.GetValue(ValueName) as string;
                    return v != null;
                }
            }
            set
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) k.SetValue(ValueName, Command);
                    else if (k.GetValue(ValueName) != null) k.DeleteValue(ValueName);
                }
                Log.Write("Start with Windows: " + (value ? "on" : "off"));
            }
        }

        // Set by the installer (HKCU\Software\ContinuousSilence, Installed=1), which handles Start with Windows itself.
        public static bool InstalledBySetup
        {
            get
            {
                try
                {
                    using (var k = Registry.CurrentUser.OpenSubKey(@"Software\ContinuousSilence"))
                        return k != null && k.GetValue("Installed") != null;
                }
                catch { return false; }
            }
        }

        // If the exe was moved, keep the Run entry pointing at the current location.
        public static void RefreshPathIfEnabled()
        {
            try { if (Enabled) Enabled = true; } catch { }
        }
    }

    internal static class Log
    {
        private static readonly object Gate = new object();
        public static string FilePath { get { return Path.Combine(AppSettings.Folder, "log.txt"); } }

        public static void Write(string msg)
        {
            lock (Gate)
            {
                try
                {
                    Directory.CreateDirectory(AppSettings.Folder);
                    var fi = new FileInfo(FilePath);
                    if (fi.Exists && fi.Length > 1024 * 1024)
                    {
                        string old = Path.Combine(AppSettings.Folder, "log.old.txt");
                        if (File.Exists(old)) File.Delete(old);
                        File.Move(FilePath, old);
                    }
                    File.AppendAllText(FilePath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + msg + Environment.NewLine);
                }
                catch { }
            }
        }
    }
}
