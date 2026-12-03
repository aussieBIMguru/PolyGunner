using System.Numerics;
using PolyGunner.Engine.Audio;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Flight;
using PolyGunner.Game.Hud;

namespace PolyGunner.Tests.Audio;

public class ShieldAlarmTests
{
    private static PlayerShip ShipWithShield(float shield)
    {
        var ship = new PlayerShip(new FlightTuning { InvulnerableSeconds = 0f });
        ship.ApplyHit(Vector2.Zero, 0f, ship.Tuning.MaxShield - shield);
        return ship;
    }

    [Theory]
    [InlineData(100f, 5)]
    [InlineData(81f, 5)]
    [InlineData(80f, 4)]
    [InlineData(40f, 2)]
    [InlineData(39f, 2)]
    [InlineData(20f, 1)]
    [InlineData(1f, 1)]
    public void ShieldBarsLeft_CountsPartBars(float shield, int bars)
    {
        Assert.Equal(bars, ShipWithShield(shield).ShieldBarsLeft);
    }

    [Theory]
    [InlineData(60f, AlarmLevel.None)]
    [InlineData(35f, AlarmLevel.Low)]
    [InlineData(15f, AlarmLevel.Critical)]
    public void Level_FollowsBarsLeft(float shield, AlarmLevel level)
    {
        Assert.Equal(level, ShieldAlarm.LevelFor(ShipWithShield(shield)));
    }

    [Fact]
    public void LastBar_SoundsTheUrgentSiren_TwiceAsOften()
    {
        static int CountOver(PlayerShip ship, Sfx sound, float seconds)
        {
            var alarm = new ShieldAlarm();
            var sounds = new SoundQueue();
            for (int i = 0; i < (int)(seconds * 60f); i++)
            {
                alarm.Update(1f / 60f, ship, sounds);
            }

            return sounds.Requests.Count(r => r.Sound == sound);
        }

        int low = CountOver(ShipWithShield(30f), Sfx.AlarmLow, 6f);
        int critical = CountOver(ShipWithShield(10f), Sfx.AlarmCritical, 6f);

        Assert.InRange(low, 4, 6);
        Assert.True(critical >= low * 2, $"{critical} urgent vs {low} low");
    }

    [Fact]
    public void Alarm_IsSilent_WhenHealthy_OrWrecked()
    {
        var alarm = new ShieldAlarm();
        var sounds = new SoundQueue();
        PlayerShip healthy = ShipWithShield(90f);
        PlayerShip crashed = ShipWithShield(10f);
        crashed.ForceCrash();

        for (int i = 0; i < 120; i++)
        {
            alarm.Update(1f / 60f, healthy, sounds);
            alarm.Update(1f / 60f, crashed, sounds);
        }

        Assert.Empty(sounds.Requests);
    }
}

public class MusicTests
{
    [Fact]
    public void ActionTheme_IsExactlySixteenBars_AndLoops()
    {
        SfxPreset theme = MusicTracks.ActionTheme;

        Assert.True(theme.Loop);
        Assert.Equal(MusicTracks.ActionLoopSeconds, theme.DurationSeconds, 3);
        Assert.Equal(25.6f, MusicTracks.ActionLoopSeconds, 3);

        // No note rings past the loop point.
        Assert.All(theme.Voices, v => Assert.True(v.EndSeconds <= MusicTracks.ActionLoopSeconds + 1e-3f));
    }

    [Fact]
    public void ActionTheme_RendersWithSound()
    {
        short[] samples = Synth.Render(MusicTracks.ActionTheme);

        Assert.True(samples.Length >= (int)(MusicTracks.ActionLoopSeconds * Synth.DefaultSampleRate));
        Assert.True(samples.Max(s => Math.Abs((int)s)) > 4000);
    }

    [Theory]
    [InlineData("A4", 69)]
    [InlineData("C4", 60)]
    [InlineData("G#3", 56)]
    [InlineData("Bb2", 46)]
    public void NoteNames_MapToMidi(string note, int midi)
    {
        Assert.Equal(midi, MusicTracks.Midi(note));
    }
}

public class ScreenWipeTests
{
    [Fact]
    public void Reveal_OpensFromBlack_OverItsDuration()
    {
        var wipe = new ScreenWipe();
        wipe.SetCovered();
        Assert.True(wipe.IsCovered);

        wipe.Reveal(1f);
        wipe.Update(0.5f);
        Assert.InRange(wipe.Coverage, 0.01f, 0.99f);

        wipe.Update(0.6f);
        Assert.Equal(0f, wipe.Coverage);
        Assert.False(wipe.IsMoving);
    }

    [Fact]
    public void Cover_ClosesToBlack()
    {
        var wipe = new ScreenWipe();
        wipe.Cover(0.4f);
        Assert.True(wipe.IsClosing);

        wipe.Update(0.5f);
        Assert.True(wipe.IsCovered);
    }

    [Fact]
    public void Letterbox_SlidesInAndOut()
    {
        var wipe = new ScreenWipe();
        wipe.ShowLetterbox(true);
        wipe.Update(2f);
        Assert.Equal(1f, wipe.Letterbox);

        wipe.ShowLetterbox(false);
        wipe.Update(2f);
        Assert.Equal(0f, wipe.Letterbox);
    }
}
