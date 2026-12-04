using System;
using System.Drawing;
using System.Windows.Forms;

namespace ContinuousSilence
{
    internal sealed class SettingsForm : Form
    {
        public event Action<AppSettings> Saved;

        private readonly AudioEngine _engine;
        private readonly AppSettings _working;
        private readonly ComboBox _device, _mode;
        private readonly TrackBar _level;
        private readonly Label _levelLabel, _status, _hint;
        private readonly CheckBox _compensate, _autostart;

        private static readonly string[] ModeNames =
        {
            "Inaudible noise (recommended)",
            "Sub-audible tone (15 Hz)",
            "Digital silence (like the old program)"
        };

        public SettingsForm(AppSettings current, AudioEngine engine)
        {
            _engine = engine;
            _working = current.Clone();

            Text = "Continuous Silence - Settings";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Font = SystemFonts.MessageBoxFont;
            Padding = new Padding(12);
            Icon = TrayApp.MakeIcon(Color.FromArgb(46, 160, 67));

            var t = new TableLayoutPanel { ColumnCount = 3, AutoSize = true, Dock = DockStyle.Fill };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 340));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            Controls.Add(t);

            // Device
            t.Controls.Add(Lbl("Output device:"), 0, 0);
            _device = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            t.Controls.Add(_device, 1, 0);
            var refresh = new Button { Text = "Refresh", AutoSize = true };
            refresh.Click += delegate { LoadDevices(); };
            t.Controls.Add(refresh, 2, 0);

            // Mode
            t.Controls.Add(Lbl("Keep-alive signal:"), 0, 1);
            _mode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            _mode.Items.AddRange(ModeNames);
            _mode.SelectedIndex = (int)_working.Mode;
            _mode.SelectedIndexChanged += delegate { UpdateEnabled(); };
            t.Controls.Add(_mode, 1, 1);
            t.SetColumnSpan(_mode, 2);

            // Level
            t.Controls.Add(Lbl("Signal level:"), 0, 2);
            _level = new TrackBar { Minimum = -100, Maximum = -40, TickFrequency = 10, SmallChange = 1, LargeChange = 5, Dock = DockStyle.Fill };
            _level.Value = _working.LevelDb;
            _level.ValueChanged += delegate { _levelLabel.Text = _level.Value + " dBFS"; };
            t.Controls.Add(_level, 1, 2);
            _levelLabel = Lbl(_working.LevelDb + " dBFS");
            t.Controls.Add(_levelLabel, 2, 2);

            _hint = new Label
            {
                AutoSize = true, MaximumSize = new Size(480, 0), ForeColor = SystemColors.GrayText,
                Text = "-80 dBFS is far below hearing at normal volume. If the receiver still goes to standby, " +
                       "raise it in small steps (for example -75, then -70)."
            };
            t.Controls.Add(_hint, 1, 3);
            t.SetColumnSpan(_hint, 2);

            _compensate = new CheckBox
            {
                AutoSize = true, Checked = _working.CompensateVolume,
                Text = "Keep the signal level constant when the Windows volume is turned down"
            };
            t.Controls.Add(_compensate, 1, 4);
            t.SetColumnSpan(_compensate, 2);

            _autostart = new CheckBox { AutoSize = true, Text = "Start with Windows" };
            try { _autostart.Checked = Autostart.Enabled; } catch { }
            t.Controls.Add(_autostart, 1, 5);
            t.SetColumnSpan(_autostart, 2);

            // Status
            t.Controls.Add(Lbl("Status:"), 0, 6);
            _status = new Label { AutoSize = true, MaximumSize = new Size(480, 0) };
            t.Controls.Add(_status, 1, 6);
            t.SetColumnSpan(_status, 2);

            // Buttons
            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 12, 0, 0) };
            var close = new Button { Text = "Close", AutoSize = true, DialogResult = DialogResult.Cancel };
            close.Click += delegate { Close(); };
            var save = new Button { Text = "Save", AutoSize = true };
            save.Click += delegate { DoSave(); };
            var test = new Button { Text = "Test (beep)", AutoSize = true };
            test.Click += delegate { _engine.TestBeep(); };
            buttons.Controls.Add(close);
            buttons.Controls.Add(save);
            buttons.Controls.Add(test);
            t.Controls.Add(buttons, 0, 7);
            t.SetColumnSpan(buttons, 3);

            AcceptButton = save;
            CancelButton = close;

            LoadDevices();
            UpdateEnabled();
        }

        private static Label Lbl(string text)
        {
            return new Label { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 8, 8, 3) };
        }

        private void LoadDevices()
        {
            string selectedId = _device.SelectedItem is AudioDeviceInfo ? ((AudioDeviceInfo)_device.SelectedItem).Id : _working.DeviceId;
            _device.Items.Clear();
            var def = new AudioDeviceInfo { Id = "", Name = "Follow the Windows default device" };
            _device.Items.Add(def);
            AudioDeviceInfo pick = def;
            foreach (var d in DeviceHelper.ListOutputDevices())
            {
                _device.Items.Add(d);
                if (!string.IsNullOrEmpty(selectedId) && d.Id == selectedId) pick = d;
            }
            if (!string.IsNullOrEmpty(selectedId) && pick == def)
            {
                var missing = new AudioDeviceInfo { Id = selectedId, Name = "(saved device - not currently connected)" };
                _device.Items.Add(missing);
                pick = missing;
            }
            _device.SelectedItem = pick;
        }

        private void UpdateEnabled()
        {
            bool silent = _mode.SelectedIndex == (int)SignalMode.Silence;
            _level.Enabled = !silent;
            _compensate.Enabled = !silent;
        }

        private void DoSave()
        {
            var s = _working.Clone();
            var dev = _device.SelectedItem as AudioDeviceInfo;
            s.DeviceId = dev == null ? "" : dev.Id;
            s.Mode = (SignalMode)_mode.SelectedIndex;
            s.LevelDb = _level.Value;
            s.CompensateVolume = _compensate.Checked;
            try { if (Autostart.Enabled != _autostart.Checked) Autostart.Enabled = _autostart.Checked; }
            catch (Exception ex) { MessageBox.Show(this, "Couldn't change the startup setting: " + ex.Message, Text); }
            var h = Saved;
            if (h != null) h(s);
            SetStatus("Saved.");
        }

        public void SetStatus(string msg) { if (!IsDisposed) _status.Text = msg; }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
        }
    }
}
