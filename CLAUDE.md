# Continuous Silence 2

Windows tray app that keeps an optical receiver (or DAC/HDMI/speakers) awake by streaming an inaudible signal through WASAPI shared mode. Replaces VetterSoft "Continuous Silence" (2008), which looped an all-zero WAV that receivers ignore.

- Language: C# 5 compatible (must compile with the in-box .NET Framework 4.8 `csc.exe`; avoid C# 6+ features).
- Build: `build.cmd` → `bin\Continuous Silence 2.exe`. No NuGet packages; WASAPI interop is hand-written in `src/Interop.cs`.
- Settings: `%AppData%\ContinuousSilence\settings.ini`; log: `%AppData%\ContinuousSilence\log.txt`.
- User's setup: optical/receiver output; default signal = inaudible noise at -80 dBFS with Windows-volume compensation.
- The user's symptom: the **start of sounds gets cut off** after a quiet spell (once sound is flowing it stays fine). The user can't see the receiver's on/standby state, so "it works" means sounds start in full. Test with `test\Play start test.cmd` (three rising beeps from the first sample; regenerate the clip with `test\make-start-test.ps1`).
- 2026-11-29: stream confirmed at −69.5 dBFS on Realtek Digital Output (−80 + compensation for 50% volume). Listening test passed: all three beeps with the app running; first beep cut off after ~4 quiet minutes with it paused. The default settings fix the user's problem. Planned later: smart pause (stop while other audio plays), hotkey, schedule.
- See PLAN.md for the original design and test checklist.
- GitHub: public repo TronMach/Continuous-Silence-2 (MIT; repo and local folder both renamed from ContinuousSignal on 2026-12-04), branch `main`. `bin/` and `dist/` are ignored. Each GitHub Release gets the setup and the plain exe. Bump `AssemblyVersion` in `src/Program.cs`, run `make-installer.cmd` (Inno Setup 6 is installed per user at `%LOCALAPPDATA%\Programs\Inno Setup 6`), and upload both files from `dist\`.
- Installer (`installer/ContinuousSilence2.iss`): per user, no admin, installs to `%LocalAppData%\Programs\Continuous Silence 2`. It writes `HKCU\Software\ContinuousSilence\Installed=1`, so the app skips its own first-run autostart, and it owns the Run value through the "startup" task. The tray app has no window, so setup and uninstall stop it with taskkill. The user's own copy is now the installed one (2.0.1, since 2026-12-04), not `bin`.
- Testing installs from PowerShell: don't use `Start-Process -Wait`, because it waits for the app the setup launches. Use `-PassThru` and `.WaitForExit()`.
