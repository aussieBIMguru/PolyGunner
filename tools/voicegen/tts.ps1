# Generates the raw (unprocessed) source speech for the ship-computer voice lines.
# Run with Windows PowerShell 5.1 (System.Speech is .NET Framework only):
#   powershell -ExecutionPolicy Bypass -File tools\voicegen\tts.ps1 -OutDir <dir>
param(
    [Parameter(Mandatory = $true)][string]$OutDir,
    [string]$Voice = 'Microsoft David Desktop',
    [int]$Rate = -1
)

Add-Type -AssemblyName System.Speech

$lines = [ordered]@{
    'twin-lasers'      = 'Twin lasers activated.'
    'hyper-lasers'     = 'Hyper lasers activated.'
    'critical-damage'  = 'Critical damage levels.'
    'checkpoint'       = 'Checkpoint activated.'
    'boss-approaching' = 'Boss approaching.'
}

New-Item -ItemType Directory -Force $OutDir | Out-Null
$synth = New-Object System.Speech.Synthesis.SpeechSynthesizer
$synth.SelectVoice($Voice)
$synth.Rate = $Rate
$synth.Volume = 100
$fmt = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(22050, [System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen, [System.Speech.AudioFormat.AudioChannel]::Mono)

foreach ($k in $lines.Keys) {
    $path = Join-Path $OutDir "$k.src.wav"
    $synth.SetOutputToWaveFile($path, $fmt)
    $synth.Speak($lines[$k])
    $synth.SetOutputToNull()
    Write-Host "wrote $path"
}
$synth.Dispose()
