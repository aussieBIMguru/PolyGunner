using PolyGunner.Engine.Audio;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Data;

namespace PolyGunner.Tests.Audio;

public class MusicTrackTests
{
    public static TheoryData<string> TrackIds()
    {
        var data = new TheoryData<string>();
        foreach (MusicTrack track in MusicTracks.All)
        {
            data.Add(track.Id);
        }

        return data;
    }

    private static readonly string[] _levelTrackIds = ["action", "inferno", "nebula", "siege", "map"];

    public static TheoryData<string> BossTrackIds() =>
    [
        MusicTracks.BossPirate,
        MusicTracks.BossTrainer,
        MusicTracks.BossHarvester,
        MusicTracks.BossCruiser,
        MusicTracks.BossWarrior,
    ];

    private static double Rms(short[] samples) => Math.Sqrt(samples.Average(s => (double)s * s));

    private static readonly Lazy<double> _actionRms = new(() => Rms(Synth.Render(MusicTracks.ActionTheme)));

    public static TheoryData<string, string> TenseLevelTracks() => new()
    {
        { MusicTracks.Armada, "Dreadnought" },
        { MusicTracks.Frontier, "Frontier" },
        { MusicTracks.LastStand, "Last Stand" },
    };

    [Fact]
    public void ThereAreSixteenTracks_WithUniqueIdsAndNames()
    {
        Assert.Equal(16, MusicTracks.All.Count);
        Assert.Equal(MusicTracks.All.Count, MusicTracks.All.Select(t => t.Id.ToLowerInvariant()).Distinct().Count());
        Assert.Equal(MusicTracks.All.Count, MusicTracks.All.Select(t => t.Name).Distinct().Count());
        Assert.DoesNotContain(MusicTracks.All, t => t.Id == MusicTracks.None);
    }

    [Theory]
    [MemberData(nameof(TrackIds))]
    public void EveryTrack_HasALeadBarPerChord_AndValidNotes(string id)
    {
        MusicTrack track = MusicTracks.Find(id)!;

        Assert.Equal(track.Bars, track.Lead.Count);
        foreach (string bar in track.Lead)
        {
            int sixteenths = bar.Split(' ', StringSplitOptions.RemoveEmptyEntries).Sum(t => int.Parse(t.Split(':')[1]));
            Assert.Equal(16, sixteenths);
        }

        Assert.All(track.Chords, c => Assert.Equal(4, c.Arp.Length));

        if (track.Harmony is { } harmony)
        {
            Assert.Equal(track.Bars, harmony.Count);
            Assert.All(harmony, bar => Assert.Equal(16, bar.Split(' ', StringSplitOptions.RemoveEmptyEntries).Sum(t => int.Parse(t.Split(':')[1]))));
        }

        if (track.ArpPattern is { } pattern)
        {
            Assert.Equal(16, pattern.Length);
            Assert.All(pattern, i => Assert.InRange(i, 0, 3));
        }

        Assert.All(track.Stabs ?? [], i => Assert.InRange(i, 0, 15));
    }

    [Theory]
    [MemberData(nameof(BossTrackIds))]
    public void BossThemes_AreFasterThanEveryLevelTrack_AndLoopFor20To35Seconds(string id)
    {
        MusicTrack track = MusicTracks.Find(id)!;
        float fastestLevel = _levelTrackIds.Max(l => MusicTracks.Find(l)!.Bpm);

        Assert.InRange(track.Bpm, 165f, 185f);
        Assert.True(track.Bpm > fastestLevel, $"{id} at {track.Bpm} BPM");
        Assert.InRange(track.LoopSeconds, 20f, 35f);
    }

    [Theory]
    [MemberData(nameof(BossTrackIds))]
    public void BossThemes_AreAsLoudAsTheActionTheme_WithinAFifth(string id)
    {
        double rms = Rms(Synth.Render(MusicTracks.Preset(id)!));
        double ratio = rms / _actionRms.Value;

        Assert.True(ratio is > 0.8 and < 1.2, $"{id} RMS is {ratio:F2}x the action theme");
    }

    [Theory]
    [MemberData(nameof(TenseLevelTracks))]
    public void TheTenseLevelTracks_AreKnown_LoopFor20To35Seconds_AndAreAsLoudAsTheActionTheme(string id, string name)
    {
        MusicTrack track = MusicTracks.Find(id)!;

        Assert.Equal(id, track.Id);
        Assert.Equal(name, track.Name);
        Assert.True(MusicTracks.IsKnown(id));
        Assert.InRange(track.LoopSeconds, 20f, 35f);

        double ratio = Rms(Synth.Render(MusicTracks.Preset(id)!)) / _actionRms.Value;
        Assert.True(ratio is > 0.8 and < 1.2, $"{id} RMS is {ratio:F2}x the action theme");
    }

    [Fact]
    public void LastStand_IsTheFastestOfTheTenseLevelTracks_AtBossTempo()
    {
        float lastStand = MusicTracks.Find(MusicTracks.LastStand)!.Bpm;

        Assert.InRange(lastStand, 170f, 180f);
        Assert.True(lastStand > MusicTracks.Find(MusicTracks.Armada)!.Bpm);
        Assert.True(lastStand > MusicTracks.Find(MusicTracks.Frontier)!.Bpm);
    }

    [Theory]
    [InlineData("pirate-station", "boss-pirate")]
    [InlineData("training-bot", "boss-trainer")]
    [InlineData("asteroid-harvester", "boss-harvester")]
    [InlineData("battlecruiser", "boss-cruiser")]
    [InlineData("robo-warrior", "boss-warrior")]
    [InlineData("Robo-Warrior", "boss-warrior")]
    [InlineData("mothership", null)]
    [InlineData("", null)]
    public void BossThemeFor_MapsBossIds_ToKnownTracks(string bossId, string? track)
    {
        Assert.Equal(track, MusicTracks.BossThemeFor(bossId));
        if (track is not null)
        {
            Assert.True(MusicTracks.IsKnown(track));
        }
    }

    [Theory]
    [MemberData(nameof(TrackIds))]
    public void EveryTrack_LoopsExactly_AndNothingRingsPastTheEnd(string id)
    {
        MusicTrack track = MusicTracks.Find(id)!;
        SfxPreset preset = MusicTracks.Preset(id)!;

        Assert.True(preset.Loop);
        Assert.Equal(track.LoopSeconds, preset.DurationSeconds, 3);
        Assert.All(preset.Voices, v => Assert.True(v.EndSeconds <= track.LoopSeconds + 1e-3f));
    }

    [Theory]
    [MemberData(nameof(TrackIds))]
    public void EveryTrack_RendersWithSound_WithoutClipping(string id)
    {
        short[] samples = Synth.Render(MusicTracks.Preset(id)!);

        int peak = samples.Max(s => Math.Abs((int)s));
        Assert.True(peak > 4000, $"{id} peak {peak}");
        double clipped = samples.Count(s => Math.Abs((int)s) >= short.MaxValue - 1) / (double)samples.Length;
        Assert.True(clipped < 0.001, $"{id} clips on {clipped:P2} of samples");
    }

    [Fact]
    public void Lookups_IgnoreCase_AndKnowNone()
    {
        Assert.Equal("inferno", MusicTracks.Find("INFERNO")?.Id);
        Assert.True(MusicTracks.IsKnown("none"));
        Assert.False(MusicTracks.IsKnown("polka"));
        Assert.Null(MusicTracks.Preset("none"));
        Assert.Null(MusicTracks.Preset(null));
        Assert.Same(MusicTracks.ActionTheme, MusicTracks.Preset("action"));
    }

    [Fact]
    public void TheDefaultCampaign_UsesKnownTracks_AndADifferentOneForEachKindOfWorld()
    {
        Campaign campaign = DefaultCampaign.Create();

        Assert.Equal(MusicTracks.Map, campaign.Galaxy.Music);
        Assert.All(campaign.Levels.Values, l => Assert.True(MusicTracks.IsKnown(l.Environment.Music)));
        Assert.Equal(7, campaign.Levels.Values.Select(l => l.Environment.Music).Distinct().Count());
        Assert.Equal(MusicTracks.Armada, campaign.Levels[DefaultCampaign.IronholdBeltId].Environment.Music);
        Assert.Equal(MusicTracks.LastStand, campaign.Levels[DefaultCampaign.AshfallCraterId].Environment.Music);
    }

    [Fact]
    public void UnknownTracks_AreWarnings()
    {
        Campaign campaign = DefaultCampaign.Create();
        campaign.Galaxy.Music = "polka";
        campaign.Levels.Values.First().Environment.Music = "kazoo";

        IReadOnlyList<ValidationIssue> issues = CampaignValidator.Validate(campaign);

        Assert.Contains(issues, i => i.Severity == IssueSeverity.Warning && i.Message.Contains("polka"));
        Assert.Contains(issues, i => i.Severity == IssueSeverity.Warning && i.Message.Contains("kazoo"));
        Assert.DoesNotContain(issues, i => i.Severity == IssueSeverity.Error);
    }

    [Fact]
    public void ApplyingAPreset_KeepsTheLevelsMusic()
    {
        LevelFile level = DefaultCampaign.Create().Levels.Values.First();
        level.Environment.Music = "siege";

        LevelEditing.ApplyPreset(level, EnvironmentPreset.LavaWorld);

        Assert.Equal("siege", level.Environment.Music);
    }
}
