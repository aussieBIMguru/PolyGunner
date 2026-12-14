// PolyGunner ship-computer voice processor (file-based .NET 10 app, no dependencies).
//
// Turns plain Windows TTS speech into a gritty 90s-arcade robot announcer:
//   channel vocoder (speech modulates a buzzy saw/pulse carrier at a fixed pitch)
//   + a little pitch-dropped dry voice for intelligibility
//   -> metallic comb + ring-mod -> soft-clip drive -> bit-crush / sample-and-hold
//   -> short metallic room -> trim, fade, normalise.
//
// Usage:  dotnet run voicegen.cs -- <srcDir> <outDir>
//   reads  <srcDir>/<name>.src.wav  (produced by tts.ps1)
//   writes <outDir>/<name>.wav      (22050 Hz, mono, 16-bit PCM)
// and prints per-file stats (duration, peak, RMS, harmonic-energy ratio, envelope tracking).

using System.Numerics;
using System.Text;

const int Fs = 22050;

string[] names = ["twin-lasers", "plasma-lasers", "critical-damage", "checkpoint", "boss-approaching"];

if (args.Length < 2)
{
    Console.Error.WriteLine("usage: dotnet run voicegen.cs -- <srcDir> <outDir>");
    return 1;
}
string srcDir = args[0], outDir = args[1];
Directory.CreateDirectory(outDir);

var p = new Params();
Console.WriteLine($"{"file",-22}{"dur s",7}{"peak dB",9}{"rms dB",8}{"harm%",7}{"src harm%",10}{"env r",7}{"env min",8}");
foreach (var name in names)
{
    var (raw, rate) = Wav.Read(Path.Combine(srcDir, name + ".src.wav"));
    var src = Dsp.Resample(raw, rate, Fs);
    src = Dsp.Trim(src, -45, (int)(0.05 * Fs), (int)(0.30 * Fs));
    if (p.TimeScale != 1.0) src = Dsp.Wsola(src, p.TimeScale);
    Dsp.Normalize(src, 0.9f);

    var wet = Voice.Process(src, p, out var carrierF0);
    var stats = Analysis.Run(src, wet, carrierF0);

    var final = Dsp.Trim(wet, -50, (int)(0.03 * Fs), (int)(0.15 * Fs));
    Dsp.Fade(final, (int)(0.004 * Fs), (int)(0.03 * Fs));
    Dsp.RemoveDc(final);
    Dsp.Normalize(final, MathF.Pow(10, -1f / 20f));

    var path = Path.Combine(outDir, name + ".wav");
    Wav.Write(path, final, Fs);
    var (pk, rms) = Analysis.Levels(final);
    Console.WriteLine($"{name,-22}{final.Length / (double)Fs,7:F3}{pk,9:F2}{rms,8:F2}{stats.HarmRatio * 100,7:F1}{stats.SrcHarmRatio * 100,10:F1}{stats.EnvCorr,7:F3}{stats.EnvCorrMin,8:F3}");
}
return 0;

/// <summary>All tunable parameters in one place.</summary>
sealed class Params
{
    public double TimeScale = 1.0;      // <1 shortens (WSOLA) if TTS is too slow
    public int Bands = 24;
    public double FMin = 100, FMax = 8000;
    public double EnvAttackMs = 2, EnvReleaseMs = 12;
    public double CarrierHz = 104;      // robot pitch
    public double GlideEnd = 0.88;      // pitch ratio reached at phrase end
    public double GlideStart = 0.70;    // fraction of phrase where glide begins
    public double PulseMix = 0.45, PulseDuty = 0.22;
    public double NoiseTop = 0.55;      // noise share in the top bands
    public double NoiseUnvoiced = 0.6;  // extra noise during sibilants
    public double DryMix = 0.20, DryPitch = 0.80;
    public double CombMs = 2.3, CombFb = 0.38, CombMix = 0.5;
    public double RingHz = 262, RingDepth = 0.22;
    public double Drive = 3.2;
    public int Bits = 9;
    public int Hold = 2;                // sample-and-hold factor (22050/2 = 11025 Hz)
    public double PostLpHz = 7500;
    public double[] RoomMs = [11.3, 17.9, 23.7, 31.1];
    public double RoomFb = 0.42, RoomWet = 0.20, RoomDamp = 0.35;
}

static class Voice
{
    const int Fs = 22050;

    public static float[] Process(float[] mod, Params p, out double f0)
    {
        int n = mod.Length;
        f0 = p.CarrierHz;
        var rng = new Random(1234);

        // ---- carrier: band-limited saw + pulse with end-of-phrase glide ----
        var saw = new float[n];
        var noise = new float[n];
        double ph = 0;
        int voicedEnd = Dsp.LastAbove(mod, -40);
        int glideFrom = (int)(voicedEnd * p.GlideStart);
        for (int i = 0; i < n; i++)
        {
            double r = 1.0;
            if (i > glideFrom)
            {
                double t = Math.Min(1.0, (i - glideFrom) / (double)Math.Max(1, voicedEnd - glideFrom));
                r = 1.0 + (p.GlideEnd - 1.0) * (t * t * (3 - 2 * t));
            }
            double dt = p.CarrierHz * r / Fs;
            double s = 2 * ph - 1 - PolyBlep(ph, dt);
            double ph2 = ph + 1 - p.PulseDuty; ph2 -= Math.Floor(ph2);
            double sawB = 2 * ph2 - 1 - PolyBlep(ph2, dt);
            double pulse = s - sawB; // difference of two saws = pulse
            saw[i] = (float)((1 - p.PulseMix) * s + p.PulseMix * pulse);
            noise[i] = (float)(rng.NextDouble() * 2 - 1);
            ph += dt; if (ph >= 1) ph -= 1;
        }

        // ---- filterbank ----
        var fc = new double[p.Bands];
        double ratio = Math.Pow(p.FMax / p.FMin, 1.0 / (p.Bands - 1));
        double q = 1.0 / (Math.Sqrt(ratio) - 1.0 / Math.Sqrt(ratio)) * 0.85;
        for (int b = 0; b < p.Bands; b++) fc[b] = p.FMin * Math.Pow(ratio, b);

        var modEnv = new float[p.Bands][];
        for (int b = 0; b < p.Bands; b++)
            modEnv[b] = Dsp.Envelope(Dsp.Bandpass(mod, fc[b], q), p.EnvAttackMs, p.EnvReleaseMs);

        // unvoiced (sibilance) detector: high-band vs low-band energy
        var unv = new float[n];
        for (int i = 0; i < n; i++)
        {
            double lo = 0, hi = 0;
            for (int b = 0; b < p.Bands; b++)
            {
                if (fc[b] < 1000) lo += modEnv[b][i];
                else if (fc[b] > 3000) hi += modEnv[b][i];
            }
            double x = hi / (lo + hi + 1e-6);
            unv[i] = (float)Math.Clamp((x - 0.35) / 0.4, 0, 1);
        }
        unv = Dsp.OnePole(unv, 8);

        var outp = new float[n];
        for (int b = 0; b < p.Bands; b++)
        {
            double topShare = Smooth((fc[b] - 2500) / 4000) * p.NoiseTop;
            double unvShare = fc[b] > 1500 ? p.NoiseUnvoiced : 0;
            var car = new float[n];
            for (int i = 0; i < n; i++)
            {
                double nm = Math.Min(0.9, topShare + unvShare * unv[i]);
                car[i] = (float)((1 - nm) * saw[i] + nm * noise[i] * 0.8);
            }
            var cb = Dsp.Bandpass(car, fc[b], q);
            // running-RMS normalise the carrier band so the output follows the speech envelope only
            var pw = new float[n];
            for (int i = 0; i < n; i++) pw[i] = cb[i] * cb[i];
            pw = Dsp.OnePole(pw, 30);
            double tilt = fc[b] > 1000 ? Math.Pow(fc[b] / 1000, 0.3) : 1.0; // presence lift
            for (int i = 0; i < n; i++)
                outp[i] += (float)(tilt * modEnv[b][i] * cb[i] / Math.Sqrt(pw[i] + 1e-7));
        }

        // ---- dry voice, pitched down, for intelligibility ----
        var dry = Dsp.PitchShift(mod, p.DryPitch, 0.045);
        float vr = Dsp.Rms(outp), dr = Dsp.Rms(dry);
        for (int i = 0; i < n; i++)
            outp[i] = (float)((1 - p.DryMix) * outp[i] / vr + p.DryMix * dry[i] / dr);

        // ---- metallic: feedback comb + ring mod ----
        int cd = (int)Math.Round(p.CombMs * Fs / 1000);
        var comb = new float[n];
        for (int i = 0; i < n; i++)
            comb[i] = outp[i] + (float)p.CombFb * (i >= cd ? comb[i - cd] : 0);
        for (int i = 0; i < n; i++)
        {
            double m = (1 - p.CombMix) * outp[i] + p.CombMix * comb[i];
            double ring = 1 - p.RingDepth + p.RingDepth * Math.Cos(2 * Math.PI * p.RingHz * i / Fs);
            outp[i] = (float)(m * ring);
        }

        // ---- drive ----
        Dsp.Normalize(outp, 1f);
        double tn = Math.Tanh(p.Drive);
        for (int i = 0; i < n; i++) outp[i] = (float)(Math.Tanh(p.Drive * outp[i]) / tn);

        // ---- bit-crush + sample-and-hold ----
        double levels = (1 << (p.Bits - 1)) - 1;
        float held = 0;
        for (int i = 0; i < n; i++)
        {
            if (i % p.Hold == 0) held = (float)(Math.Round(outp[i] * levels) / levels);
            outp[i] = held;
        }
        outp = Dsp.Lowpass(outp, p.PostLpHz, 0.707);

        // ---- short metallic room: parallel damped combs -> allpass ----
        var room = new float[n];
        foreach (var ms in p.RoomMs)
        {
            int d = (int)(ms * Fs / 1000);
            var buf = new float[n];
            float lp = 0;
            for (int i = 0; i < n; i++)
            {
                float fb = i >= d ? buf[i - d] : 0;
                lp = (float)((1 - p.RoomDamp) * fb + p.RoomDamp * lp);
                buf[i] = outp[i] + (float)p.RoomFb * lp;
                room[i] += buf[i] - outp[i];
            }
        }
        room = Dsp.Allpass(room, (int)(0.0047 * Fs), 0.5);
        float rw = (float)(p.RoomWet / p.RoomMs.Length * 2);
        for (int i = 0; i < n; i++) outp[i] += rw * room[i];

        outp = Dsp.Highpass(outp, 85, 0.707);
        return outp;
    }

    static double Smooth(double x) { x = Math.Clamp(x, 0, 1); return x * x * (3 - 2 * x); }

    static double PolyBlep(double t, double dt)
    {
        if (t < dt) { t /= dt; return t + t - t * t - 1; }
        if (t > 1 - dt) { t = (t - 1) / dt; return t * t + t + t + 1; }
        return 0;
    }
}

static class Dsp
{
    const int Fs = 22050;

    public static float[] Resample(float[] x, int from, int to)
    {
        if (from == to) return (float[])x.Clone();
        double step = (double)from / to, cut = Math.Min(1.0, (double)to / from);
        int n = (int)(x.Length / step), half = 16;
        var y = new float[n];
        for (int i = 0; i < n; i++)
        {
            double c = i * step; int ci = (int)c; double acc = 0;
            for (int k = ci - half; k <= ci + half; k++)
            {
                if (k < 0 || k >= x.Length) continue;
                double t = c - k, w = 0.5 + 0.5 * Math.Cos(Math.PI * t / (half + 1));
                double s = t == 0 ? 1 : Math.Sin(Math.PI * t * cut) / (Math.PI * t);
                acc += x[k] * s * w * (t == 0 ? cut : 1);
            }
            y[i] = (float)acc;
        }
        return y;
    }

    static float[] Biquad(float[] x, double b0, double b1, double b2, double a0, double a1, double a2)
    {
        b0 /= a0; b1 /= a0; b2 /= a0; a1 /= a0; a2 /= a0;
        var y = new float[x.Length];
        double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
        for (int i = 0; i < x.Length; i++)
        {
            double v = b0 * x[i] + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
            x2 = x1; x1 = x[i]; y2 = y1; y1 = v; y[i] = (float)v;
        }
        return y;
    }

    /// <summary>4th-order band-pass (two cascaded RBJ 0 dB-peak sections).</summary>
    public static float[] Bandpass(float[] x, double fc, double q)
    {
        double w = 2 * Math.PI * fc / Fs, a = Math.Sin(w) / (2 * q);
        var y = Biquad(x, a, 0, -a, 1 + a, -2 * Math.Cos(w), 1 - a);
        return Biquad(y, a, 0, -a, 1 + a, -2 * Math.Cos(w), 1 - a);
    }

    public static float[] Lowpass(float[] x, double fc, double q)
    {
        double w = 2 * Math.PI * fc / Fs, a = Math.Sin(w) / (2 * q), c = Math.Cos(w);
        return Biquad(x, (1 - c) / 2, 1 - c, (1 - c) / 2, 1 + a, -2 * c, 1 - a);
    }

    public static float[] Highpass(float[] x, double fc, double q)
    {
        double w = 2 * Math.PI * fc / Fs, a = Math.Sin(w) / (2 * q), c = Math.Cos(w);
        return Biquad(x, (1 + c) / 2, -(1 + c), (1 + c) / 2, 1 + a, -2 * c, 1 - a);
    }

    public static float[] Envelope(float[] x, double attMs, double relMs)
    {
        double ga = Math.Exp(-1.0 / (attMs * 0.001 * Fs)), gr = Math.Exp(-1.0 / (relMs * 0.001 * Fs));
        var y = new float[x.Length]; double e = 0;
        for (int i = 0; i < x.Length; i++)
        {
            double v = Math.Abs(x[i]);
            e = v > e ? ga * e + (1 - ga) * v : gr * e + (1 - gr) * v;
            y[i] = (float)e;
        }
        return y;
    }

    public static float[] OnePole(float[] x, double ms)
    {
        double g = Math.Exp(-1.0 / (ms * 0.001 * Fs)); double s = 0;
        var y = new float[x.Length];
        for (int i = 0; i < x.Length; i++) { s = g * s + (1 - g) * x[i]; y[i] = (float)s; }
        return y;
    }

    public static float[] Allpass(float[] x, int d, double g)
    {
        var y = new float[x.Length];
        for (int i = 0; i < x.Length; i++)
        {
            double xd = i >= d ? x[i - d] : 0, yd = i >= d ? y[i - d] : 0;
            y[i] = (float)(-g * x[i] + xd + g * yd);
        }
        return y;
    }

    /// <summary>Two-tap rotating-delay pitch shifter (crossfaded).</summary>
    public static float[] PitchShift(float[] x, double ratio, double winSec)
    {
        int n = x.Length; double win = winSec * Fs;
        var y = new float[n]; double d = 0, rate = 1 - ratio;
        for (int i = 0; i < n; i++)
        {
            double acc = 0;
            for (int tap = 0; tap < 2; tap++)
            {
                double dd = d + tap * win / 2; dd -= Math.Floor(dd / win) * win;
                double pos = i - dd; int ip = (int)Math.Floor(pos); double fr = pos - ip;
                double s = (ip >= 0 && ip < n ? x[ip] : 0) * (1 - fr) + (ip + 1 >= 0 && ip + 1 < n ? x[ip + 1] : 0) * fr;
                double wgt = Math.Sin(Math.PI * dd / win);
                acc += s * wgt * wgt;
            }
            y[i] = (float)acc;
            d += rate; if (d >= win) d -= win; if (d < 0) d += win;
        }
        return y;
    }

    /// <summary>Simple WSOLA time-scale (scale &lt; 1 = shorter), pitch preserved.</summary>
    public static float[] Wsola(float[] x, double scale)
    {
        int win = (int)(0.03 * Fs), hop = win / 2, tol = (int)(0.01 * Fs);
        int outLen = (int)(x.Length * scale) + win;
        var y = new float[outLen]; var wsum = new float[outLen];
        var w = new double[win]; for (int i = 0; i < win; i++) w[i] = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / win);
        int prev = 0;
        for (int o = 0; o + win < outLen; o += hop)
        {
            int target = (int)(o / scale), best = Math.Clamp(target, 0, Math.Max(0, x.Length - win - 1));
            if (o > 0)
            {
                double bestC = double.MinValue; int natural = prev + hop;
                for (int k = target - tol; k <= target + tol; k++)
                {
                    if (k < 0 || k + win >= x.Length || natural + win >= x.Length) continue;
                    double c = 0; for (int i = 0; i < win; i += 2) c += x[k + i] * x[natural + i];
                    if (c > bestC) { bestC = c; best = k; }
                }
            }
            if (best + win >= x.Length) break;
            for (int i = 0; i < win; i++) { y[o + i] += (float)(x[best + i] * w[i]); wsum[o + i] += (float)w[i]; }
            prev = best;
        }
        for (int i = 0; i < outLen; i++) if (wsum[i] > 1e-3) y[i] /= wsum[i];
        return y;
    }

    static float[] FrameDb(float[] x, int frame)
    {
        var db = new float[(x.Length + frame - 1) / frame];
        for (int f = 0; f < db.Length; f++)
        {
            double s = 0; int c = 0;
            for (int i = f * frame; i < Math.Min(x.Length, (f + 1) * frame); i++) { s += x[i] * x[i]; c++; }
            db[f] = (float)(10 * Math.Log10(s / Math.Max(1, c) + 1e-12));
        }
        return db;
    }

    public static int LastAbove(float[] x, double relDb)
    {
        int frame = (int)(0.01 * Fs); var db = FrameDb(x, frame); float mx = db.Max();
        for (int f = db.Length - 1; f >= 0; f--) if (db[f] > mx + relDb) return Math.Min(x.Length, (f + 1) * frame);
        return x.Length;
    }

    public static float[] Trim(float[] x, double relDb, int head, int tail)
    {
        int frame = (int)(0.01 * Fs); var db = FrameDb(x, frame); float mx = db.Max();
        int first = 0, last = db.Length - 1;
        while (first < db.Length && db[first] < mx + relDb) first++;
        while (last > 0 && db[last] < mx + relDb) last--;
        int s = Math.Max(0, first * frame - head), e = Math.Min(x.Length, (last + 1) * frame + tail);
        var y = new float[Math.Max(0, e - s) + Math.Max(0, head - first * frame)];
        Array.Copy(x, s, y, y.Length - (e - s), e - s);
        return y;
    }

    public static void Fade(float[] x, int fin, int fout)
    {
        for (int i = 0; i < Math.Min(fin, x.Length); i++) x[i] *= (float)Math.Sin(0.5 * Math.PI * i / fin);
        for (int i = 0; i < Math.Min(fout, x.Length); i++) x[x.Length - 1 - i] *= (float)Math.Sin(0.5 * Math.PI * i / fout);
    }

    public static void RemoveDc(float[] x) { float m = x.Average(); for (int i = 0; i < x.Length; i++) x[i] -= m; }

    public static void Normalize(float[] x, float peak)
    {
        float m = 0; foreach (var v in x) m = Math.Max(m, Math.Abs(v));
        if (m > 0) for (int i = 0; i < x.Length; i++) x[i] *= peak / m;
    }

    public static float Rms(float[] x) { double s = 0; foreach (var v in x) s += v * v; return (float)Math.Sqrt(s / x.Length + 1e-12); }
}

record struct Stats(double HarmRatio, double SrcHarmRatio, double EnvCorr, double EnvCorrMin);

static class Analysis
{
    const int Fs = 22050;

    public static (double peakDb, double rmsDb) Levels(float[] x)
    {
        float pk = 0; foreach (var v in x) pk = Math.Max(pk, Math.Abs(v));
        return (20 * Math.Log10(pk), 20 * Math.Log10(Dsp.Rms(x)));
    }

    public static Stats Run(float[] src, float[] wet, double f0)
    {
        int len = Math.Min(src.Length, wet.Length);
        int voicedEnd = Dsp.LastAbove(src, -40);
        return new Stats(Harm(wet, f0, (int)(voicedEnd * 0.65)), Harm(src, f0, (int)(voicedEnd * 0.65)), EnvCorr(src, wet, len, out var mn), mn);
    }

    /// <summary>Share of 80-5000 Hz energy lying within +/-12 Hz of a harmonic of f0, over loud frames
    /// before the glide. A spectrum with no harmonic structure at f0 would score ~24%.</summary>
    static double Harm(float[] x, double f0, int end)
    {
        const int N = 4096; double num = 0, den = 0;
        var frames = new List<(double e, double[] mag)>();
        for (int s = 0; s + N <= end; s += N / 4)
        {
            var buf = new Complex[N];
            for (int i = 0; i < N; i++) buf[i] = x[s + i] * (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / N));
            Fft(buf);
            var mag = new double[N / 2]; double e = 0;
            for (int k = 0; k < N / 2; k++) { mag[k] = buf[k].Magnitude * buf[k].Magnitude; e += mag[k]; }
            frames.Add((e, mag));
        }
        if (frames.Count == 0) return double.NaN;
        double emax = frames.Max(f => f.e);
        foreach (var (e, mag) in frames.Where(f => f.e > emax * 0.05))
            for (int k = 0; k < N / 2; k++)
            {
                double hz = k * (double)Fs / N; if (hz < 80 || hz > 5000) continue;
                double h = hz / f0, dist = Math.Abs(h - Math.Round(h)) * f0;
                den += mag[k]; if (dist <= 12) num += mag[k];
            }
        return num / den;
    }

    /// <summary>Mean Pearson correlation of 10 ms dB band envelopes (12 bands) between source and output.</summary>
    static double EnvCorr(float[] src, float[] wet, int len, out double min)
    {
        int frame = (int)(0.01 * Fs), bands = 12; double sum = 0; min = 1;
        for (int b = 0; b < bands; b++)
        {
            double fc = 150 * Math.Pow(6000 / 150.0, b / (double)(bands - 1));
            var a = BandDb(Dsp.Bandpass(src, fc, 3), len, frame);
            var c = BandDb(Dsp.Bandpass(wet, fc, 3), len, frame);
            double r = Pearson(a, c); sum += r; min = Math.Min(min, r);
        }
        return sum / bands;
    }

    static double[] BandDb(float[] x, int len, int frame)
    {
        var d = new double[len / frame];
        for (int f = 0; f < d.Length; f++)
        {
            double s = 0; for (int i = f * frame; i < (f + 1) * frame; i++) s += x[i] * x[i];
            d[f] = 10 * Math.Log10(s / frame + 1e-12);
        }
        double mx = d.Max(); for (int f = 0; f < d.Length; f++) d[f] = Math.Max(d[f], mx - 50); // ignore noise floor
        return d;
    }

    static double Pearson(double[] a, double[] b)
    {
        double ma = a.Average(), mb = b.Average(), sab = 0, saa = 0, sbb = 0;
        for (int i = 0; i < a.Length; i++) { sab += (a[i] - ma) * (b[i] - mb); saa += (a[i] - ma) * (a[i] - ma); sbb += (b[i] - mb) * (b[i] - mb); }
        return sab / Math.Sqrt(saa * sbb + 1e-12);
    }

    static void Fft(Complex[] a)
    {
        int n = a.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1; for (; (j & bit) != 0; bit >>= 1) j ^= bit; j ^= bit;
            if (i < j) (a[i], a[j]) = (a[j], a[i]);
        }
        for (int len = 2; len <= n; len <<= 1)
        {
            var wl = Complex.FromPolarCoordinates(1, -2 * Math.PI / len);
            for (int i = 0; i < n; i += len)
            {
                Complex w = 1;
                for (int j = 0; j < len / 2; j++) { var u = a[i + j]; var v = a[i + j + len / 2] * w; a[i + j] = u + v; a[i + j + len / 2] = u - v; w *= wl; }
            }
        }
    }
}

static class Wav
{
    public static (float[] data, int rate) Read(string path)
    {
        var bytes = File.ReadAllBytes(path);
        if (Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF" || Encoding.ASCII.GetString(bytes, 8, 4) != "WAVE") throw new InvalidDataException(path);
        int pos = 12, rate = 0, ch = 1, bits = 16;
        while (pos + 8 <= bytes.Length)
        {
            string id = Encoding.ASCII.GetString(bytes, pos, 4); int size = BitConverter.ToInt32(bytes, pos + 4);
            if (id == "fmt ") { ch = BitConverter.ToInt16(bytes, pos + 10); rate = BitConverter.ToInt32(bytes, pos + 12); bits = BitConverter.ToInt16(bytes, pos + 22); }
            else if (id == "data")
            {
                if (bits != 16) throw new NotSupportedException("16-bit PCM only");
                size = Math.Min(size, bytes.Length - pos - 8);
                int frames = size / (2 * ch); var d = new float[frames];
                for (int i = 0; i < frames; i++)
                {
                    double s = 0; for (int c = 0; c < ch; c++) s += BitConverter.ToInt16(bytes, pos + 8 + 2 * (i * ch + c));
                    d[i] = (float)(s / ch / 32768.0);
                }
                return (d, rate);
            }
            pos += 8 + size + (size & 1);
        }
        throw new InvalidDataException("no data chunk: " + path);
    }

    public static void Write(string path, float[] x, int rate)
    {
        using var w = new BinaryWriter(File.Create(path));
        int dataLen = x.Length * 2;
        w.Write("RIFF"u8); w.Write(36 + dataLen); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(dataLen);
        foreach (var v in x) w.Write((short)Math.Clamp(Math.Round(v * 32767.0), -32768, 32767));
    }
}
