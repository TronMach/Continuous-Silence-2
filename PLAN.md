# Continuous Silence: Modernization Plan

## 1. What the old program does

I looked inside both files in `C:\Program Files (x86)\VetterSoft\Continuous Silence`:

| File | Findings |
|---|---|
| `Continuous Silence.exe` | A 155 KB **.NET Framework 2.0** WinForms app from 2008 (VetterSoft, v1.0.0.0). It has a hidden form, a tray icon, and a right-click menu with only **Close**. At startup it calls `SoundPlayer.PlayLooping()` on `silence.wav`. It has no settings, no logging, and no device handling. |
| `silence.wav` | 30 seconds, 16-bit mono, 44.1 kHz. **Every sample is exactly 0.** It contains no signal at all, just digital silence. |

So the whole program amounts to "loop a 30-second file of zeros forever on the default audio device."

## 2. Probable reasons it stopped working

1. **Pure digital zeros don't keep many devices awake.** USB DACs, HDMI/optical receivers and powered speakers with auto-standby look for real signal. A stream of exact zeros counts as silence to them, so they power down anyway. Older hardware or drivers may have treated an open stream as "active," and newer ones don't. *This is the most likely cause.*
2. **It only uses the default device it found at launch.** `SoundPlayer` uses the legacy waveOut path. If the default device changes, or if the device drops and reconnects (sleep/resume, HDMI monitor power cycle, USB re-enumeration, Bluetooth headset), playback can stop or move without any visible sign. The program never recovers.
3. **Gap at the loop point.** `PlayLooping` can leave a tiny gap each time the file restarts. Some devices treat that gap as a reason to start their standby timer.
4. **Old runtime.** It needs .NET Framework 3.5 (which includes 2.0) turned on in Windows 10/11. If that feature was removed or broken by an update, the program may fail to launch or exit without an error.
5. **You can't see what it's doing.** It has no status, log or autostart control, so you can't tell whether it's running, which device it's playing to, or whether it started with Windows.

## 3. Goals for the new version

- Keep the speakers or DAC awake **reliably**, using an inaudible signal rather than literal zeros.
- **Follow device changes automatically**, and recover after sleep/resume and reconnects.
- Add a **settings window** and a tray icon that shows status.
- Use **no WAV file**: the signal is generated in code, so there's no loop gap.
- Build it on a modern runtime as a single-file .exe that needs no .NET install.

## 4. Proposed design

**Stack:** C# / .NET 8, WinForms tray app, with [NAudio](https://github.com/naudio/NAudio) for WASAPI output. It ships as a self-contained single-file `.exe`. *(A Python + `sounddevice` + `pystray` version is a possible alternative, but it's heavier to package and slower to start at boot.)*

### Core components

| Component | Responsibility |
|---|---|
| `KeepAliveEngine` | Opens a WASAPI shared-mode stream and feeds it generated samples continuously. Generating the samples removes the loop gap. |
| `SignalGenerator` | Modes: **Digital silence** (same as the old app), **Inaudible noise** (default: low-level dither at about −90 to −80 dBFS), **Sub-audible tone** (for example 10–20 Hz at a very low level, for devices that ignore noise). The level can be adjusted. |
| `DeviceWatcher` | Uses `IMMNotificationClient` to detect default-device changes, device add/remove and state changes, and rebuilds the stream automatically. Also listens for power resume (`SystemEvents.PowerModeChanged`). |
| `Watchdog` | Checks every N seconds that the stream is alive and restarts it if not. |
| `Settings` | A JSON file in `%AppData%\ContinuousSilence\settings.json`. |
| `TrayUI` | The tray icon changes color for playing, paused and error. The menu has Pause/Resume, Device ▸, Mode ▸, Settings…, Open log, Exit. |
| `SettingsForm` | Device picker ("Follow Windows default" or a specific device), signal mode, level slider, **Test** button (briefly plays an audible beep to confirm the device), Start with Windows, Watchdog interval. |
| `Logger` | A rolling text log in `%AppData%\ContinuousSilence\logs\` covering device switches, restarts and errors. This makes problems like the DAC issue diagnosable. |
| Autostart | `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` entry, switched on or off from Settings. This needs no admin rights. |

### Optional extras (later)
- **Smart pause:** stop the keep-alive signal while other apps are already playing audio, using the WASAPI session/peak meters. Also pause during exclusive-mode use.
- **Multiple devices at once**, for example both the DAC and HDMI.
- **Hotkey** to pause and resume.
- **Schedule**, for example only during work hours.

## 5. Build phases

| Phase | Work | Done when |
|---|---|---|
| 1. Skeleton | .NET 8 tray app, icon, Exit, single-instance lock | The tray icon appears and only one copy can run |
| 2. Engine | WASAPI output plus the signal generator (all three modes) | The DAC stays awake for 30+ minutes using noise mode |
| 3. Resilience | Device watcher, power-resume handling, watchdog, logging | It survives a default-device switch, unplugging and replugging the DAC, and sleep/resume |
| 4. Settings UI | Settings form, JSON persistence, Test button, autostart | All options persist across reboot |
| 5. Package | Self-contained single-file publish; install to `%LocalAppData%\Programs\ContinuousSilence` | It runs on a clean machine with no .NET installed |
| 6. Cutover | Remove the old app's startup entry (keep its files as a fallback until the new one is proven) | One week with no dropouts |

## 6. Test checklist

- [ ] The speakers or DAC stay on with nothing else playing (noise mode, then tone mode if needed)
- [x] After a quiet spell, sounds start in full: `test\Play start test.cmd` plays all three beeps (and clips the first one with the app paused). Confirmed 2026-11-29 on Realtek Digital Output: full with the app running, first beep cut off after ~4 quiet minutes paused.
- [ ] Nothing is audible at the chosen level, with the volume turned all the way up
- [ ] Switch the Windows default device → it follows within a few seconds
- [ ] Unplug and replug the USB DAC or power-cycle the HDMI display → it recovers
- [ ] Sleep and wake the PC → it recovers
- [ ] Normal audio (music, games, calls) plays over it with no glitches
- [ ] Starts automatically at login
- [ ] CPU use near 0% and memory under 30 MB

## 7. Questions to settle before building

1. Which audio device does this happen on (USB DAC, HDMI/monitor, optical to a receiver, powered speakers)?
2. Should the default signal be **inaudible noise** or a **sub-audible tone**? (Noise is recommended; the tone is the fallback.)
3. Should Smart pause be in the first version or added later?
4. Should the old VetterSoft folder be left in place or moved aside after cutover?
