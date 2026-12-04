// Generates the keep-alive signal and streams it through WASAPI shared mode.
// Recovers automatically from device changes, unplugging, and sleep/resume.
using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace ContinuousSilence
{
    internal enum EngineState { Starting, Playing, Paused, Error }

    internal sealed class AudioEngine
    {
        public event Action<EngineState, string> StatusChanged;

        private Thread _thread;
        private volatile bool _stop;
        private volatile bool _paused;
        private volatile bool _restart;
        private int _beepFrames;              // frames of test beep remaining
        private readonly AutoResetEvent _wake = new AutoResetEvent(false);

        // Settings snapshot (replaced atomically)
        private volatile AppSettings _settings;

        // Signal state
        private uint _rng = 2463534242;
        private double _tonePhase, _beepPhase;
        private double _amplitude;            // linear amplitude after volume compensation

        public string CurrentDeviceName { get; private set; }
        public EngineState State { get; private set; }

        public AudioEngine(AppSettings s) { _settings = s.Clone(); }

        public void Start()
        {
            _thread = new Thread(Run) { IsBackground = true, Name = "AudioEngine" };
            _thread.SetApartmentState(ApartmentState.MTA);
            _thread.Start();
        }

        public void Stop()
        {
            _stop = true;
            _wake.Set();
            if (_thread != null) _thread.Join(3000);
        }

        public void Apply(AppSettings s)
        {
            bool deviceChanged = _settings.DeviceId != s.DeviceId;
            _settings = s.Clone();
            if (deviceChanged) RequestRestart("output device changed in settings");
        }

        public bool Paused
        {
            get { return _paused; }
            set { _paused = value; _restart = true; _wake.Set(); Log.Write(value ? "Paused by user" : "Resumed by user"); }
        }

        public void RequestRestart(string reason)
        {
            Log.Write("Restart requested: " + reason);
            _restart = true;
            _wake.Set();
        }

        public void TestBeep() { Interlocked.Exchange(ref _beepFrames, -1); } // -1 = "start beep" (sized once rate is known)

        private void Report(EngineState st, string msg)
        {
            State = st;
            var h = StatusChanged;
            if (h != null) { try { h(st, msg); } catch { } }
        }

        private void Run()
        {
            int failures = 0;
            while (!_stop)
            {
                if (_paused)
                {
                    Report(EngineState.Paused, "Paused");
                    _restart = false;
                    _wake.WaitOne(500);
                    continue;
                }
                try
                {
                    _restart = false;
                    Report(EngineState.Starting, "Connecting to audio device...");
                    RunSession();
                    failures = 0;
                }
                catch (Exception ex)
                {
                    failures++;
                    Log.Write("Audio session error: " + ex.Message);
                    Report(EngineState.Error, "Waiting for device: " + ex.Message);
                    int wait = Math.Min(1000 * failures, 5000);
                    _wake.WaitOne(wait);
                }
            }
        }

        private void RunSession()
        {
            IMMDeviceEnumerator en = null;
            IMMDevice dev = null;
            IAudioClient client = null;
            IAudioRenderClient render = null;
            IAudioEndpointVolume vol = null;
            IntPtr mixFmt = IntPtr.Zero;
            bool started = false;
            try
            {
                en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                AppSettings s = _settings;
                bool followDefault = string.IsNullOrEmpty(s.DeviceId);
                string activeId;

                if (followDefault)
                    CoreAudio.Check(en.GetDefaultAudioEndpoint(CoreAudio.eRender, CoreAudio.eConsole, out dev), "Find default output device");
                else
                    CoreAudio.Check(en.GetDevice(s.DeviceId, out dev), "Find selected output device");
                if (dev == null) throw new Exception("No output device available");

                int devState;
                dev.GetState(out devState);
                if (devState != CoreAudio.DEVICE_STATE_ACTIVE) throw new Exception("Selected device is not active (unplugged or disabled)");

                activeId = DeviceHelper.GetId(dev);
                CurrentDeviceName = DeviceHelper.GetName(dev);

                object o;
                Guid iid = CoreAudio.IID_IAudioClient;
                CoreAudio.Check(dev.Activate(ref iid, CoreAudio.CLSCTX_ALL, IntPtr.Zero, out o), "Open audio client");
                client = (IAudioClient)o;

                try
                {
                    Guid viid = CoreAudio.IID_IAudioEndpointVolume;
                    if (dev.Activate(ref viid, CoreAudio.CLSCTX_ALL, IntPtr.Zero, out o) >= 0) vol = (IAudioEndpointVolume)o;
                }
                catch { vol = null; }

                CoreAudio.Check(client.GetMixFormat(out mixFmt), "Read device format");
                var fmt = SampleFormat.Parse(mixFmt);

                CoreAudio.Check(client.Initialize(CoreAudio.AUDCLNT_SHAREMODE_SHARED, 0, 2000000 /*200 ms*/, 0, mixFmt, IntPtr.Zero), "Initialize stream");
                int bufferFrames;
                CoreAudio.Check(client.GetBufferSize(out bufferFrames), "Get buffer size");
                Guid riid = CoreAudio.IID_IAudioRenderClient;
                CoreAudio.Check(client.GetService(ref riid, out o), "Get render client");
                render = (IAudioRenderClient)o;

                Log.Write(string.Format("Opened '{0}' ({1} Hz, {2} ch, {3}{4}-bit), mode={5}, level={6} dBFS",
                    CurrentDeviceName, fmt.SampleRate, fmt.Channels, fmt.IsFloat ? "float " : "PCM ", fmt.BitsPerSample, s.Mode, s.LevelDb));

                float[] scratch = new float[bufferFrames * fmt.Channels];
                byte[] bytes = new byte[bufferFrames * fmt.BlockAlign];

                // Prefill the whole buffer before starting.
                UpdateAmplitude(vol);
                FillAvailable(client, render, fmt, bufferFrames, scratch, bytes);
                CoreAudio.Check(client.Start(), "Start stream");
                started = true;
                Report(EngineState.Playing, "Playing on " + CurrentDeviceName);

                DateTime nextCheck = DateTime.UtcNow.AddSeconds(2);
                while (!_stop && !_paused && !_restart)
                {
                    FillAvailable(client, render, fmt, bufferFrames, scratch, bytes);
                    _wake.WaitOne(20);

                    if (DateTime.UtcNow >= nextCheck)
                    {
                        nextCheck = DateTime.UtcNow.AddSeconds(2);
                        UpdateAmplitude(vol);
                        if (string.IsNullOrEmpty(_settings.DeviceId))
                        {
                            string nowDefault = DeviceHelper.GetDefaultId(en);
                            if (nowDefault != null && nowDefault != activeId)
                            {
                                Log.Write("Windows default output device changed; switching.");
                                break;
                            }
                        }
                        else if (_settings.DeviceId != activeId) break;
                    }
                }
            }
            finally
            {
                if (started && client != null) { try { client.Stop(); } catch { } }
                if (mixFmt != IntPtr.Zero) Marshal.FreeCoTaskMem(mixFmt);
                CoreAudio.Release(render);
                CoreAudio.Release(vol);
                CoreAudio.Release(client);
                CoreAudio.Release(dev);
                CoreAudio.Release(en);
            }
        }

        private void UpdateAmplitude(IAudioEndpointVolume vol)
        {
            AppSettings s = _settings;
            double target = Math.Pow(10.0, s.LevelDb / 20.0);
            if (s.CompensateVolume && vol != null)
            {
                float db;
                try
                {
                    if (vol.GetMasterVolumeLevel(out db) >= 0 && db < 0)
                    {
                        // Windows applies its volume slider digitally on optical/HDMI outputs, which can
                        // push a quiet signal below the smallest step the output can carry. Boost to compensate.
                        double boost = Math.Pow(10.0, -Math.Max(db, -60f) / 20.0);
                        target *= boost;
                    }
                }
                catch { }
            }
            _amplitude = Math.Min(target, 0.01); // never more than -40 dBFS before Windows volume
        }

        private void FillAvailable(IAudioClient client, IAudioRenderClient render, SampleFormat fmt,
                                   int bufferFrames, float[] scratch, byte[] bytes)
        {
            int padding;
            CoreAudio.Check(client.GetCurrentPadding(out padding), "Query buffer");
            int frames = bufferFrames - padding;
            if (frames <= 0) return;
            IntPtr data;
            CoreAudio.Check(render.GetBuffer(frames, out data), "Get buffer");
            Generate(scratch, frames, fmt.Channels, fmt.SampleRate);
            fmt.Write(scratch, frames, bytes, data);
            CoreAudio.Check(render.ReleaseBuffer(frames, 0), "Release buffer");
        }

        private float NextNoise()
        {
            // xorshift32 -> uniform in [-1, 1)
            _rng ^= _rng << 13; _rng ^= _rng >> 17; _rng ^= _rng << 5;
            return (float)((_rng / 2147483648.0) - 1.0);
        }

        private void Generate(float[] buf, int frames, int ch, int rate)
        {
            AppSettings s = _settings;
            float amp = (float)_amplitude;
            if (_beepFrames == -1) Interlocked.Exchange(ref _beepFrames, rate / 2); // 0.5 s
            double toneStep = 2 * Math.PI * s.ToneHz / rate;
            double beepStep = 2 * Math.PI * 440.0 / rate;
            int beepTotal = rate / 2;

            for (int f = 0; f < frames; f++)
            {
                float mono = 0f;
                switch (s.Mode)
                {
                    case SignalMode.Tone:
                        mono = (float)Math.Sin(_tonePhase) * amp;
                        _tonePhase += toneStep;
                        if (_tonePhase > 2 * Math.PI) _tonePhase -= 2 * Math.PI;
                        break;
                    case SignalMode.Silence:
                        mono = 0f;
                        break;
                }

                float beep = 0f;
                if (_beepFrames > 0)
                {
                    int pos = beepTotal - _beepFrames;
                    float env = Math.Min(1f, Math.Min(pos, _beepFrames) / (rate * 0.02f)); // 20 ms fades
                    beep = (float)Math.Sin(_beepPhase) * 0.1f * env;                       // -20 dBFS
                    _beepPhase += beepStep;
                    _beepFrames--;
                }

                for (int c = 0; c < ch; c++)
                {
                    float v = (s.Mode == SignalMode.Noise) ? NextNoise() * amp : mono;
                    buf[f * ch + c] = v + beep;
                }
            }
        }
    }

    internal sealed class SampleFormat
    {
        public int Channels, SampleRate, BitsPerSample, BlockAlign;
        public bool IsFloat;

        public static SampleFormat Parse(IntPtr p)
        {
            var f = new SampleFormat();
            ushort tag = (ushort)Marshal.ReadInt16(p, 0);
            f.Channels = Marshal.ReadInt16(p, 2);
            f.SampleRate = Marshal.ReadInt32(p, 4);
            f.BlockAlign = Marshal.ReadInt16(p, 12);
            f.BitsPerSample = Marshal.ReadInt16(p, 14);
            if (tag == 0xFFFE)
            {
                byte[] g = new byte[16];
                Marshal.Copy(IntPtr.Add(p, 24), g, 0, 16);
                Guid sub = new Guid(g);
                if (sub == CoreAudio.SUBTYPE_FLOAT) f.IsFloat = true;
                else if (sub != CoreAudio.SUBTYPE_PCM) throw new Exception("Unsupported device format " + sub);
            }
            else if (tag == 3) f.IsFloat = true;
            else if (tag != 1) throw new Exception("Unsupported device format tag " + tag);
            if (f.IsFloat && f.BitsPerSample != 32) throw new Exception("Unsupported float width " + f.BitsPerSample);
            if (!f.IsFloat && f.BitsPerSample != 16 && f.BitsPerSample != 24 && f.BitsPerSample != 32)
                throw new Exception("Unsupported PCM width " + f.BitsPerSample);
            return f;
        }

        public void Write(float[] src, int frames, byte[] tmp, IntPtr dst)
        {
            int n = frames * Channels;
            if (IsFloat)
            {
                Marshal.Copy(src, 0, dst, n);
                return;
            }
            int bps = BitsPerSample / 8;
            int o = 0;
            for (int i = 0; i < n; i++)
            {
                float v = src[i];
                if (v > 1f) v = 1f; else if (v < -1f) v = -1f;
                if (bps == 2)
                {
                    short x = (short)Math.Round(v * 32767f);
                    tmp[o++] = (byte)x; tmp[o++] = (byte)(x >> 8);
                }
                else if (bps == 3)
                {
                    int x = (int)Math.Round(v * 8388607f);
                    tmp[o++] = (byte)x; tmp[o++] = (byte)(x >> 8); tmp[o++] = (byte)(x >> 16);
                }
                else
                {
                    int x = (int)Math.Round(v * 2147483520.0);
                    tmp[o++] = (byte)x; tmp[o++] = (byte)(x >> 8); tmp[o++] = (byte)(x >> 16); tmp[o++] = (byte)(x >> 24);
                }
            }
            Marshal.Copy(tmp, 0, dst, frames * BlockAlign);
        }
    }
}
