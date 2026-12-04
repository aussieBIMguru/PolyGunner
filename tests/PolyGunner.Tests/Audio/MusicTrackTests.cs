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

    [Fact]
    public void ThereAreFiveTracks_WithUniqueIdsAndNames()
    {
        Assert.Equal(5, MusicTracks.All.Count);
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
        Assert.Equal(4, campaign.Levels.Values.Select(l => l.Environment.Music).Distinct().Count());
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
