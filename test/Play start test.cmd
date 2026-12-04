@echo off
rem Plays three rising beeps on the Windows default output. All three should be heard in full.
powershell -NoProfile -Command "(New-Object Media.SoundPlayer '%~dp0start-test.wav').PlaySync()"
