# Writes start-test.wav: three short rising beeps that begin at the very first sample.
# If the receiver clips the start of sounds, the first beep (or part of it) goes missing.
$path = Join-Path $PSScriptRoot "start-test.wav"
$rate = 48000; $ch = 2
$beeps = @(600, 800, 1000)          # Hz
$beepSec = 0.20; $gapSec = 0.10; $amp = 0.25   # about -12 dBFS
$fade = [int]($rate * 0.003)        # 3 ms edges, no click
$beepN = [int]($rate * $beepSec); $gapN = [int]($rate * $gapSec)
$total = $beeps.Count * $beepN + ($beeps.Count - 1) * $gapN
$data = New-Object byte[] ($total * $ch * 2)
$o = 0
for ($b = 0; $b -lt $beeps.Count; $b++) {
    $step = 2 * [Math]::PI * $beeps[$b] / $rate
    for ($i = 0; $i -lt $beepN; $i++) {
        $env = [Math]::Min(1.0, [Math]::Min($i, $beepN - 1 - $i) / $fade)
        $s = [int16][Math]::Round([Math]::Sin($step * $i) * $amp * $env * 32767)
        for ($c = 0; $c -lt $ch; $c++) { $data[$o++] = $s -band 0xFF; $data[$o++] = ($s -shr 8) -band 0xFF }
    }
    if ($b -lt $beeps.Count - 1) { $o += $gapN * $ch * 2 }
}
$fs = [IO.File]::Create($path); $w = New-Object IO.BinaryWriter($fs)
$w.Write([Text.Encoding]::ASCII.GetBytes("RIFF")); $w.Write([int](36 + $data.Length))
$w.Write([Text.Encoding]::ASCII.GetBytes("WAVEfmt ")); $w.Write([int]16); $w.Write([int16]1); $w.Write([int16]$ch)
$w.Write([int]$rate); $w.Write([int]($rate * $ch * 2)); $w.Write([int16]($ch * 2)); $w.Write([int16]16)
$w.Write([Text.Encoding]::ASCII.GetBytes("data")); $w.Write([int]$data.Length); $w.Write($data)
$w.Close()
"Wrote $path ($([Math]::Round($total / $rate, 2)) s)"
