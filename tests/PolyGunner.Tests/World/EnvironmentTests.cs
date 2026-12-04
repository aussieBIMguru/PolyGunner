using PolyGunner.Game.Data;
using PolyGunner.Game.Flight;
using PolyGunner.Game.Meshes;
using PolyGunner.Game.World;

namespace PolyGunner.Tests.World;

public class StarfieldTests
{
    [Fact]
    public void Stars_RecycleAsThePlayerFlies_AndTheCountNeverChanges()
    {
        var field = new Starfield(new StarsData { Density = 1f, Layers = 3 });
        int count = field.Stars.Count;
        Assert.Equal(300, count);

        for (float distance = 0f; distance < 5000f; distance += 7f)
        {
            field.Update(distance);
            Assert.Equal(count, field.Stars.Count);
            Assert.All(field.Stars, s => Assert.True(s.Position.Z >= distance - Starfield.Behind - 0.01f, "A star was left behind"));
        }
    }

    [Fact]
    public void JumpingBack_BringsEveryStarAroundThePlayer()
    {
        var field = new Starfield(new StarsData { Density = 0.5f, Layers = 2 }, playerDistance: 4000f);
        field.Update(100f);

        Assert.All(field.Stars, s => Assert.InRange(s.Position.Z, 100f - Starfield.Behind, 100f + 400f));
    }

    [Fact]
    public void Density_IsCappedPerLayer()
    {
        var field = new Starfield(new StarsData { Density = 50f, Layers = 1 });

        Assert.Equal(Starfield.MaxPerLayer, field.Stars.Count);
    }
}

public class CloudFieldTests
{
    [Fact]
    public void TheSameStretch_AlwaysHasTheSameClouds()
    {
        var clouds = new CloudField(new CloudsData { Density = 0.7f }, seed: 4);

        List<Cloud> first = [.. clouds.Range(1000f, 1600f)];
        List<Cloud> again = [.. clouds.Range(1000f, 1600f)];

        Assert.NotEmpty(first);
        Assert.Equal(first, again);
    }

    [Fact]
    public void Drift_WrapsWithinTheLateralRange()
    {
        var clouds = new CloudField(new CloudsData { Density = 1f, Drift = 30f });
        Cloud cloud = clouds.Range(0f, 300f).First();

        for (float t = 0f; t < 120f; t += 0.7f)
        {
            Assert.InRange(clouds.LateralAt(cloud, t), -CloudField.LateralRange, CloudField.LateralRange);
        }
    }

    [Fact]
    public void NoDensity_NoClouds()
    {
        var clouds = new CloudField(new CloudsData { Density = 0f });

        Assert.Empty(clouds.Range(0f, 5000f));
    }
}

public class GroundPatternTests
{
    [Theory]
    [InlineData(GroundPattern.Checker)]
    [InlineData(GroundPattern.Stripes)]
    [InlineData(GroundPattern.Grid)]
    [InlineData(GroundPattern.Patchwork)]
    [InlineData(GroundPattern.Rows)]
    [InlineData(GroundPattern.Water)]
    [InlineData(GroundPattern.Cracks)]
    [InlineData(GroundPattern.Plates)]
    [InlineData(GroundPattern.Flat)]
    public void EveryPattern_BuildsAPatchThatSnapsToItsRepeat(GroundPattern pattern)
    {
        var ground = new GroundData { Pattern = pattern, Colours = ["#102030", "#405060", "#708090"], PatternScale = 15f };

        GroundPatch patch = GroundMeshes.Build(ground);

        Assert.True(patch.Mesh.TriangleCount > 0);
        Assert.Equal(GroundMeshes.Period(pattern) * 15f, patch.Snap);
        Assert.Equal(pattern == GroundPattern.Water, patch.Shimmer is not null);

        // The patch has to reach past the pop-in distance in every direction, wherever the camera is within a snap step.
        Assert.True(patch.Reach >= GroundMeshes.DefaultReach, $"Only {patch.Reach} units of ground ahead in the worst case");
        Assert.True(patch.Mesh.TriangleCount < 20000, "Ground patch is over the polygon budget");
    }

    [Fact]
    public void AnUnreadableColour_ShowsAsMagenta_RatherThanFailing()
    {
        var colours = GroundMeshes.Colours(["#zzzzzz"]);

        Assert.Equal(2, colours.Length);
        Assert.Equal(1f, colours[0].X);
        Assert.Equal(0f, colours[0].Y);
    }
}

public class SpaceLevelTests
{
    [Fact]
    public void ASpaceLevel_HasNoGround_InTheBuiltRuntime()
    {
        Campaign campaign = DefaultCampaign.Create();
        LevelFile veil = campaign.Levels[DefaultCampaign.VeilNebulaId];

        Assert.False(LevelBuilder.Build(veil).HasGround);
        Assert.True(LevelBuilder.Build(campaign.Levels[DefaultCampaign.TestRangeId]).HasGround);
    }

    [Fact]
    public void WithNoGround_ACrashTumblesAndExplodes_WithoutBouncing()
    {
        var ship = new PlayerShip(new FlightTuning { CrashMaxSeconds = 1.5f });
        ship.ForceCrash();

        bool bounced = false;
        float time = 0f;
        while (ship.State != ShipState.Wrecked && time < 3f)
        {
            ship.Update(1f / 60f, FlightControls.None);
            bounced |= ship.Events.HasFlag(ShipEvents.Bounced);
            time += 1f / 60f;
        }

        Assert.Equal(ShipState.Wrecked, ship.State);
        Assert.InRange(time, 1.4f, 1.6f);
        Assert.False(bounced);
    }

    [Theory]
    [InlineData(EnvironmentPreset.Space)]
    [InlineData(EnvironmentPreset.DeepSpaceNebula)]
    [InlineData(EnvironmentPreset.AsteroidField)]
    public void SpacePresets_HaveNoGround_AndSomethingToShowMovement(EnvironmentPreset preset)
    {
        EnvironmentData environment = EnvironmentPresets.Create(preset);

        Assert.Equal(GroundMode.None, environment.Ground.Mode);
        Assert.True(environment.Stars is not null || environment.Backdrop.Count > 0);
    }
}
