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
            // The ship computer speaks with its recorded voice when the clip is there, else the synth chirp stands in.
            _ids[sound] = GameSounds.VoiceClips.TryGetValue(sound, out string? clipName) && VoiceClips.Load(clipName) is { } clip
                ? player.Load(clip.Samples, clip.SampleRate)
                : player.Load(preset);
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

    /// <summary>How long the current track takes to fade in.</summary>
    private float _fadeInSeconds = MusicFadeInSeconds;

    /// <summary>A track waiting for the current one to fade out (<see cref="SwitchMusic"/>), or null.</summary>
    private string? _pendingTrack;

    /// <summary>How long the pending switch fades out the old track and fades in the new one.</summary>
    private float _switchSeconds;

    /// <summary>
    /// Puts <paramref name="trackId"/> on the music loop, rendering it the first time (a second or so). Restarts it from
    /// the top with a fade-in if it changed, or if <paramref name="restart"/>; "none" or an unknown id is silence.
    /// </summary>
    public void SelectTrack(string? trackId, bool restart = false)
    {
        _pendingTrack = null;
        _fadeInSeconds = MusicFadeInSeconds;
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

    /// <summary>
    /// Switches the music mid-level (a boss arrives): the current track fades out over <paramref name="fadeSeconds"/>,
    /// then <paramref name="trackId"/> starts from the top and fades in over the same time, instead of the slow
    /// level-start fade. If the music is already silent the new track starts at once. Does nothing if
    /// <paramref name="trackId"/> is already playing (or already pending); "none" or an unknown id fades to silence.
    /// The fade runs in <see cref="UpdateMusic"/> / <see cref="UpdateCalmMusic"/>.
    /// </summary>
    public void SwitchMusic(string? trackId, float fadeSeconds = 0.5f)
    {
        string id = MusicTracks.Find(trackId)?.Id ?? MusicTracks.None;
        bool playing = !_trackSilent && string.Equals(id, _track, StringComparison.OrdinalIgnoreCase);
        if ((playing && _pendingTrack is null) || string.Equals(id, _pendingTrack, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        float seconds = MathF.Max(0.05f, fadeSeconds);
        if (_trackSilent || MusicMuted || _musicVolume < 0.01f)
        {
            StartSwitched(id, seconds);
            return;
        }

        _pendingTrack = id;
        _switchSeconds = seconds;
    }

    /// <summary>
    /// Renders and uploads <paramref name="trackId"/> without playing it, so a later <see cref="SwitchMusic"/> doesn't
    /// stall the frame (rendering takes a second or so). Call at level load for the level's boss theme. Unknown ids and
    /// "none" are ignored.
    /// </summary>
    public void PreloadTrack(string? trackId)
    {
        if (MusicTracks.Find(trackId) is not { } track || _trackSounds.ContainsKey(track.Id))
        {
            return;
        }

        _trackSounds[track.Id] = _player.Load(MusicTracks.Preset(track.Id)!);
    }

    /// <summary>Fades the music in and holds it at the normal level (the map, briefings and editor previews).</summary>
    public void UpdateCalmMusic(float deltaSeconds) => StepMusic(deltaSeconds, MusicVolume);

    /// <summary>Starts <paramref name="id"/> from the top with a fade-in of <paramref name="fadeSeconds"/>.</summary>
    private void StartSwitched(string id, float fadeSeconds)
    {
        SelectTrack(id, restart: true);
        _fadeInSeconds = fadeSeconds;
    }

    /// <summary>Moves the music level toward <paramref name="level"/> (fading in, or out for a pending switch).</summary>
    private void StepMusic(float deltaSeconds, float level)
    {
        if (_pendingTrack is not null)
        {
            // Fade the old track out linearly, then hand over to the new one.
            _musicVolume = MathF.Max(0f, _musicVolume - (MusicVolume * deltaSeconds / _switchSeconds));
            _player.SetLoop(_musicLoop, _musicVolume, 1f);
            if (_musicVolume <= 0f)
            {
                StartSwitched(_pendingTrack, _switchSeconds);
            }

            return;
        }

        _musicFade = MathF.Min(1f, _musicFade + (deltaSeconds / _fadeInSeconds));
        float target = MusicMuted || _trackSilent ? 0f : level * _musicFade;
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
    public void UpdateMusic(float deltaSeconds, PlayerShip ship) =>
        StepMusic(deltaSeconds, ship.IsFlying ? MusicVolume : MusicDuckedVolume);

    /// <summary>Silences the engine and music (pause, scene exit).</summary>
    public void Silence()
    {
        _player.SetLoop(_engineLoop, 0f, 1f);
        _player.SetLoop(_musicLoop, 0f, 1f);
    }
}
