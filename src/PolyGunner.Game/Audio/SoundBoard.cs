using PolyGunner.Engine.Audio;
using PolyGunner.Game.Flight;

namespace PolyGunner.Game.Audio;

/// <summary>
/// Connects the game to an <see cref="AudioPlayer"/>: loads every preset, plays queued requests
/// (capping repeats of the same sound in one step so a hail of hits doesn't clip) and drives the engine hum.
/// </summary>
public sealed class SoundBoard
{
    private const int MaxRepeatsPerFlush = 2;
    private const float EngineVolume = 0.35f;

    private readonly AudioPlayer _player;
    private readonly Dictionary<Sfx, int> _ids = [];
    private readonly Dictionary<Sfx, int> _playedThisFlush = [];
    private readonly int _engineLoop;

    /// <summary>Renders and uploads all presets, then starts the engine loop.</summary>
    public SoundBoard(AudioPlayer player)
    {
        _player = player;

        foreach ((Sfx sound, SfxPreset preset) in GameSounds.Presets)
        {
            _ids[sound] = player.Load(preset);
        }

        _engineLoop = player.StartLoop(player.Load(GameSounds.EngineLoop), volume: 0f);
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

    /// <summary>Silences the engine (pause, scene exit).</summary>
    public void Silence() => _player.SetLoop(_engineLoop, 0f, 1f);
}
