using PolyGunner.Engine.Audio;
using PolyGunner.Game.Flight;

namespace PolyGunner.Game.Audio;

/// <summary>
/// Connects the game to an <see cref="AudioPlayer"/>: loads every preset, plays queued requests
/// (capping repeats of the same sound in one step so a hail of hits doesn't clip), drives the engine hum
/// and plays the music.
/// </summary>
public sealed class SoundBoard
{
    private const int MaxRepeatsPerFlush = 2;
    private const float EngineVolume = 0.35f;

    /// <summary>Music level while flying.</summary>
    private const float MusicVolume = 0.42f;

    /// <summary>Music level while the ship is going down (ducked under the crash).</summary>
    private const float MusicDuckedVolume = 0.18f;

    private const float MusicFadeInSeconds = 2.5f;
    private const float MusicVolumeResponse = 3f;

    private readonly AudioPlayer _player;
    private readonly Dictionary<Sfx, int> _ids = [];
    private readonly Dictionary<Sfx, int> _playedThisFlush = [];
    private readonly int _engineLoop;
    private readonly int _musicLoop;
    private float _musicFade;
    private float _musicVolume;

    /// <summary>Renders and uploads all presets, then starts the engine loop and (silently) the music.</summary>
    public SoundBoard(AudioPlayer player)
    {
        _player = player;

        foreach ((Sfx sound, SfxPreset preset) in GameSounds.Presets)
        {
            _ids[sound] = player.Load(preset);
        }

        _engineLoop = player.StartLoop(player.Load(GameSounds.EngineLoop), volume: 0f);
        _musicLoop = player.StartLoop(player.Load(MusicTracks.ActionTheme), volume: 0f);
    }

    /// <summary>When true the music is silent (the rest of the sound carries on).</summary>
    public bool MusicMuted { get; set; }

    /// <summary>Plays and clears everything in <paramref name="queue"/>.</summary>
    public void Flush(SoundQueue queue)
    {
        _playedThisFlush.Clear();

        foreach (SoundRequest request in queue.Requests)
        {
            int played = _playedThisFlush.GetValueOrDefault(request.Sound);
            if (played >= MaxRepeatsPerFlush || !_ids.TryGetValue(request.Sound, out int id))
            {
                continue;
            }

            _playedThisFlush[request.Sound] = played + 1;
            _player.Play(id, request.Volume, request.Pitch);
        }

        queue.Clear();
    }

    /// <summary>Bends the engine hum with the ship's speed (a little louder on boost).</summary>
    public void UpdateEngine(PlayerShip ship)
    {
        float ratio = ship.Speed / ship.Tuning.CruiseSpeed;
        float pitch = MathF.Sqrt(MathF.Max(ratio, 0.1f));
        float volume = ship.State switch
        {
            ShipState.Wrecked => 0f,
            _ when ship.BoostMode == BoostMode.Boost => EngineVolume * 1.3f,
            _ => EngineVolume,
        };
        _player.SetLoop(_engineLoop, volume, pitch);
    }

    /// <summary>Starts the music from the top, fading in (level start, restart).</summary>
    public void StartMusic()
    {
        _musicFade = 0f;
        _musicVolume = 0f;
        _player.SetLoop(_musicLoop, 0f, 1f);
        _player.RestartLoop(_musicLoop);
    }

    /// <summary>Fades the music in after a start, and ducks it while the ship is crashing or wrecked.</summary>
    public void UpdateMusic(float deltaSeconds, PlayerShip ship)
    {
        _musicFade = MathF.Min(1f, _musicFade + (deltaSeconds / MusicFadeInSeconds));

        float target = MusicMuted ? 0f : (ship.IsFlying ? MusicVolume : MusicDuckedVolume) * _musicFade;
        _musicVolume += (target - _musicVolume) * (1f - MathF.Exp(-MusicVolumeResponse * deltaSeconds));
        _player.SetLoop(_musicLoop, _musicVolume, 1f);
    }

    /// <summary>Silences the engine and music (pause, scene exit).</summary>
    public void Silence()
    {
        _player.SetLoop(_engineLoop, 0f, 1f);
        _player.SetLoop(_musicLoop, 0f, 1f);
    }
}
