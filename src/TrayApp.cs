using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ContinuousSilence
{
    internal sealed class TrayApp : ApplicationContext
    {
        private readonly NotifyIcon _tray;
        private readonly Control _ui;          // used to marshal engine events onto the UI thread
        private readonly AudioEngine _engine;
        private AppSettings _settings;
        private readonly ToolStripMenuItem _statusItem, _pauseItem;
        private readonly Icon _icoPlaying, _icoPaused, _icoError;
        private SettingsForm _form;
        private string _lastStatus = "Starting...";

        public TrayApp()
        {
            _ui = new Control();
            _ui.CreateControl();

            bool firstRun = !AppSettings.Exists;
            _settings = AppSettings.Load();
            if (firstRun)
            {
                _settings.Save();
                // The installer asks about Start with Windows itself; only the standalone exe turns it on by default.
                if (!Autostart.InstalledBySetup)
                {
                    try { Autostart.Enabled = true; } catch (Exception ex) { Log.Write("Autostart setup failed: " + ex.Message); }
                }
            }
            else Autostart.RefreshPathIfEnabled();

            _icoPlaying = MakeIcon(Color.FromArgb(46, 160, 67));
            _icoPaused = MakeIcon(Color.FromArgb(210, 153, 34));
            _icoError = MakeIcon(Color.FromArgb(207, 34, 46));

            var menu = new ContextMenuStrip();
            _statusItem = new ToolStripMenuItem("Starting...") { Enabled = false };
            _pauseItem = new ToolStripMenuItem("Pause", null, delegate { TogglePause(); });
            menu.Items.Add(_statusItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_pauseItem);
            menu.Items.Add(new ToolStripMenuItem("Settings...", null, delegate { ShowSettings(); }) { Font = new Font(menu.Font, FontStyle.Bold) });
            menu.Items.Add(new ToolStripMenuItem("Open log", null, delegate { OpenLog(); }));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("Exit", null, delegate { ExitThread(); }));

            _tray = new NotifyIcon { Icon = _icoPaused, Text = "Continuous Silence", ContextMenuStrip = menu, Visible = true };
            _tray.DoubleClick += delegate { ShowSettings(); };

            _engine = new AudioEngine(_settings);
            _engine.StatusChanged += OnEngineStatus;
            _engine.Start();

            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            SystemEvents.SessionSwitch += OnSessionSwitch;

            Log.Write("Continuous Silence started (v" + Application.ProductVersion + ")");
            if (firstRun)
                _tray.ShowBalloonTip(5000, "Continuous Silence is running",
                    "It lives here in the tray and starts with Windows. Double-click the icon for settings.", ToolTipIcon.Info);
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume) _engine.RequestRestart("system resumed from sleep");
        }

        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionUnlock || e.Reason == SessionSwitchReason.ConsoleConnect)
                _engine.RequestRestart("session " + e.Reason);
        }

        private void OnEngineStatus(EngineState st, string msg)
        {
            if (_ui.IsDisposed) return;
            try { _ui.BeginInvoke((MethodInvoker)delegate { UpdateStatus(st, msg); }); } catch { }
        }

        private void UpdateStatus(EngineState st, string msg)
        {
            _lastStatus = msg;
            _statusItem.Text = msg;
            _pauseItem.Text = _engine.Paused ? "Resume" : "Pause";
            _tray.Icon = st == EngineState.Playing ? _icoPlaying : st == EngineState.Error ? _icoError : _icoPaused;
            string tip = "Continuous Silence - " + msg;
            _tray.Text = tip.Length > 63 ? tip.Substring(0, 60) + "..." : tip;
            if (_form != null && !_form.IsDisposed) _form.SetStatus(msg);
        }

        private void TogglePause()
        {
            _engine.Paused = !_engine.Paused;
            _pauseItem.Text = _engine.Paused ? "Resume" : "Pause";
        }

        private void ShowSettings()
        {
            if (_form == null || _form.IsDisposed)
            {
                _form = new SettingsForm(_settings, _engine);
                _form.Saved += delegate(AppSettings s)
                {
                    _settings = s;
                    _settings.Save();
                    _engine.Apply(_settings);
                    Log.Write(string.Format("Settings saved: device={0}, mode={1}, level={2}, compensate={3}",
                        string.IsNullOrEmpty(s.DeviceId) ? "default" : s.DeviceId, s.Mode, s.LevelDb, s.CompensateVolume));
                };
                _form.SetStatus(_lastStatus);
            }
            _form.Show();
            _form.WindowState = FormWindowState.Normal;
            _form.Activate();
        }

        private static void OpenLog()
        {
            try
            {
                if (!System.IO.File.Exists(Log.FilePath)) Log.Write("Log opened");
                Process.Start(new ProcessStartInfo(Log.FilePath) { UseShellExecute = true });
            }
            catch (Exception ex) { MessageBox.Show("Could not open the log: " + ex.Message, "Continuous Silence"); }
        }

        protected override void ExitThreadCore()
        {
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            _engine.Stop();
            _tray.Visible = false;
            _tray.Dispose();
            if (_form != null && !_form.IsDisposed) _form.Close();
            Log.Write("Continuous Silence exited");
            base.ExitThreadCore();
        }

        // Small speaker glyph on a colored circle; drawn in code so no icon files are needed.
        internal static Icon MakeIcon(Color color)
        {
            int size = Math.Max(16, SystemInformation.SmallIconSize.Width);
            using (var bmp = new Bitmap(size, size))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    using (var b = new SolidBrush(color)) g.FillEllipse(b, 0, 0, size - 1, size - 1);
                    float u = size / 16f;
                    var body = new PointF[]
                    {
                        new PointF(3.5f*u, 6*u), new PointF(6*u, 6*u), new PointF(9*u, 3.5f*u),
                        new PointF(9*u, 12.5f*u), new PointF(6*u, 10*u), new PointF(3.5f*u, 10*u)
                    };
                    g.FillPolygon(Brushes.White, body);
                    using (var p = new Pen(Color.White, 1.2f * u))
                        g.DrawArc(p, 8 * u, 5 * u, 4.5f * u, 6 * u, -60, 120);
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }
    }
}
