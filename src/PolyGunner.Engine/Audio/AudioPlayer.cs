using Silk.NET.OpenAL;

namespace PolyGunner.Engine.Audio;

/// <summary>
/// Plays synthesised sounds through OpenAL Soft: one buffer per loaded sound, a pool of one-shot voices
/// (the oldest is stolen when all are busy) and a few dedicated looping voices.
/// </summary>
/// <remarks>
/// Never throws during play: if no audio device can be opened, <see cref="IsAvailable"/> is false and
/// every call does nothing, so the game still runs silently.
/// </remarks>
public sealed unsafe class AudioPlayer : IDisposable
{
    private const int OneShotVoices = 24;

    private readonly ALContext? _alc;
    private readonly AL? _al;
    private readonly Device* _device;
    private readonly Context* _context;

    private readonly List<uint> _buffers = [];
    private readonly uint[] _voices = new uint[OneShotVoices];
    private readonly List<uint> _loops = [];
    private int _nextVoice;
    private bool _disposed;

    private AudioPlayer(ALContext alc, AL al, Device* device, Context* context)
    {
        _alc = alc;
        _al = al;
        _device = device;
        _context = context;

        for (int i = 0; i < _voices.Length; i++)
        {
            _voices[i] = al.GenSource();
        }
    }

    private AudioPlayer()
    {
    }

    /// <summary>True when a device is open and sounds will be heard.</summary>
    public bool IsAvailable => _al is not null;

    /// <summary>Opens the default output device, or returns a silent player if that fails.</summary>
    public static AudioPlayer Create()
    {
        try
        {
            ALContext alc = ALContext.GetApi(soft: true);
            AL al = AL.GetApi(soft: true);

            Device* device = alc.OpenDevice(string.Empty);
            if (device == null)
            {
                Console.WriteLine("Audio: no output device, running silent.");
                return new AudioPlayer();
            }

            Context* context = alc.CreateContext(device, null);
            if (context == null || !alc.MakeContextCurrent(context))
            {
                alc.CloseDevice(device);
                Console.WriteLine("Audio: could not create a context, running silent.");
                return new AudioPlayer();
            }

            return new AudioPlayer(alc, al, device, context);
        }
        catch (Exception ex)
        {
            // Missing native library, driver trouble: audio is optional.
            Console.WriteLine($"Audio unavailable ({ex.GetType().Name}: {ex.Message}), running silent.");
            return new AudioPlayer();
        }
    }

    /// <summary>Overall volume (0..1).</summary>
    public float MasterVolume
    {
        get => _masterVolume;
        set
        {
            _masterVolume = Math.Clamp(value, 0f, 1f);
            _al?.SetListenerProperty(ListenerFloat.Gain, _masterVolume);
        }
    }

    private float _masterVolume = 1f;

    /// <summary>Renders <paramref name="preset"/> and uploads it. Returns a sound id for <see cref="Play"/>.</summary>
    public int Load(SfxPreset preset)
    {
        if (_al is null)
        {
            _buffers.Add(0);
            return _buffers.Count - 1;
        }

        short[] samples = Synth.Render(preset);
        uint buffer = _al.GenBuffer();
        _al.BufferData(buffer, BufferFormat.Mono16, samples, Synth.DefaultSampleRate);
        _buffers.Add(buffer);
        return _buffers.Count - 1;
    }

    /// <summary>Uploads ready-made mono 16-bit samples (a recorded clip) and returns its id.</summary>
    public int Load(short[] samples, int sampleRate)
    {
        if (_al is null || samples.Length == 0)
        {
            _buffers.Add(0);
            return _buffers.Count - 1;
        }

        uint buffer = _al.GenBuffer();
        _al.BufferData(buffer, BufferFormat.Mono16, samples, sampleRate);
        _buffers.Add(buffer);
        return _buffers.Count - 1;
    }

    /// <summary>Plays a loaded sound once.</summary>
    /// <param name="sound">Id from <see cref="Load(SfxPreset)"/> or <see cref="Load(short[], int)"/>.</param>
    /// <param name="volume">Gain (0..1).</param>
    /// <param name="pitch">Playback rate (1 = as rendered).</param>
    public void Play(int sound, float volume = 1f, float pitch = 1f)
    {
        if (_al is null || (uint)sound >= (uint)_buffers.Count)
        {
            return;
        }

        uint voice = TakeVoice();
        _al.SourceStop(voice);
        _al.SetSourceProperty(voice, SourceInteger.Buffer, (int)_buffers[sound]);
        _al.SetSourceProperty(voice, SourceFloat.Gain, Math.Clamp(volume, 0f, 1f));
        _al.SetSourceProperty(voice, SourceFloat.Pitch, Math.Clamp(pitch, 0.25f, 4f));
        _al.SourcePlay(voice);
    }

    /// <summary>Starts a looping voice playing <paramref name="sound"/>. Returns a loop id for <see cref="SetLoop"/>.</summary>
    public int StartLoop(int sound, float volume = 1f, float pitch = 1f)
    {
        if (_al is null || (uint)sound >= (uint)_buffers.Count)
        {
            return -1;
        }

        uint source = _al.GenSource();
        _al.SetSourceProperty(source, SourceInteger.Buffer, (int)_buffers[sound]);
        _al.SetSourceProperty(source, SourceBoolean.Looping, true);
        _loops.Add(source);

        int loop = _loops.Count - 1;
        SetLoop(loop, volume, pitch);
        _al.SourcePlay(source);
        return loop;
    }

    /// <summary>Adjusts a running loop. Volume 0 keeps it running silently.</summary>
    public void SetLoop(int loop, float volume, float pitch)
    {
        if (_al is null || (uint)loop >= (uint)_loops.Count)
        {
            return;
        }

        uint source = _loops[loop];
        _al.SetSourceProperty(source, SourceFloat.Gain, Math.Clamp(volume, 0f, 1f));
        _al.SetSourceProperty(source, SourceFloat.Pitch, Math.Clamp(pitch, 0.25f, 4f));
    }

    /// <summary>Switches a loop to another loaded sound and plays it from the start (changing the music track).</summary>
    public void SetLoopSound(int loop, int sound)
    {
        if (_al is null || (uint)loop >= (uint)_loops.Count || (uint)sound >= (uint)_buffers.Count)
        {
            return;
        }

        uint source = _loops[loop];
        _al.SourceStop(source);
        _al.SetSourceProperty(source, SourceInteger.Buffer, (int)_buffers[sound]);
        _al.SourcePlay(source);
    }

    /// <summary>Plays a loop again from its start (music on a level restart).</summary>
    public void RestartLoop(int loop)
    {
        if (_al is null || (uint)loop >= (uint)_loops.Count)
        {
            return;
        }

        uint source = _loops[loop];
        _al.SourceStop(source);
        _al.SourcePlay(source);
    }

    /// <summary>Finds an idle one-shot voice, or steals the next in rotation (roughly the oldest).</summary>
    private uint TakeVoice()
    {
        for (int i = 0; i < _voices.Length; i++)
        {
            int index = (_nextVoice + i) % _voices.Length;
            _al!.GetSourceProperty(_voices[index], GetSourceInteger.SourceState, out int state);
            if (state != (int)SourceState.Playing)
            {
                _nextVoice = (index + 1) % _voices.Length;
                return _voices[index];
            }
        }

        uint stolen = _voices[_nextVoice];
        _nextVoice = (_nextVoice + 1) % _voices.Length;
        return stolen;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_al is null || _alc is null)
        {
            return;
        }

        foreach (uint source in _voices.Concat(_loops))
        {
            _al.SourceStop(source);
            _al.DeleteSource(source);
        }

        foreach (uint buffer in _buffers.Where(b => b != 0))
        {
            _al.DeleteBuffer(buffer);
        }

        _alc.MakeContextCurrent(null);
        _alc.DestroyContext(_context);
        _alc.CloseDevice(_device);
        _al.Dispose();
        _alc.Dispose();
    }
}
