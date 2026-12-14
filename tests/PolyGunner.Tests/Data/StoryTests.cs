using PolyGunner.Game.Crew;
using PolyGunner.Game.Data;

namespace PolyGunner.Tests.Data;

/// <summary>The campaign's story holds together: an ending, and nothing calls itself the end before it.</summary>
public class StoryTests
{
    [Fact]
    public void TheDefaultCampaign_EndsWithAnEpilogue_ThatFitsTheScreen()
    {
        Campaign campaign = DefaultCampaign.Create();

        Assert.NotEmpty(campaign.Info.Epilogue);
        Assert.All(campaign.Info.Epilogue, line => Assert.True(line.Length <= 30, $"'{line}' is too wide for the end screen"));
    }

    [Fact]
    public void OnlyTheFinale_TalksLikeTheLastMission()
    {
        Campaign campaign = DefaultCampaign.Create();
        string[] lastWords = ["one last time", "last card", "this is it", "end this war"];

        foreach (LevelFile level in campaign.Levels.Values.Where(l => l.Id != DefaultCampaign.FangBlockadeId))
        {
            string briefing = string.Join(' ', level.Briefing.Lines.Select(l => l.Text)).ToLowerInvariant();
            Assert.DoesNotContain(lastWords, words => briefing.Contains(words));
        }
    }

    [Fact]
    public void CampaignsSavedWithTheOldLeadName_StillFindHim()
    {
        Assert.True(Roster.TryParse("Wolf", out PilotId pilot));
        Assert.Equal(PilotId.Grizz, pilot);
    }

    [Fact]
    public void CrewEvents_WrittenForASlot_GoToWhoeverFliesIt()
    {
        var squad = new SquadSetup(PilotId.Sable, [PilotId.Rook, PilotId.Grizz, PilotId.Rivet]);

        Assert.Equal(PilotId.Sable, squad.Resolve(SquadSetup.LeadSlot));
        Assert.Equal(PilotId.Grizz, squad.Resolve(SquadSetup.WingmateSlot(1)));
        Assert.Equal(PilotId.Rivet, squad.Resolve(SquadSetup.WingmateSlot(2)));
        Assert.Equal(PilotId.Pedro, squad.Resolve(PilotId.Pedro));

        var squadron = new Squadron([new CrewEventCue(100f, CrewEventKind.Chase, SquadSetup.WingmateSlot(1))], squad: squad);
        Assert.Equal(PilotId.Grizz, squadron.Cues[0].Who);
    }

    [Fact]
    public void TheShippedCampaign_WritesItsCrewEventsForSlots_SoAnySquadFitsThem()
    {
        Campaign campaign = DefaultCampaign.Create();

        Assert.DoesNotContain(CampaignValidator.Validate(campaign), issue => issue.Message.Contains("isn't one of the wingmates"));
        Assert.All(campaign.Levels.Values.SelectMany(l => l.Placements.CrewEvents),
            e => Assert.True(SquadSetup.IsSlot(new PilotId(e.Who)), $"crew event written for '{e.Who}', not a slot"));
    }
}