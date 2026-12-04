# Continuous Silence 2

This replaces the 2008 VetterSoft *Continuous Silence*. It keeps your optical receiver (or a DAC, HDMI device or powered speakers) from going to standby. It does this by streaming a signal that is too quiet to hear but still counts as real audio.

## Why the old one stopped working
- Its `silence.wav` is **pure digital zeros**. Receivers with auto-standby treat zeros as "no signal" and switch off anyway.
- It used an old playback method that **doesn't recover** when the audio device changes, reconnects, or the PC wakes from sleep.
- It had no settings, no log and no way to see whether it was working.

## Install
1. From the [latest release](https://github.com/TronMach/Continuous-Silence-2/releases/latest), download `ContinuousSilence2-Setup-<version>.exe` and run it.
   - Windows may show a SmartScreen prompt for an unsigned program. Choose **More info → Run anyway**.
   - It installs just for you, with no administrator prompt, into `%LocalAppData%\Programs\Continuous Silence 2`. It adds a Start menu shortcut and asks whether to **Start with Windows** (recommended).
2. A green speaker icon appears in the tray.
3. **Turn off the old program at startup:**
   - Open Task Manager and go to **Startup apps**.
   - Disable *Continuous Silence* (VetterSoft), or remove its shortcut from `shell:startup`.
   - You can leave the old folder in place as a fallback.

**Updating:** run the newer setup. It closes the running copy and replaces it, and keeps your settings.

**Uninstalling:** go to **Settings → Apps → Installed apps → Continuous Silence 2 → Uninstall**. It stops the app and removes it from startup. It also asks whether to delete your settings and log.

**Without installing:** the release also has the plain program, `Continuous.Silence.2.exe`. Put it in any folder and run it. On first run it turns on Start with Windows by itself, and you can switch that off in Settings.

You don't need to install anything else. The app runs on .NET Framework 4.8, which comes with Windows 10 and 11.

## Using it
- **Tray icon:** green = playing, yellow = connecting or paused, red = waiting for the device or an error. Hover over it to see the device name.
- **Right-click menu:** Pause/Resume, Settings, Open log, Exit.
- **Double-click** the icon to open Settings.

| Setting | Notes |
|---|---|
| Output device | **Follow the Windows default** (recommended) or one specific output, such as the optical/S/PDIF port |
| Keep-alive signal | **Inaudible noise** (default), a **15 Hz sub-audible tone** as a fallback, or **digital silence** (the old behavior) |
| Signal level | Default −80 dBFS. If the receiver still sleeps, raise it a few dB at a time |
| Keep level constant when Windows volume is lowered | On optical and HDMI outputs, Windows lowers the volume digitally. At a low volume setting that can reduce the quiet signal to pure zeros, so this option boosts it to compensate. Leave it on |
| Test (beep) | Plays a short, audible 440 Hz beep so you can confirm which device it's using |

## Checking it works
The usual sign of a sleeping receiver is that **the start of a sound gets cut off** after a quiet spell. `test\Play start test.cmd` plays three short rising beeps that start at the very first moment of the file.
1. With the app running, let the PC be quiet for a few minutes, then run the test. You should hear all three beeps in full.
2. To compare, choose **Pause** from the tray menu, wait just as long, and run it again. If the first beep is now clipped or missing, the app is what's keeping the start of sounds intact. Remember to **Resume** afterwards.

## Automatic recovery
- When the Windows default device changes, it switches within about 2 seconds.
- When the device is unplugged or disabled, it retries until the device comes back.
- After sleep/resume or unlocking the PC, it reconnects.

## Files
- Settings: `%AppData%\ContinuousSilence\settings.ini`
- Log: `%AppData%\ContinuousSilence\log.txt` (rolls over at 1 MB). Check it if the receiver ever drops out. It records every device switch and reconnect.

## Building from source
- **Installer:** run `make-installer.cmd`. It builds the program and the setup into `dist\`. It needs [Inno Setup 6](https://jrsoftware.org/isinfo.php). The setup script is `installer\ContinuousSilence2.iss`, and it takes the version number from `AssemblyVersion` in `src\Program.cs`.
- **Windows:** run `build.cmd`. It writes `bin\Continuous Silence 2.exe` using the C# compiler that comes with Windows. Close the app first if it's running from `bin`. Or run it by hand: `csc /target:winexe /win32icon:app.ico /out:"Continuous Silence 2.exe" src\*.cs`. Use the `csc.exe` that ships in `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\`.
- **Linux/Mono:** `mcs -sdk:4.8 -target:winexe -win32icon:app.ico -r:System.Windows.Forms.dll -r:System.Drawing.dll -out:"Continuous Silence 2.exe" src/*.cs`

## Possible later additions
- **Smart pause:** stop the signal while other audio is already playing.
- Hotkey, schedule, and multiple devices at once.

## Licence
MIT. See [LICENSE](LICENSE).

This is an independent rewrite. It isn't affiliated with or endorsed by VetterSoft, and it contains no code or files from the original program.
