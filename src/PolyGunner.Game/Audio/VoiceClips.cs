using System.Reflection;

namespace PolyGunner.Game.Audio;

/// <summary>A decoded mono 16-bit clip.</summary>
/// <param name="Samples">The samples.</param>
/// <param name="SampleRate">Samples per second.</param>
public sealed record PcmClip(short[] Samples, int SampleRate)
{
    /// <summary>Length in seconds.</summary>
    public float Seconds => Samples.Length / (float)Math.Max(1, SampleRate);
}

/// <summary>
/// The ship computer's voice lines: WAV clips embedded in the game assembly (made by <c>tools/voicegen</c>), read into
/// samples. A missing or unreadable clip is simply absent; the sound falls back to its synth chirp.
/// </summary>
public static class VoiceClips
{
    /// <summary>Reads the embedded clip <paramref name="name"/> ("checkpoint"), or null if it's missing or not a WAV we can read.</summary>
    public static PcmClip? Load(string name)
    {
        try
        {
            using Stream? stream = typeof(VoiceClips).Assembly.GetManifestResourceStream($"Voice.{name}.wav");
            if (stream is null)
            {
                return null;
            }

            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            return ReadWav(memory.ToArray());
        }
        catch (IOException)
        {
            return null;
        }
    }

    /// <summary>
    /// Decodes a PCM WAV (8- or 16-bit, mono or stereo, which is mixed down) to mono 16-bit, or null if it isn't one.
    /// </summary>
    public static PcmClip? ReadWav(byte[] data)
    {
        if (data.Length < 44 || !Tag(data, 0, "RIFF") || !Tag(data, 8, "WAVE"))
        {
            return null;
        }

        int channels = 0, rate = 0, bits = 0;
        int offset = 12;
        while (offset + 8 <= data.Length)
        {
            int size = BitConverter.ToInt32(data, offset + 4);
            int body = offset + 8;
            if (size < 0 || body + size > data.Length)
            {
                size = data.Length - body;
            }

            if (Tag(data, offset, "fmt ") && size >= 16)
            {
                if (BitConverter.ToInt16(data, body) != 1)
                {
                    return null; // not plain PCM
                }

                channels = BitConverter.ToInt16(data, body + 2);
                rate = BitConverter.ToInt32(data, body + 4);
                bits = BitConverter.ToInt16(data, body + 14);
            }
            else if (Tag(data, offset, "data") && channels > 0 && rate > 0 && bits is 8 or 16)
            {
                int bytesPerSample = bits / 8;
                int frames = size / (bytesPerSample * channels);
                var samples = new short[frames];
                for (int f = 0; f < frames; f++)
                {
                    int sum = 0;
                    for (int c = 0; c < channels; c++)
                    {
                        int at = body + (((f * channels) + c) * bytesPerSample);
                        sum += bits == 16 ? BitConverter.ToInt16(data, at) : (data[at] - 128) << 8;
                    }

                    samples[f] = (short)(sum / channels);
                }

                return new PcmClip(samples, rate);
            }

            offset = body + size + (size & 1);
        }

        return null;
    }

    private static bool Tag(byte[] data, int offset, string tag) =>
        offset + 4 <= data.Length && data[offset] == tag[0] && data[offset + 1] == tag[1] && data[offset + 2] == tag[2] && data[offset + 3] == tag[3];
}
