# voicegen: ship-computer voice lines

Builds the robot announcer clips in `src/PolyGunner.Game/Audio/Voice/`
(22050 Hz, mono, 16-bit PCM WAV).

Pipeline:
1. `tts.ps1` makes plain source speech with [eSpeak NG](https://github.com/espeak-ng/espeak-ng) (voice `en-us`, speed 150, pitch 38).
   eSpeak NG is GPL-3.0; that covers the program, not the speech it makes, so the clips are free to ship. It needs no install:
   `msiexec /a espeak-ng.msi /qn TARGETDIR=<dir>` unpacks it, then pass `-ESpeak <dir>\eSpeak NG\espeak-ng.exe`.
   (The clips were first made with Microsoft's SAPI voice "David"; that was dropped because its licence for shipping output is unclear.)
2. `voicegen.cs` is a .NET 10 file-based app with no dependencies and no csproj. It turns that speech into the robot voice:
   a 24-band channel vocoder driving a 104 Hz saw/pulse carrier (the pitch glides down at the end of the phrase), plus noise for sibilants
   and 20% of the source voice pitched down. After that come a metallic comb and ring-mod, tanh drive, a 9-bit crush with
   11 kHz sample-and-hold, and a short metallic room. Finally the clip is trimmed, faded and normalised to -1 dBFS.

## Regenerate

From the repo root, writing the intermediate files somewhere outside the repo:

```powershell
$tmp = "$env:TEMP\polygunner-voice"
powershell -ExecutionPolicy Bypass -File tools\voicegen\tts.ps1 -OutDir $tmp -ESpeak <path>\espeak-ng.exe
dotnet run tools\voicegen\voicegen.cs -- $tmp src\PolyGunner.Game\Audio\Voice
```

The script prints per-file stats:
- duration, peak and RMS
- `harm%`: the share of energy on harmonics of the carrier (a spectrum with no harmonics there scores about 24%)
- `env r`: the correlation between the source and output band envelopes

To add a line, put it in the `$lines` table in `tts.ps1` and in the `names` array in `voicegen.cs`.
All the DSP settings are in the `Params` class.
