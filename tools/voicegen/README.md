# voicegen: ship-computer voice lines

Builds the robot announcer clips in `src/PolyGunner.Game/Audio/Voice/`
(22050 Hz, mono, 16-bit PCM WAV).

Pipeline:
1. `tts.ps1` makes plain source speech with Windows TTS (`Microsoft David Desktop`, rate -1).
   It needs **Windows PowerShell 5.1**, because System.Speech is .NET Framework only.
2. `voicegen.cs` is a .NET 10 file-based app with no dependencies and no csproj. It turns that speech into the robot voice:
   a 24-band channel vocoder driving a 104 Hz saw/pulse carrier (the pitch glides down at the end of the phrase), plus noise for sibilants
   and 20% of the original voice pitched down. After that come a metallic comb and ring-mod, tanh drive, a 9-bit crush with
   11 kHz sample-and-hold, and a short metallic room. Finally the clip is trimmed, faded and normalised to -1 dBFS.

## Regenerate

From the repo root, writing the intermediate files somewhere outside the repo:

```powershell
$tmp = "$env:TEMP\polygunner-voice"
powershell -ExecutionPolicy Bypass -File tools\voicegen\tts.ps1 -OutDir $tmp
dotnet run tools\voicegen\voicegen.cs -- $tmp src\PolyGunner.Game\Audio\Voice
```

The script prints per-file stats:
- duration, peak and RMS
- `harm%`: the share of energy on harmonics of the carrier (a spectrum with no harmonics there scores about 24%)
- `env r`: the correlation between the source and output band envelopes

To add a line, put it in the `$lines` table in `tts.ps1` and in the `names` array in `voicegen.cs`.
All the DSP settings are in the `Params` class.
