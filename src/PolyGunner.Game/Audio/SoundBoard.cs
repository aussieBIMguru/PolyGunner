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
        int action = player.Load(MusicTracks.ActionTheme);
        _trackSounds[MusicTracks.Action] = action;
        _musicLoop = player.StartLoop(action, volume: 0f);
        _track = MusicTracks.Action;
    }

    /// <summary>When true the music is silent (the rest of the sound carries on).</summary>
    public bool MusicMuted { get; set; }

    /// <summary>The track loaded on the music loop ("none" when silent by choice).</summary>
    public string Track => _track;

    private readonly Dictionary<string, int> _trackSounds = new(StringComparer.OrdinalIgnoreCase);
    private string _track;
    private bool _trackSilent;

    /// <summary>
    /// Puts <paramref name="trackId"/> on the music loop, rendering it the first time (a second or so). Restarts it from
    /// the top with a fade-in if it changed, or if <paramref name="restart"/>; "none" or an unknown id is silence.
    /// </summary>
    public void SelectTrack(string? trackId, bool restart = false)
    {
        SfxPreset? preset = MusicTracks.Preset(trackId);
        if (preset is null)
        {
            _trackSilent = true;
            _track = MusicTracks.None;
            return;
        }

        string id = MusicTracks.Find(trackId)!.Id;
        bool changed = _trackSilent || !string.Equals(id, _track, StringComparison.OrdinalIgnoreCase);
        _trackSilent = false;
        if (!changed && !restart)
        {
            return;
        }

        if (!_trackSounds.TryGetValue(id, out int sound))
        {
            sound = _player.Load(preset);
            _trackSounds[id] = sound;
        }

        _musicFade = 0f;
        _musicVolume = 0f;
        _player.SetLoop(_musicLoop, 0f, 1f);
        if (string.Equals(id, _track, StringComparison.OrdinalIgnoreCase))
        {
            _player.RestartLoop(_musicLoop);
        }
        else
        {
            _player.SetLoopSound(_musicLoop, sound);
        }

        _track = id;
    }

    /// <summary>Fades the music in and holds it at the normal level (the map, briefings and editor previews).</summary>
    public void UpdateCalmMusic(float deltaSeconds)
    {
        _musicFade = MathF.Min(1f, _musicFade + (deltaSeconds / MusicFadeInSeconds));
        float target = MusicMuted || _trackSilent ? 0f : MusicVolume * _musicFade;
        _musicVolume += (target - _musicVolume) * (1f - MathF.Exp(-MusicVolumeResponse * deltaSeconds));
        _player.SetLoop(_musicLoop, _musicVolume, 1f);
    }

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

    /// <summary>Starts a level's track from the top, fading in (level start, restart).</summary>
    public void StartMusic(string? trackId = MusicTracks.Action) => SelectTrack(trackId, restart: true);

    /// <summary>Fades the music in after a start, and ducks it while the ship is crashing or wrecked.</summary>
    public void UpdateMusic(float deltaSeconds, PlayerShip ship)
    {
        _musicFade = MathF.Min(1f, _musicFade + (deltaSeconds / MusicFadeInSeconds));

        float target = MusicMuted || _trackSilent ? 0f : (ship.IsFlying ? MusicVolume : MusicDuckedVolume) * _musicFade;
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
