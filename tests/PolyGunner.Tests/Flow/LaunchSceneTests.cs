using System.Numerics;
using PolyGunner.Game.Crew;
using PolyGunner.Game.Data;
using PolyGunner.Game.Meshes;
using PolyGunner.Game.Scenes;

namespace PolyGunner.Tests.Flow;

/// <summary>The hangar scramble before the first mission.</summary>
public class LaunchSceneTests
{
    private static float ExitTime(int ship)
    {
        float t = 0f;
        while (t < LaunchScene.MaxSeconds && LaunchScene.ShipPosition(ship, t).Z > -HangarBayMeshes.Length)
        {
            t += 1f / 60f;
        }

        return t;
    }

    [Fact]
    public void TheSquadLiftsOff_TaxisInFormation_AndTheLeadIsAtTheBack()
    {
        Vector3 onDeck = LaunchScene.ShipPosition(0, 0f);
        Vector3 hovering = LaunchScene.ShipPosition(0, 4f);
        Assert.True(hovering.Y > onDeck.Y + 2f);
        Assert.True(hovering.Z < onDeck.Z);

        for (int i = 1; i <= 3; i++)
        {
            Assert.True(LaunchScene.ShipPosition(i, 5f).Z < LaunchScene.ShipPosition(0, 5f).Z, $"Wingmate {i} flies ahead of the lead.");
        }
    }

    [Fact]
    public void TheWingmatesBoostOutFirst_ThenTheLead_AndTheDoorsAreOpenInTime()
    {
        float lead = ExitTime(0);
        for (int i = 1; i <= 3; i++)
        {
            Assert.True(LaunchScene.BoostTime(i) < LaunchScene.BoostTime(0));
            float exit = ExitTime(i);
            Assert.True(exit < lead, $"Wingmate {i} leaves at {exit:0.0} s, the lead at {lead:0.0} s.");
            Assert.Equal(1f, LaunchScene.DoorOpenness(exit - 0.5f), 2);
        }

        Assert.True(lead < LaunchScene.MaxSeconds - 1f);
        Assert.InRange(LaunchScene.LeadExitTime(), lead - 0.1f, lead + 0.1f);
    }

    [Fact]
    public void WithoutInput_ItEndsOnItsOwn_AfterTheLeadIsOut_AndTheSquadCallsIn()
    {
        var scene = new LaunchScene(SquadSetup.Default, sounds: null);
        bool heardLead = false;
        while (!scene.IsDone && scene.Time < LaunchScene.MaxSeconds + 1f)
        {
            scene.Step(1f / 60f, skipPressed: false);
            heardLead |= scene.Comms.Current?.Speaker == SquadSetup.Default.Lead;
        }

        Assert.True(scene.IsDone);
        Assert.True(scene.Time >= LaunchScene.LeadExitTime() - 4f / 60f);
        Assert.True(heardLead);
    }

    [Fact]
    public void Fire_SkipsStraightToTheFlash()
    {
        var scene = new LaunchScene(SquadSetup.Default, sounds: null);
        scene.Step(1f, skipPressed: false);
        scene.Step(1f / 60f, skipPressed: true);
        for (int i = 0; i < 40 && !scene.IsDone; i++)
        {
            scene.Step(1f / 60f, skipPressed: false);
        }

        Assert.True(scene.IsDone);
        Assert.True(scene.Time < 2f);
    }

    [Fact]
    public void TheCampaign_HasTheLaunchOnByDefault()
    {
        Assert.True(new CampaignSettings().LaunchSequence);
        Assert.True(DefaultCampaign.Create().Info.Settings.LaunchSequence);
    }
}
