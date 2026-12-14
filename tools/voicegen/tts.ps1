# Generates the raw (unprocessed) source speech for the ship-computer voice lines with eSpeak NG
# (https://github.com/espeak-ng/espeak-ng). eSpeak NG is GPL-3.0, which covers the program, not the speech it
# produces: the clips are ours to ship. (The old Microsoft SAPI voice was dropped: its licence for shipping
# its output in a game is unclear.)
#
#   powershell -ExecutionPolicy Bypass -File tools\voicegen\tts.ps1 -OutDir <dir> [-ESpeak <path to espeak-ng.exe>]
#
# eSpeak NG doesn't need installing: `msiexec /a espeak-ng.msi /qn TARGETDIR=<dir>` unpacks it in place.
param(
    [Parameter(Mandatory = $true)][string]$OutDir,
    [string]$ESpeak = 'espeak-ng',
    [string]$Voice = 'en-us',
    [int]$Speed = 150,
    [int]$Pitch = 38
)

$lines = [ordered]@{
    'twin-lasers'      = 'Twin lasers activated.'
    'plasma-lasers'    = 'Plasma lasers activated.'
    'critical-damage'  = 'Critical damage levels.'
    'checkpoint'       = 'Checkpoint activated.'
    'boss-approaching' = 'Boss approaching.'
}

New-Item -ItemType Directory -Force $OutDir | Out-Null
$data = Split-Path -Parent (Get-Command $ESpeak).Source

foreach ($k in $lines.Keys) {
    # eSpeak NG writes 22050 Hz mono 16-bit PCM, which is what voicegen expects.
    $path = Join-Path $OutDir "$k.src.wav"
    & $ESpeak --path="$data" -v $Voice -s $Speed -p $Pitch -w $path $lines[$k]
    if ($LASTEXITCODE -ne 0) { throw "eSpeak NG failed on $k" }
    Write-Host "wrote $path"
}
