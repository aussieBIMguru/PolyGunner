using PolyGunner.Engine.Audio;

namespace PolyGunner.Game.Audio;

/// <summary>
/// The synth presets for every <see cref="Sfx"/>, plus the engine hum loop. All tweakable in code;
/// render one with <see cref="Synth.Render"/> to check it in a test.
/// </summary>
public static class GameSounds
{
    /// <summary>Preset for each sound effect.</summary>
    public static IReadOnlyDictionary<Sfx, SfxPreset> Presets { get; } = new Dictionary<Sfx, SfxPreset>
    {
        // ---- Player weapons ----------------------------------------------------------------
        [Sfx.LaserSingle] = new("laser-single",
        [
            new SynthVoice { Wave = Waveform.Square, Frequency = 1500f, Sweep = 0.3f, Duty = 0.25f, Decay = 0.05f, Sustain = 0.35f, Hold = 0.02f, Release = 0.05f, Volume = 0.55f, Lowpass = 5000f },
            new SynthVoice { Wave = Waveform.Noise, Frequency = 7000f, Decay = 0.02f, Sustain = 0f, Hold = 0f, Release = 0.01f, Volume = 0.25f },
        ]) { Volume = 0.75f },

        [Sfx.LaserTwin] = new("laser-twin",
        [
            new SynthVoice { Wave = Waveform.Square, Frequency = 1300f, Sweep = 0.3f, Duty = 0.25f, Decay = 0.06f, Sustain = 0.35f, Hold = 0.02f, Release = 0.06f, Volume = 0.45f, Lowpass = 5000f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 1950f, Sweep = 0.3f, Duty = 0.125f, Decay = 0.06f, Sustain = 0.3f, Hold = 0.02f, Release = 0.06f, Volume = 0.3f, Lowpass = 5000f },
            new SynthVoice { Wave = Waveform.Noise, Frequency = 7000f, Decay = 0.025f, Sustain = 0f, Hold = 0f, Release = 0.01f, Volume = 0.25f },
        ]) { Volume = 0.72f },

        [Sfx.LaserPlasma] = new("laser-plasma",
        [
            new SynthVoice { Wave = Waveform.Saw, Frequency = 950f, Sweep = 0.22f, Decay = 0.08f, Sustain = 0.4f, Hold = 0.04f, Release = 0.08f, Volume = 0.45f, Lowpass = 4000f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 1900f, Sweep = 0.25f, Duty = 0.125f, Decay = 0.07f, Sustain = 0.3f, Hold = 0.03f, Release = 0.07f, Volume = 0.3f, Lowpass = 5000f },
            new SynthVoice { Wave = Waveform.Sine, Frequency = 200f, Sweep = 0.4f, Decay = 0.08f, Sustain = 0f, Hold = 0f, Release = 0.02f, Volume = 0.7f },
        ]) { Volume = 0.78f },

        [Sfx.ChargeUp] = new("charge-up",
        [
            new SynthVoice { Wave = Waveform.Triangle, Frequency = 180f, Sweep = 4.5f, Attack = 0.05f, Decay = 0f, Sustain = 1f, Hold = 0.8f, Release = 0.05f, VibratoRate = 18f, VibratoDepth = 0.03f, Volume = 0.6f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 360f, Sweep = 4.5f, Duty = 0.125f, Attack = 0.05f, Decay = 0f, Sustain = 1f, Hold = 0.8f, Release = 0.05f, Volume = 0.2f, Lowpass = 2500f },
        ]) { Volume = 0.4f },

        [Sfx.ChargeReady] = new("charge-ready",
        [
            new SynthVoice { Wave = Waveform.Square, Frequency = 1760f, Duty = 0.25f, Decay = 0.03f, Sustain = 0.5f, Hold = 0.03f, Release = 0.04f, Volume = 0.4f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 2637f, Duty = 0.25f, Delay = 0.07f, Decay = 0.03f, Sustain = 0.5f, Hold = 0.05f, Release = 0.08f, Volume = 0.4f },
        ]) { Volume = 0.4f },

        [Sfx.ChargeShot] = new("charge-shot",
        [
            new SynthVoice { Wave = Waveform.Saw, Frequency = 700f, Sweep = 0.15f, Decay = 0.15f, Sustain = 0.5f, Hold = 0.1f, Release = 0.2f, Volume = 0.5f, Lowpass = 3500f },
            new SynthVoice { Wave = Waveform.Noise, Frequency = 4000f, Sweep = 0.3f, Decay = 0.2f, Sustain = 0.3f, Hold = 0.05f, Release = 0.2f, Volume = 0.4f, Lowpass = 4000f },
            new SynthVoice { Wave = Waveform.Sine, Frequency = 120f, Sweep = 0.4f, Decay = 0.2f, Sustain = 0f, Hold = 0f, Release = 0.05f, Volume = 0.8f },
        ]) { Volume = 0.6f },

        // ---- Enemies ---------------------------------------------------------------------
        [Sfx.EnemyShot] = new("enemy-shot",
        [
            new SynthVoice { Wave = Waveform.Square, Frequency = 420f, Sweep = 1.8f, Duty = 0.5f, Decay = 0.05f, Sustain = 0.5f, Hold = 0.05f, Release = 0.08f, Volume = 0.45f, Lowpass = 2500f, VibratoRate = 30f, VibratoDepth = 0.05f },
        ]) { Volume = 0.4f },

        [Sfx.EnemyHit] = new("enemy-hit",
        [
            new SynthVoice { Wave = Waveform.Square, Frequency = 260f, Sweep = 0.5f, Duty = 0.5f, Decay = 0.04f, Sustain = 0.2f, Hold = 0f, Release = 0.03f, Volume = 0.5f },
            new SynthVoice { Wave = Waveform.Noise, Frequency = 5000f, Decay = 0.03f, Sustain = 0f, Hold = 0f, Release = 0.01f, Volume = 0.4f },
        ]) { Volume = 0.35f, BitDepth = 8 },

        [Sfx.ExplosionSmall] = new("explosion-small",
        [
            new SynthVoice { Wave = Waveform.Noise, Frequency = 3200f, Sweep = 0.15f, Decay = 0.12f, Sustain = 0.4f, Hold = 0.05f, Release = 0.2f, Volume = 0.9f, Lowpass = 2800f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 130f, Sweep = 0.35f, Decay = 0.1f, Sustain = 0.3f, Hold = 0f, Release = 0.1f, Volume = 0.35f, Lowpass = 900f },
        ]) { Volume = 0.55f, BitDepth = 8 },

        [Sfx.ExplosionLarge] = new("explosion-large",
        [
            new SynthVoice { Wave = Waveform.Noise, Frequency = 2200f, Sweep = 0.1f, Decay = 0.3f, Sustain = 0.5f, Hold = 0.15f, Release = 0.45f, Volume = 1f, Lowpass = 1800f },
            new SynthVoice { Wave = Waveform.Sine, Frequency = 75f, Sweep = 0.45f, Decay = 0.4f, Sustain = 0.2f, Hold = 0f, Release = 0.2f, Volume = 0.9f },
            new SynthVoice { Wave = Waveform.Noise, Frequency = 7000f, Delay = 0.12f, Decay = 0.25f, Sustain = 0f, Hold = 0f, Release = 0.1f, Volume = 0.3f },
        ]) { Volume = 0.7f, BitDepth = 8 },

        // ---- Player damage ------------------------------------------------------------------
        [Sfx.PlayerHit] = new("player-hit",
        [
            new SynthVoice { Wave = Waveform.Square, Frequency = 200f, Sweep = 0.45f, Duty = 0.5f, Decay = 0.1f, Sustain = 0.5f, Hold = 0.05f, Release = 0.12f, Volume = 0.6f, Lowpass = 2000f },
            new SynthVoice { Wave = Waveform.Noise, Frequency = 1800f, Decay = 0.12f, Sustain = 0.3f, Hold = 0.03f, Release = 0.1f, Volume = 0.6f, Lowpass = 2400f },
        ]) { Volume = 0.6f, BitDepth = 8 },

        // Scraping the ground or bouncing a wreck: a gritty thud.
        [Sfx.Bump] = new("bump",
        [
            new SynthVoice { Wave = Waveform.Noise, Frequency = 1100f, Decay = 0.1f, Sustain = 0.3f, Hold = 0.03f, Release = 0.08f, Volume = 0.9f, Lowpass = 1600f },
            new SynthVoice { Wave = Waveform.Noise, Frequency = 260f, Decay = 0.12f, Sustain = 0.2f, Hold = 0.02f, Release = 0.06f, Volume = 0.6f },
            new SynthVoice { Wave = Waveform.Sine, Frequency = 95f, Sweep = 0.6f, Decay = 0.12f, Sustain = 0f, Hold = 0f, Release = 0.03f, Volume = 0.9f },
        ]) { Volume = 0.75f, BitDepth = 6 },

        // Smacking into a building: a heavy crunch with a metal shriek and grinding debris.
        [Sfx.Impact] = new("impact",
        [
            new SynthVoice { Wave = Waveform.Noise, Frequency = 1800f, Sweep = 0.4f, Decay = 0.18f, Sustain = 0.45f, Hold = 0.06f, Release = 0.2f, Volume = 1f },
            new SynthVoice { Wave = Waveform.Noise, Frequency = 320f, Decay = 0.15f, Sustain = 0.5f, Hold = 0.08f, Release = 0.18f, Volume = 0.8f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 150f, Sweep = 0.45f, Duty = 0.3f, Decay = 0.12f, Sustain = 0.4f, Hold = 0.05f, Release = 0.12f, Volume = 0.55f },
            new SynthVoice { Wave = Waveform.Saw, Frequency = 1250f, Sweep = 0.55f, Decay = 0.1f, Sustain = 0.25f, Hold = 0.04f, Release = 0.1f, Volume = 0.3f, VibratoRate = 40f, VibratoDepth = 0.08f },
            new SynthVoice { Wave = Waveform.Sine, Frequency = 70f, Sweep = 0.5f, Decay = 0.2f, Sustain = 0f, Hold = 0f, Release = 0.05f, Volume = 1f },
            new SynthVoice { Wave = Waveform.Noise, Frequency = 4500f, Delay = 0.08f, Decay = 0.05f, Sustain = 0.3f, Hold = 0.04f, Release = 0.08f, Volume = 0.35f },
        ]) { Volume = 0.95f, BitDepth = 5 },

        [Sfx.Crash] = new("crash",
        [
            new SynthVoice { Wave = Waveform.Noise, Frequency = 1600f, Sweep = 0.2f, Decay = 0.4f, Sustain = 0.5f, Hold = 0.2f, Release = 0.5f, Volume = 1f, Lowpass = 1400f },
            new SynthVoice { Wave = Waveform.Saw, Frequency = 220f, Sweep = 0.1f, Decay = 0.5f, Sustain = 0.4f, Hold = 0.2f, Release = 0.4f, Volume = 0.5f, Lowpass = 1200f },
        ]) { Volume = 0.7f, BitDepth = 8 },

        // ---- Warnings ----------------------------------------------------------------------
        // Two bars of shield left: a falling two-tone "dee-dah".
        [Sfx.AlarmLow] = new("alarm-low",
        [
            new SynthVoice { Wave = Waveform.Square, Frequency = 988f, Duty = 0.5f, Decay = 0.02f, Sustain = 0.7f, Hold = 0.13f, Release = 0.02f, Volume = 0.6f, Lowpass = 3000f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 740f, Duty = 0.5f, Delay = 0.17f, Decay = 0.02f, Sustain = 0.7f, Hold = 0.15f, Release = 0.05f, Volume = 0.6f, Lowpass = 3000f },
        ]) { Volume = 0.3f },

        // Last bar: a rising siren whoop, played twice as often.
        [Sfx.AlarmCritical] = new("alarm-critical",
        [
            new SynthVoice { Wave = Waveform.Square, Frequency = 700f, Sweep = 2.2f, Duty = 0.5f, Attack = 0.01f, Decay = 0.02f, Sustain = 0.8f, Hold = 0.2f, Release = 0.03f, Volume = 0.6f, Lowpass = 3500f },
            new SynthVoice { Wave = Waveform.Saw, Frequency = 1400f, Sweep = 2.2f, Attack = 0.01f, Decay = 0.02f, Sustain = 0.6f, Hold = 0.2f, Release = 0.03f, Volume = 0.25f, Lowpass = 4000f },
        ]) { Volume = 0.38f },

        // Someone on your tail: three quick high pips.
        [Sfx.TailAlert] = new("tail-alert",
        [
            new SynthVoice { Wave = Waveform.Square, Frequency = 1480f, Duty = 0.25f, Decay = 0.01f, Sustain = 0.8f, Hold = 0.05f, Release = 0.01f, Volume = 0.6f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 1480f, Duty = 0.25f, Delay = 0.1f, Decay = 0.01f, Sustain = 0.8f, Hold = 0.05f, Release = 0.01f, Volume = 0.6f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 1975f, Duty = 0.25f, Delay = 0.2f, Decay = 0.01f, Sustain = 0.8f, Hold = 0.1f, Release = 0.04f, Volume = 0.6f },
        ]) { Volume = 0.35f },

        // The chaser behind is about to fire: a short rising blip.
        [Sfx.TailLock] = new("tail-lock",
        [
            new SynthVoice { Wave = Waveform.Square, Frequency = 1200f, Sweep = 1.6f, Duty = 0.125f, Decay = 0.02f, Sustain = 0.7f, Hold = 0.08f, Release = 0.03f, Volume = 0.6f },
        ]) { Volume = 0.25f },

        // ---- Manoeuvres ---------------------------------------------------------------------
        [Sfx.Deflect] = new("deflect",
        [
            new SynthVoice { Wave = Waveform.Sine, Frequency = 2600f, Decay = 0.25f, Sustain = 0f, Hold = 0f, Release = 0.01f, Volume = 0.8f },
            new SynthVoice { Wave = Waveform.Triangle, Frequency = 3900f, Decay = 0.18f, Sustain = 0f, Hold = 0f, Release = 0.01f, Volume = 0.4f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 5200f, Duty = 0.25f, Decay = 0.05f, Sustain = 0f, Hold = 0f, Release = 0.01f, Volume = 0.12f },
        ]) { Volume = 0.5f },

        [Sfx.BarrelRoll] = new("barrel-roll",
        [
            new SynthVoice { Wave = Waveform.Noise, Frequency = 900f, Sweep = 3f, Attack = 0.08f, Decay = 0.1f, Sustain = 0.6f, Hold = 0.12f, Release = 0.2f, Volume = 0.7f, Lowpass = 1800f },
        ]) { Volume = 0.45f },

        [Sfx.Boost] = new("boost",
        [
            new SynthVoice { Wave = Waveform.Noise, Frequency = 1200f, Sweep = 3.5f, Attack = 0.04f, Decay = 0.1f, Sustain = 0.6f, Hold = 0.25f, Release = 0.3f, Volume = 0.7f, Lowpass = 2600f },
            new SynthVoice { Wave = Waveform.Saw, Frequency = 70f, Sweep = 2.6f, Attack = 0.04f, Decay = 0.1f, Sustain = 0.6f, Hold = 0.25f, Release = 0.3f, Volume = 0.45f, Lowpass = 700f },
        ]) { Volume = 0.55f },

        [Sfx.Brake] = new("brake",
        [
            new SynthVoice { Wave = Waveform.Noise, Frequency = 2600f, Sweep = 0.3f, Attack = 0.02f, Decay = 0.1f, Sustain = 0.5f, Hold = 0.2f, Release = 0.25f, Volume = 0.6f, Lowpass = 1600f },
            new SynthVoice { Wave = Waveform.Saw, Frequency = 170f, Sweep = 0.4f, Attack = 0.02f, Decay = 0.1f, Sustain = 0.5f, Hold = 0.2f, Release = 0.25f, Volume = 0.4f, Lowpass = 600f },
        ]) { Volume = 0.5f },

        [Sfx.BoostReady] = new("boost-ready",
        [
            new SynthVoice { Wave = Waveform.Square, Frequency = 880f, Duty = 0.25f, Decay = 0.02f, Sustain = 0.5f, Hold = 0.03f, Release = 0.03f, Volume = 0.5f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 1320f, Duty = 0.25f, Delay = 0.07f, Decay = 0.02f, Sustain = 0.5f, Hold = 0.04f, Release = 0.05f, Volume = 0.5f },
        ]) { Volume = 0.25f },

        // ---- Pickups -----------------------------------------------------------------------
        [Sfx.ShieldPickup] = new("shield-pickup",
        [
            new SynthVoice { Wave = Waveform.Triangle, Frequency = 660f, Decay = 0.03f, Sustain = 0.6f, Hold = 0.03f, Release = 0.03f, Volume = 0.8f },
            new SynthVoice { Wave = Waveform.Triangle, Frequency = 880f, Delay = 0.06f, Decay = 0.03f, Sustain = 0.6f, Hold = 0.03f, Release = 0.03f, Volume = 0.8f },
            new SynthVoice { Wave = Waveform.Triangle, Frequency = 1320f, Delay = 0.12f, Decay = 0.05f, Sustain = 0.6f, Hold = 0.06f, Release = 0.12f, Volume = 0.8f },
        ]) { Volume = 0.5f },

        // Checkpoint ring: a quick major arpeggio with a shimmering top note.
        [Sfx.RingPass] = new("ring-pass",
        [
            new SynthVoice { Wave = Waveform.Triangle, Frequency = 784f, Decay = 0.03f, Sustain = 0.6f, Hold = 0.04f, Release = 0.04f, Volume = 0.8f },
            new SynthVoice { Wave = Waveform.Triangle, Frequency = 988f, Delay = 0.05f, Decay = 0.03f, Sustain = 0.6f, Hold = 0.04f, Release = 0.04f, Volume = 0.8f },
            new SynthVoice { Wave = Waveform.Triangle, Frequency = 1175f, Delay = 0.1f, Decay = 0.03f, Sustain = 0.6f, Hold = 0.04f, Release = 0.04f, Volume = 0.8f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 1568f, Duty = 0.25f, Delay = 0.15f, Decay = 0.05f, Sustain = 0.5f, Hold = 0.2f, Release = 0.3f, Volume = 0.4f, VibratoRate = 12f, VibratoDepth = 0.015f },
        ]) { Volume = 0.5f },

        // Boss zone: a slow, low two-tone siren.
        [Sfx.BossWarning] = new("boss-warning",
        [
            new SynthVoice { Wave = Waveform.Square, Frequency = 330f, Duty = 0.5f, Attack = 0.05f, Decay = 0.05f, Sustain = 0.8f, Hold = 0.35f, Release = 0.05f, Volume = 0.6f, Lowpass = 2200f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 247f, Duty = 0.5f, Delay = 0.45f, Attack = 0.05f, Decay = 0.05f, Sustain = 0.8f, Hold = 0.35f, Release = 0.1f, Volume = 0.6f, Lowpass = 2200f },
        ]) { Volume = 0.4f },

        [Sfx.MenuMove] = new("menu-move",
        [
            new SynthVoice { Wave = Waveform.Square, Frequency = 880f, Duty = 0.25f, Decay = 0.02f, Sustain = 0.5f, Hold = 0.02f, Release = 0.02f, Volume = 0.5f },
        ]) { Volume = 0.3f },

        [Sfx.MenuSelect] = new("menu-select",
        [
            new SynthVoice { Wave = Waveform.Square, Frequency = 660f, Duty = 0.25f, Decay = 0.02f, Sustain = 0.6f, Hold = 0.04f, Release = 0.02f, Volume = 0.5f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 1320f, Duty = 0.25f, Delay = 0.05f, Decay = 0.03f, Sustain = 0.6f, Hold = 0.08f, Release = 0.1f, Volume = 0.5f },
        ]) { Volume = 0.35f },

        [Sfx.LaserUpgrade] = new("laser-upgrade",
        [
            new SynthVoice { Wave = Waveform.Square, Frequency = 523f, Duty = 0.25f, Decay = 0.02f, Sustain = 0.6f, Hold = 0.04f, Release = 0.02f, Volume = 0.5f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 659f, Duty = 0.25f, Delay = 0.07f, Decay = 0.02f, Sustain = 0.6f, Hold = 0.04f, Release = 0.02f, Volume = 0.5f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 784f, Duty = 0.25f, Delay = 0.14f, Decay = 0.02f, Sustain = 0.6f, Hold = 0.04f, Release = 0.02f, Volume = 0.5f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 1047f, Duty = 0.25f, Delay = 0.21f, Decay = 0.05f, Sustain = 0.6f, Hold = 0.15f, Release = 0.2f, Volume = 0.5f, VibratoRate = 9f, VibratoDepth = 0.02f },
        ]) { Volume = 0.45f },

        // ---- Wingmates ---------------------------------------------------------------------
        [Sfx.AllyLaser] = new("ally-laser",
        [
            new SynthVoice { Wave = Waveform.Square, Frequency = 1050f, Sweep = 0.35f, Duty = 0.25f, Decay = 0.05f, Sustain = 0.3f, Hold = 0.02f, Release = 0.05f, Volume = 0.55f, Lowpass = 3500f },
        ]) { Volume = 0.22f },

        [Sfx.AllyHit] = new("ally-hit",
        [
            new SynthVoice { Wave = Waveform.Noise, Frequency = 2400f, Decay = 0.1f, Sustain = 0.3f, Hold = 0.04f, Release = 0.12f, Volume = 0.8f, Lowpass = 2600f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 300f, Sweep = 0.4f, Decay = 0.08f, Sustain = 0.3f, Hold = 0.03f, Release = 0.08f, Volume = 0.45f, Lowpass = 1500f },
        ]) { Volume = 0.45f, BitDepth = 8 },

        // ---- Comms ---------------------------------------------------------------------------
        // Radio click-and-hiss as the comms window opens and closes.
        [Sfx.CommsOpen] = new("comms-open",
        [
            new SynthVoice { Wave = Waveform.Noise, Frequency = 6000f, Decay = 0.04f, Sustain = 0.4f, Hold = 0.04f, Release = 0.04f, Volume = 0.6f, Lowpass = 5000f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 1600f, Sweep = 1.5f, Duty = 0.25f, Delay = 0.05f, Decay = 0.02f, Sustain = 0.6f, Hold = 0.04f, Release = 0.02f, Volume = 0.45f },
        ]) { Volume = 0.35f, BitDepth = 8 },

        [Sfx.CommsClose] = new("comms-close",
        [
            new SynthVoice { Wave = Waveform.Square, Frequency = 2400f, Sweep = 0.6f, Duty = 0.25f, Decay = 0.02f, Sustain = 0.6f, Hold = 0.04f, Release = 0.02f, Volume = 0.45f },
            new SynthVoice { Wave = Waveform.Noise, Frequency = 6000f, Delay = 0.06f, Decay = 0.03f, Sustain = 0.3f, Hold = 0.03f, Release = 0.05f, Volume = 0.5f, Lowpass = 5000f },
        ]) { Volume = 0.3f, BitDepth = 8 },

        // Garble voices: one syllable each, pitched per character as the line types out.
        // Grizz: gruff, low and gravelly (a growling old bear).
        [Sfx.VoiceGrizz] = new("voice-grizz",
        [
            new SynthVoice { Wave = Waveform.Saw, Frequency = 125f, Sweep = 0.85f, Attack = 0.005f, Decay = 0.03f, Sustain = 0.7f, Hold = 0.04f, Release = 0.03f, Volume = 0.8f, Lowpass = 1100f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 250f, Sweep = 0.85f, Duty = 0.3f, Attack = 0.005f, Decay = 0.03f, Sustain = 0.6f, Hold = 0.04f, Release = 0.03f, Volume = 0.25f, Lowpass = 1400f },
            new SynthVoice { Wave = Waveform.Noise, Frequency = 700f, Attack = 0.005f, Decay = 0.03f, Sustain = 0.6f, Hold = 0.04f, Release = 0.03f, Volume = 0.3f, Lowpass = 900f },
        ]) { Volume = 0.5f, BitDepth = 8 },

        // Lizzie: thin, nasal and quick.
        [Sfx.VoiceLizzie] = new("voice-lizzie",
        [
            new SynthVoice { Wave = Waveform.Square, Frequency = 620f, Sweep = 1.2f, Duty = 0.125f, Attack = 0.003f, Decay = 0.02f, Sustain = 0.6f, Hold = 0.03f, Release = 0.02f, Volume = 0.7f, Lowpass = 3500f, VibratoRate = 25f, VibratoDepth = 0.04f },
            new SynthVoice { Wave = Waveform.Triangle, Frequency = 1240f, Sweep = 1.2f, Attack = 0.003f, Decay = 0.02f, Sustain = 0.5f, Hold = 0.03f, Release = 0.02f, Volume = 0.3f },
        ]) { Volume = 0.32f },

        // Pedro: deep and rounded.
        [Sfx.VoicePedro] = new("voice-pedro",
        [
            new SynthVoice { Wave = Waveform.Square, Frequency = 92f, Sweep = 0.9f, Duty = 0.45f, Attack = 0.01f, Decay = 0.04f, Sustain = 0.7f, Hold = 0.05f, Release = 0.04f, Volume = 0.7f, Lowpass = 650f },
            new SynthVoice { Wave = Waveform.Sine, Frequency = 184f, Sweep = 0.9f, Attack = 0.01f, Decay = 0.04f, Sustain = 0.7f, Hold = 0.05f, Release = 0.04f, Volume = 0.6f },
        ]) { Volume = 0.6f, BitDepth = 8 },

        // Maive: low and huffing, each syllable snorted out and dropping (a highland bull).
        [Sfx.VoiceMaive] = new("voice-maive",
        [
            new SynthVoice { Wave = Waveform.Triangle, Frequency = 175f, Sweep = 0.75f, Attack = 0.008f, Decay = 0.03f, Sustain = 0.75f, Hold = 0.05f, Release = 0.04f, Volume = 0.8f, Lowpass = 1200f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 350f, Sweep = 0.75f, Duty = 0.35f, Attack = 0.008f, Decay = 0.03f, Sustain = 0.5f, Hold = 0.05f, Release = 0.04f, Volume = 0.2f, Lowpass = 1500f },
            new SynthVoice { Wave = Waveform.Noise, Frequency = 900f, Attack = 0.004f, Decay = 0.05f, Sustain = 0.2f, Hold = 0.03f, Release = 0.05f, Volume = 0.35f, Lowpass = 1200f },
        ]) { Volume = 0.5f },

        // Sable: low-middle and smooth, an even purr under each syllable.
        [Sfx.VoiceSable] = new("voice-sable",
        [
            new SynthVoice { Wave = Waveform.Triangle, Frequency = 210f, Sweep = 0.95f, Attack = 0.008f, Decay = 0.03f, Sustain = 0.75f, Hold = 0.05f, Release = 0.04f, Volume = 0.8f, Lowpass = 1600f, VibratoRate = 32f, VibratoDepth = 0.02f },
            new SynthVoice { Wave = Waveform.Sine, Frequency = 420f, Sweep = 0.95f, Attack = 0.008f, Decay = 0.03f, Sustain = 0.6f, Hold = 0.05f, Release = 0.04f, Volume = 0.3f },
        ]) { Volume = 0.5f },

        // Rook: bright, clipped and fast, a cocky upward chirp.
        [Sfx.VoiceRook] = new("voice-rook",
        [
            new SynthVoice { Wave = Waveform.Square, Frequency = 440f, Sweep = 1.35f, Duty = 0.25f, Attack = 0.002f, Decay = 0.015f, Sustain = 0.6f, Hold = 0.025f, Release = 0.015f, Volume = 0.65f, Lowpass = 3000f },
            new SynthVoice { Wave = Waveform.Saw, Frequency = 880f, Sweep = 1.35f, Attack = 0.002f, Decay = 0.015f, Sustain = 0.4f, Hold = 0.025f, Release = 0.015f, Volume = 0.15f, Lowpass = 2600f },
        ]) { Volume = 0.33f },

        // Brock: very low and slow, a gravelly rumble that settles downward.
        [Sfx.VoiceBrock] = new("voice-brock",
        [
            new SynthVoice { Wave = Waveform.Saw, Frequency = 78f, Sweep = 0.8f, Attack = 0.012f, Decay = 0.05f, Sustain = 0.75f, Hold = 0.06f, Release = 0.05f, Volume = 0.75f, Lowpass = 700f },
            new SynthVoice { Wave = Waveform.Noise, Frequency = 400f, Attack = 0.01f, Decay = 0.05f, Sustain = 0.5f, Hold = 0.05f, Release = 0.04f, Volume = 0.2f, Lowpass = 600f },
        ]) { Volume = 0.6f, BitDepth = 8 },

        // Rivet: high and jittery, a wobbling buzz.
        [Sfx.VoiceRivet] = new("voice-rivet",
        [
            new SynthVoice { Wave = Waveform.Square, Frequency = 520f, Sweep = 0.9f, Duty = 0.4f, Attack = 0.003f, Decay = 0.02f, Sustain = 0.6f, Hold = 0.03f, Release = 0.02f, Volume = 0.6f, Lowpass = 2400f, VibratoRate = 14f, VibratoDepth = 0.08f },
            new SynthVoice { Wave = Waveform.Noise, Frequency = 2200f, Attack = 0.002f, Decay = 0.015f, Sustain = 0.3f, Hold = 0.02f, Release = 0.01f, Volume = 0.12f, Lowpass = 3000f },
        ]) { Volume = 0.32f },

        // Admiral Hale: low, warm and round, a slow brassy harrumph with a little wobble in it.
        [Sfx.VoiceHale] = new("voice-hale",
        [
            new SynthVoice { Wave = Waveform.Triangle, Frequency = 110f, Sweep = 0.92f, Attack = 0.015f, Decay = 0.06f, Sustain = 0.8f, Hold = 0.07f, Release = 0.06f, Volume = 0.85f, Lowpass = 900f, VibratoRate = 6f, VibratoDepth = 0.04f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 220f, Sweep = 0.92f, Duty = 0.3f, Attack = 0.015f, Decay = 0.05f, Sustain = 0.5f, Hold = 0.06f, Release = 0.05f, Volume = 0.25f, Lowpass = 1100f },
        ]) { Volume = 0.55f },

        // Warlord Kragg: a deep, grinding hiss that snaps off at the end of each syllable.
        [Sfx.VoiceKragg] = new("voice-kragg",
        [
            new SynthVoice { Wave = Waveform.Saw, Frequency = 70f, Sweep = 1.15f, Attack = 0.004f, Decay = 0.04f, Sustain = 0.7f, Hold = 0.05f, Release = 0.02f, Volume = 0.8f, Lowpass = 800f },
            new SynthVoice { Wave = Waveform.Noise, Frequency = 1200f, Attack = 0.004f, Decay = 0.04f, Sustain = 0.6f, Hold = 0.05f, Release = 0.02f, Volume = 0.35f, Lowpass = 1800f },
        ]) { Volume = 0.55f, BitDepth = 8 },

        // ---- Heavy enemies and bosses --------------------------------------------------------------
        [Sfx.PlasmaShot] = new("plasma-shot",
        [
            new SynthVoice { Wave = Waveform.Sine, Frequency = 220f, Sweep = 0.5f, Decay = 0.15f, Sustain = 0.5f, Hold = 0.08f, Release = 0.12f, VibratoRate = 24f, VibratoDepth = 0.12f, Volume = 0.9f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 440f, Sweep = 0.4f, Duty = 0.5f, Decay = 0.1f, Sustain = 0.3f, Hold = 0.05f, Release = 0.1f, VibratoRate = 24f, VibratoDepth = 0.1f, Volume = 0.3f, Lowpass = 1500f },
        ]) { Volume = 0.45f },

        [Sfx.MissileLaunch] = new("missile-launch",
        [
            new SynthVoice { Wave = Waveform.Noise, Frequency = 1400f, Sweep = 2.2f, Attack = 0.02f, Decay = 0.15f, Sustain = 0.5f, Hold = 0.2f, Release = 0.25f, Volume = 0.8f, Lowpass = 2400f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 500f, Sweep = 2.5f, Duty = 0.125f, Attack = 0.05f, Decay = 0.1f, Sustain = 0.6f, Hold = 0.3f, Release = 0.2f, Volume = 0.25f, Lowpass = 3000f },
        ]) { Volume = 0.5f },

        [Sfx.ShieldPing] = new("shield-ping",
        [
            new SynthVoice { Wave = Waveform.Triangle, Frequency = 1900f, Sweep = 0.8f, Decay = 0.08f, Sustain = 0f, Hold = 0f, Release = 0.01f, Volume = 0.7f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 3100f, Duty = 0.25f, Decay = 0.03f, Sustain = 0f, Hold = 0f, Release = 0.01f, Volume = 0.2f },
        ]) { Volume = 0.3f },

        [Sfx.HatchOpen] = new("hatch-open",
        [
            new SynthVoice { Wave = Waveform.Saw, Frequency = 90f, Sweep = 1.6f, Attack = 0.05f, Decay = 0.2f, Sustain = 0.6f, Hold = 0.35f, Release = 0.15f, VibratoRate = 14f, VibratoDepth = 0.06f, Volume = 0.6f, Lowpass = 900f },
            new SynthVoice { Wave = Waveform.Noise, Frequency = 800f, Attack = 0.05f, Decay = 0.2f, Sustain = 0.4f, Hold = 0.3f, Release = 0.15f, Volume = 0.4f, Lowpass = 1200f },
        ]) { Volume = 0.5f, BitDepth = 8 },

        [Sfx.Stomp] = new("stomp",
        [
            new SynthVoice { Wave = Waveform.Sine, Frequency = 60f, Sweep = 0.5f, Decay = 0.18f, Sustain = 0f, Hold = 0f, Release = 0.05f, Volume = 1f },
            new SynthVoice { Wave = Waveform.Noise, Frequency = 500f, Decay = 0.1f, Sustain = 0.2f, Hold = 0.02f, Release = 0.06f, Volume = 0.6f, Lowpass = 900f },
        ]) { Volume = 0.6f, BitDepth = 6 },

        [Sfx.BossExplosion] = new("boss-explosion",
        [
            new SynthVoice { Wave = Waveform.Noise, Frequency = 1800f, Sweep = 0.08f, Decay = 0.5f, Sustain = 0.6f, Hold = 0.5f, Release = 0.8f, Volume = 1f, Lowpass = 1500f },
            new SynthVoice { Wave = Waveform.Sine, Frequency = 55f, Sweep = 0.4f, Decay = 0.8f, Sustain = 0.3f, Hold = 0.3f, Release = 0.6f, Volume = 1f },
            new SynthVoice { Wave = Waveform.Noise, Frequency = 6000f, Delay = 0.25f, Decay = 0.4f, Sustain = 0.2f, Hold = 0.2f, Release = 0.3f, Volume = 0.35f },
        ]) { Volume = 0.8f, BitDepth = 6 },

        [Sfx.Slash] = new("slash",
        [
            new SynthVoice { Wave = Waveform.Noise, Frequency = 7000f, Sweep = 0.15f, Attack = 0.01f, Decay = 0.25f, Sustain = 0.2f, Hold = 0.05f, Release = 0.15f, Volume = 0.9f, Lowpass = 5000f },
            new SynthVoice { Wave = Waveform.Saw, Frequency = 1400f, Sweep = 0.3f, Attack = 0.005f, Decay = 0.2f, Sustain = 0.3f, Hold = 0.05f, Release = 0.2f, VibratoRate = 30f, VibratoDepth = 0.08f, Volume = 0.5f, Lowpass = 3000f },
            new SynthVoice { Wave = Waveform.Sine, Frequency = 220f, Sweep = 0.5f, Decay = 0.3f, Sustain = 0f, Hold = 0f, Release = 0.1f, Volume = 0.6f },
        ]) { Volume = 0.7f, BitDepth = 8 },

        // ---- Round 7 ------------------------------------------------------------------------------
        [Sfx.LavaSpit] = new("lava-spit",
        [
            new SynthVoice { Wave = Waveform.Noise, Frequency = 900f, Sweep = 0.6f, Attack = 0.01f, Decay = 0.12f, Sustain = 0.4f, Hold = 0.05f, Release = 0.12f, Volume = 0.8f, Lowpass = 1400f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 90f, Sweep = 0.7f, Duty = 0.3f, Decay = 0.1f, Sustain = 0.3f, Hold = 0.04f, Release = 0.08f, VibratoRate = 22f, VibratoDepth = 0.2f, Volume = 0.45f, Lowpass = 600f },
        ]) { Volume = 0.45f, BitDepth = 8 },

        [Sfx.LavaEruption] = new("lava-eruption",
        [
            new SynthVoice { Wave = Waveform.Noise, Frequency = 600f, Sweep = 1.6f, Attack = 0.05f, Decay = 0.3f, Sustain = 0.6f, Hold = 0.35f, Release = 0.4f, Volume = 1f, Lowpass = 1100f },
            new SynthVoice { Wave = Waveform.Sine, Frequency = 55f, Sweep = 0.8f, Attack = 0.05f, Decay = 0.4f, Sustain = 0.5f, Hold = 0.3f, Release = 0.3f, VibratoRate = 9f, VibratoDepth = 0.15f, Volume = 0.9f },
        ]) { Volume = 0.6f, BitDepth = 8 },

        [Sfx.SmartBomb] = new("smart-bomb",
        [
            new SynthVoice { Wave = Waveform.Sine, Frequency = 1800f, Sweep = 0.05f, Decay = 0.5f, Sustain = 0f, Hold = 0f, Release = 0.1f, Volume = 0.6f },
            new SynthVoice { Wave = Waveform.Noise, Frequency = 3000f, Sweep = 0.08f, Delay = 0.05f, Decay = 0.6f, Sustain = 0.4f, Hold = 0.3f, Release = 0.8f, Volume = 1f, Lowpass = 2400f },
            new SynthVoice { Wave = Waveform.Sine, Frequency = 60f, Sweep = 0.5f, Delay = 0.05f, Decay = 0.8f, Sustain = 0.3f, Hold = 0.2f, Release = 0.5f, Volume = 1f },
        ]) { Volume = 0.85f, BitDepth = 8 },

        [Sfx.BombPickup] = new("bomb-pickup",
        [
            new SynthVoice { Wave = Waveform.Square, Frequency = 330f, Duty = 0.25f, Decay = 0.04f, Sustain = 0.6f, Hold = 0.05f, Release = 0.04f, Volume = 0.5f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 247f, Duty = 0.25f, Delay = 0.1f, Decay = 0.04f, Sustain = 0.6f, Hold = 0.05f, Release = 0.04f, Volume = 0.5f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 165f, Duty = 0.5f, Delay = 0.2f, Decay = 0.1f, Sustain = 0.5f, Hold = 0.1f, Release = 0.15f, Volume = 0.6f },
        ]) { Volume = 0.55f },

        [Sfx.DoorOpen] = new("door-open",
        [
            new SynthVoice { Wave = Waveform.Saw, Frequency = 70f, Sweep = 1.8f, Attack = 0.02f, Decay = 0.1f, Sustain = 0.8f, Hold = 0.35f, Release = 0.1f, VibratoRate = 14f, VibratoDepth = 0.05f, Volume = 0.6f, Lowpass = 700f },
            new SynthVoice { Wave = Waveform.Noise, Frequency = 2500f, Attack = 0.02f, Decay = 0.1f, Sustain = 0.3f, Hold = 0.35f, Release = 0.08f, Volume = 0.35f, Lowpass = 3000f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 120f, Delay = 0.5f, Decay = 0.08f, Sustain = 0f, Hold = 0f, Release = 0.05f, Volume = 0.6f, Lowpass = 800f },
        ]) { Volume = 0.55f, BitDepth = 8 },

        [Sfx.Rotor] = new("rotor",
        [
            new SynthVoice { Wave = Waveform.Noise, Frequency = 400f, Decay = 0.04f, Sustain = 0f, Hold = 0f, Release = 0.02f, Volume = 1f, Lowpass = 700f },
            new SynthVoice { Wave = Waveform.Noise, Frequency = 400f, Delay = 0.09f, Decay = 0.04f, Sustain = 0f, Hold = 0f, Release = 0.02f, Volume = 0.9f, Lowpass = 700f },
            new SynthVoice { Wave = Waveform.Noise, Frequency = 400f, Delay = 0.18f, Decay = 0.04f, Sustain = 0f, Hold = 0f, Release = 0.02f, Volume = 0.8f, Lowpass = 700f },
            new SynthVoice { Wave = Waveform.Noise, Frequency = 400f, Delay = 0.27f, Decay = 0.04f, Sustain = 0f, Hold = 0f, Release = 0.02f, Volume = 0.7f, Lowpass = 700f },
        ]) { Volume = 0.6f, BitDepth = 8 },

        [Sfx.Phase] = new("phase",
        [
            new SynthVoice { Wave = Waveform.Sine, Frequency = 400f, Sweep = 4f, Attack = 0.05f, Decay = 0.1f, Sustain = 0.6f, Hold = 0.1f, Release = 0.15f, VibratoRate = 25f, VibratoDepth = 0.06f, Volume = 0.6f },
            new SynthVoice { Wave = Waveform.Triangle, Frequency = 1600f, Sweep = 0.4f, Attack = 0.05f, Decay = 0.1f, Sustain = 0.4f, Hold = 0.1f, Release = 0.15f, Volume = 0.35f },
        ]) { Volume = 0.4f },

        [Sfx.Roar] = new("roar",
        [
            new SynthVoice { Wave = Waveform.Saw, Frequency = 130f, Sweep = 0.55f, Attack = 0.04f, Decay = 0.2f, Sustain = 0.7f, Hold = 0.35f, Release = 0.3f, VibratoRate = 28f, VibratoDepth = 0.12f, Volume = 0.8f, Lowpass = 1300f },
            new SynthVoice { Wave = Waveform.Noise, Frequency = 1500f, Sweep = 0.5f, Attack = 0.04f, Decay = 0.2f, Sustain = 0.5f, Hold = 0.35f, Release = 0.3f, Volume = 0.6f, Lowpass = 2000f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 65f, Sweep = 0.7f, Duty = 0.3f, Attack = 0.04f, Decay = 0.2f, Sustain = 0.6f, Hold = 0.35f, Release = 0.3f, Volume = 0.5f, Lowpass = 500f },
        ]) { Volume = 0.65f, BitDepth = 8 },

        [Sfx.BeamFire] = new("beam-fire",
        [
            new SynthVoice { Wave = Waveform.Saw, Frequency = 220f, Sweep = 1.5f, Attack = 0.02f, Decay = 0.1f, Sustain = 0.8f, Hold = 0.5f, Release = 0.2f, VibratoRate = 40f, VibratoDepth = 0.04f, Volume = 0.6f, Lowpass = 2500f },
            new SynthVoice { Wave = Waveform.Square, Frequency = 880f, Sweep = 1.2f, Duty = 0.125f, Attack = 0.02f, Decay = 0.1f, Sustain = 0.6f, Hold = 0.5f, Release = 0.2f, Volume = 0.3f, Lowpass = 4000f },
            new SynthVoice { Wave = Waveform.Noise, Frequency = 6000f, Attack = 0.02f, Decay = 0.1f, Sustain = 0.3f, Hold = 0.5f, Release = 0.2f, Volume = 0.25f },
        ]) { Volume = 0.5f },

        [Sfx.Thunder] = new("thunder",
        [
            new SynthVoice { Wave = Waveform.Noise, Frequency = 500f, Sweep = 0.4f, Attack = 0.02f, Decay = 0.5f, Sustain = 0.4f, Hold = 0.3f, Release = 0.9f, Volume = 1f, Lowpass = 700f },
            new SynthVoice { Wave = Waveform.Noise, Frequency = 2400f, Decay = 0.15f, Sustain = 0f, Hold = 0f, Release = 0.05f, Volume = 0.6f, Lowpass = 3000f },
            new SynthVoice { Wave = Waveform.Sine, Frequency = 45f, Sweep = 0.8f, Attack = 0.05f, Decay = 0.6f, Sustain = 0.3f, Hold = 0.2f, Release = 0.7f, Volume = 0.8f },
        ]) { Volume = 0.7f, BitDepth = 8 },

        // Ship computer: stand-in chirps, replaced by the baked voice clips when they load (SoundBoard).
        [Sfx.VoiceTwinLasers] = ComputerChirp("voice-twin", 880f),
        [Sfx.VoicePlasmaLasers] = ComputerChirp("voice-plasma", 1046f),
        [Sfx.VoiceCriticalDamage] = ComputerChirp("voice-critical", 440f),
        [Sfx.VoiceCheckpoint] = ComputerChirp("voice-checkpoint", 659f),
        [Sfx.VoiceBossApproaching] = ComputerChirp("voice-boss", 330f),
    };

    /// <summary>The ship computer's sounds, which play a baked voice clip when one is available.</summary>
    public static IReadOnlyDictionary<Sfx, string> VoiceClips { get; } = new Dictionary<Sfx, string>
    {
        [Sfx.VoiceTwinLasers] = "twin-lasers",
        [Sfx.VoicePlasmaLasers] = "plasma-lasers",
        [Sfx.VoiceCriticalDamage] = "critical-damage",
        [Sfx.VoiceCheckpoint] = "checkpoint",
        [Sfx.VoiceBossApproaching] = "boss-approaching",
    };

    /// <summary>A two-note computer chirp: what a voice line falls back to if its clip is missing.</summary>
    private static SfxPreset ComputerChirp(string name, float pitch) => new(name,
    [
        new SynthVoice { Wave = Waveform.Square, Frequency = pitch, Duty = 0.25f, Decay = 0.03f, Sustain = 0.6f, Hold = 0.06f, Release = 0.03f, Volume = 0.5f },
        new SynthVoice { Wave = Waveform.Square, Frequency = pitch * 1.5f, Duty = 0.25f, Delay = 0.12f, Decay = 0.03f, Sustain = 0.6f, Hold = 0.08f, Release = 0.06f, Volume = 0.5f },
    ]) { Volume = 0.45f };

    /// <summary>
    /// The ship's engine drone: exactly one second with whole-number frequencies, so it loops seamlessly.
    /// The board bends its pitch with speed.
    /// </summary>
    public static SfxPreset EngineLoop { get; } = new("engine-loop",
    [
        new SynthVoice { Wave = Waveform.Saw, Frequency = 55f, Attack = 0f, Decay = 0f, Sustain = 1f, Hold = 1f, Release = 0f, Volume = 0.6f, Lowpass = 320f },
        new SynthVoice { Wave = Waveform.Square, Frequency = 110f, Duty = 0.3f, Attack = 0f, Decay = 0f, Sustain = 1f, Hold = 1f, Release = 0f, Volume = 0.25f, Lowpass = 260f },
        new SynthVoice { Wave = Waveform.Noise, Frequency = 500f, Attack = 0f, Decay = 0f, Sustain = 1f, Hold = 1f, Release = 0f, Volume = 0.2f, Lowpass = 600f },
    ]) { Volume = 0.5f, Loop = true };
}
