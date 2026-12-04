using System.Numerics;
using PolyGunner.Engine.Physics;
using PolyGunner.Game.Data;
using PolyGunner.Game.Enemies;
using PolyGunner.Game.Flight;
using PolyGunner.Game.World;

namespace PolyGunner.Tests.World;

public class MovingPropTests
{
    private static RailPath Straight() => new([new Vector3(0f, 8f, 0f), new Vector3(0f, 8f, -4000f)]);

    [Fact]
    public void RiseTower_SinksThenShootsUp_OnItsCycle()
    {
        Assert.Equal(Prop.SunkHeight, Prop.RiseHeight(0.1f), 3);
        Assert.Equal(1f, Prop.RiseHeight(0.6f), 3);
        Assert.Equal(Prop.SunkHeight, Prop.RiseHeight(0.95f), 3);
        Assert.InRange(Prop.RiseHeight(0.4f), Prop.SunkHeight, 1f);
    }

    [Fact]
    public void RiseTower_OnlyBlocksTheWay_WhileItsUp()
    {
        var tower = new Prop(PropKind.RiseTower, 100f, new Vector3(0f, 0f, -100f), 0f, new Vector3(5f, 18f, 5f)) { Period = 4f, Phase = 0f };
        var field = new PropField([tower]);
        var cruising = new Vector3(0f, 8f, -100f);

        Assert.False(field.TryCollide(cruising, 1f, 100f, out _, out _, time: 0.4f)); // sunk
        Assert.True(field.TryCollide(cruising, 1f, 100f, out _, out Prop posed, time: 2.4f)); // up
        Assert.Equal(18f, posed.Scale.Y, 2);
    }

    [Fact]
    public void CrossBar_SlidesAlongItsTravel()
    {
        var bar = new Prop(PropKind.CrossBar, 100f, new Vector3(0f, 8f, -100f), 0f, new Vector3(26f, 1.8f, 1.6f))
        {
            Travel = new Vector3(0f, 5f, 0f),
            Period = 4f,
        };

        Assert.Equal(8f, bar.At(0f).Position.Y, 3);
        Assert.Equal(13f, bar.At(1f).Position.Y, 3);
        Assert.Equal(3f, bar.At(3f).Position.Y, 3);
    }

    [Fact]
    public void StillProps_AreTheSameAtAnyTime()
    {
        var pillar = new Prop(PropKind.Pillar, 10f, Vector3.Zero, 0f, Vector3.One);
        Assert.Equal(pillar, pillar.At(12.3f));
        Assert.Equal(pillar.Model, pillar.ModelAt(12.3f));
    }

    [Fact]
    public void RiseTowerRows_AlwaysLeaveATowerDown()
    {
        List<Prop> towers = ZoneScatter.RiseTowers(Straight(), 200f, 800f, seed: 3, density: 1f, hasGround: true);
        Assert.NotEmpty(towers);

        foreach (IGrouping<float, Prop> row in towers.GroupBy(t => t.RailDistance))
        {
            for (float t = 0f; t < 8f; t += 0.05f)
            {
                Assert.Contains(row, tower => tower.At(t).Scale.Y < tower.Scale.Y * 0.5f);
            }
        }
    }

    [Fact]
    public void ZoneScatter_StaysInsideItsStretch_AndIsDeterministic()
    {
        RailPath rail = Straight();
        List<Prop> bars = ZoneScatter.CrossBars(rail, 1000f, 1500f, seed: 2, density: 1f);
        List<Prop> rocks = ZoneScatter.Asteroids(rail, 1000f, 1500f, seed: 2, density: 1f);

        Assert.NotEmpty(bars);
        Assert.NotEmpty(rocks);
        Assert.All(bars.Concat(rocks), p => Assert.InRange(p.RailDistance, 1000f, 1500f + 40f));
        Assert.Equal(rocks, ZoneScatter.Asteroids(rail, 1000f, 1500f, seed: 2, density: 1f));
    }
}

public class ScatterZoneTests
{
    private static LevelFile Level(params ScatterZone[] zones)
    {
        var level = new LevelFile
        {
            Rail = new RailData { ControlPoints = [new Vec3(0f, 8f, 0f), new Vec3(0f, 8f, -3000f)] },
        };
        level.Placements.Checkpoints.Goal = 2900f;
        level.Placements.ScatterZones.AddRange(zones);
        return level;
    }

    [Fact]
    public void AZone_OnlyFillsItsOwnStretch()
    {
        LevelFile level = Level(new ScatterZone { At = 1000f, Length = 500f, Kinds = [ScatterKind.Pillar, ScatterKind.RiseTower] });
        List<Prop> props = LevelBuilder.BuildProps(level, LevelBuilder.BuildRail(level));

        Assert.NotEmpty(props);
        Assert.All(props, p => Assert.InRange(p.RailDistance, 1000f, 1500f));
        Assert.Contains(props, p => p.Kind == PropKind.RiseTower);
    }

    [Fact]
    public void WholeLevelZone_MatchesTheOldScatter()
    {
        LevelFile level = Level(new ScatterZone { WholeLevel = true, Seed = 4 });
        RailPath rail = LevelBuilder.BuildRail(level);

        Assert.Equal(PropField.Scatter(rail, 4), LevelBuilder.BuildProps(level, rail));
    }

    [Fact]
    public void ArmadaZone_LinesTheRouteWithCapitalShips()
    {
        LevelFile level = Level(new ScatterZone { At = 800f, Length = 1200f, Kinds = [ScatterKind.Armada], Seed = 9 });
        List<Wave> waves = LevelBuilder.BuildWaves(level);

        Assert.True(waves.Count >= 5);
        Assert.All(waves, w => Assert.Equal(EnemyKind.CapitalShip, w.Kind));
        Assert.All(waves, w => Assert.True(MathF.Abs(w.Offset.X) > 15f)); // beside the flight path, not on it
        Assert.Contains(waves, w => w.Offset.X < 0f);
        Assert.Contains(waves, w => w.Offset.X > 0f);
    }

    [Fact]
    public void ABossLevel_KeepsItsArenaClear_AndRunsOnPastTheGoal()
    {
        LevelFile level = Level(new ScatterZone { WholeLevel = true, Kinds = [ScatterKind.Pillar, ScatterKind.Asteroids] });
        level.Boss = PirateStation.Id;
        LevelRuntime runtime = LevelBuilder.Build(level);

        Assert.True(runtime.Rail.Length > LevelBuilder.BuildRail(level).Length + 10000f);
        Assert.All(runtime.Props.Props, p => Assert.True(p.RailDistance <= level.Placements.Checkpoints.Goal + 40f));
    }
}
