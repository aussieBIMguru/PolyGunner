using System.Numerics;
using PolyGunner.Game.Data;
using PolyGunner.Game.Enemies;
using PolyGunner.Game.Flight;
using PolyGunner.Game.World;

namespace PolyGunner.Tests.Combat;

/// <summary>The rebalancing after Round 7: fair landmarks, a slower dino, a shorter Test Range.</summary>
public class BalanceTests
{
    private static readonly RailPath Straight = new([new Vector3(0f, 8f, 0f), new Vector3(0f, 8f, -6000f)]);

    /// <summary>Half the collision width of a boulder (its widest box is ±0.44 of its width).</summary>
    private static float BoulderHalf(Prop p) => p.Scale.X * 0.44f;

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    public void Boulders_InThePath_AlwaysLeaveAWideGap_AndSideRocksStayOutOfTheBox(int seed)
    {
        List<Prop> props = ZoneScatter.Boulders(Straight, 0f, 5000f, seed, 1f, hasGround: true);
        foreach (Prop rock in props.Where(p => p.Kind == PropKind.Boulder))
        {
            float x = rock.Position.X, half = BoulderHalf(rock);
            bool inPath = MathF.Abs(x) - half < 10f;
            if (!inPath)
            {
                continue;
            }

            // The open side, from the rock's edge to the far edge of the 20-wide box.
            float gap = 10f + (MathF.Abs(x) - half);
            Assert.True(gap >= 9f, $"Rock at x {x:0.0} (half {half:0.0}) leaves only {gap:0.0}.");
            Assert.True(MathF.Abs(x) > 3f, "A rock in the path sits off-centre.");
        }
    }

    [Fact]
    public void Skyscrapers_InThePath_SitOffCentre()
    {
        List<Prop> props = ZoneScatter.Skyscrapers(Straight, 0f, 5000f, 3, 1f, hasGround: true);
        List<Prop> inPath = [.. props.Where(p => MathF.Abs(p.Position.X) - (p.Scale.X * 0.5f) < 10f)];
        Assert.NotEmpty(inPath);
        Assert.All(inPath, p => Assert.True(MathF.Abs(p.Position.X) + 10f - (p.Scale.X * 0.5f) >= 9f));
    }

    [Fact]
    public void Dino_KeepsItsJawOpenForSeveralSeconds()
    {
        var world = Arena.World();
        var ship = new PlayerShip { GodMode = true };
        var dino = new Dino(new Vector3(0f, -8f + Dino.CentreHeight, 70f));
        world.Add(dino);

        int openSteps = 0;
        bool opened = false;
        for (int i = 0; i < 60 * 12 && !(opened && !dino.IsJawOpen); i++)
        {
            Arena.Run(world, ship, 1);
            if (dino.IsJawOpen)
            {
                opened = true;
                openSteps++;
            }
        }

        Assert.True(openSteps / 60f >= 3f, $"Open for {openSteps / 60f:0.00} s.");
        Assert.True(DinoMouth.MouthHealth <= 5);
    }

    [Fact]
    public void TestRange_IsShorter_AndNothingIsPlacedPastItsGoal()
    {
        LevelFile shipped = DefaultCampaign.Create().Levels[DefaultCampaign.TestRangeId];
        LevelFile original = DefaultCampaign.CreateTestRange();
        float goal = shipped.Placements.Checkpoints.Goal;

        Assert.True(goal <= original.Placements.Checkpoints.Goal * 0.8f);
        Assert.All(shipped.Placements.Waves, w => Assert.True(w.At < goal));
        Assert.All(shipped.Placements.CrewEvents, c => Assert.True(c.At < goal));
        Assert.True(shipped.Placements.Checkpoints.Midway < goal);
    }
}
