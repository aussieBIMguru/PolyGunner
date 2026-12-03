using System.Numerics;
using PolyGunner.Game.Flight;
using PolyGunner.Game.World;

namespace PolyGunner.Tests.Flight;

public class BoostMeterTests
{
    private const float Step = 1f / 60f;

    [Fact]
    public void Boost_FromFull_DrainsAndReportsBoost()
    {
        var meter = new BoostMeter();

        Assert.Equal(BoostMode.Boost, meter.Update(Step, boostHeld: true, brakeHeld: false));
        Assert.True(meter.Value < 1f);
    }

    [Fact]
    public void Boost_HeldUntilEmpty_StopsAndRecharges()
    {
        var meter = new BoostMeter { DurationSeconds = 0.5f };

        BoostMode last = BoostMode.Boost;
        for (int i = 0; i < 60; i++)
        {
            last = meter.Update(Step, true, false);
        }

        Assert.Equal(BoostMode.Cruise, last);
        Assert.True(meter.IsRecharging);
    }

    [Fact]
    public void Boost_ReleasedEarly_CannotReuseUntilFull()
    {
        var meter = new BoostMeter { RechargeSeconds = 1f };

        meter.Update(Step, true, false);
        meter.Update(Step, false, false); // release

        Assert.True(meter.IsRecharging);
        Assert.Equal(BoostMode.Cruise, meter.Update(Step, true, false));
    }

    [Fact]
    public void BothHeld_CancelOut()
    {
        var meter = new BoostMeter();

        Assert.Equal(BoostMode.Cruise, meter.Update(Step, true, true));
        Assert.Equal(1f, meter.Value);
    }

    [Fact]
    public void Recharge_ReachesFullAndBecomesUsable()
    {
        var meter = new BoostMeter { RechargeSeconds = 0.5f };
        meter.Update(Step, false, true);
        meter.Update(Step, false, false);

        for (int i = 0; i < 60; i++)
        {
            meter.Update(Step, false, false);
        }

        Assert.False(meter.IsRecharging);
        Assert.Equal(BoostMode.Brake, meter.Update(Step, false, true));
    }
}

public class BarrelRollTests
{
    private const float Step = 1f / 60f;

    [Fact]
    public void DoubleTapWithinWindow_StartsRoll()
    {
        var roll = new BarrelRoll();

        roll.Update(Step, leftPressed: false, rightPressed: true);
        for (int i = 0; i < 5; i++) roll.Update(Step, false, false);
        roll.Update(Step, false, true);

        Assert.True(roll.IsRolling);
        Assert.Equal(1, roll.Direction);
    }

    [Fact]
    public void SlowTaps_DoNotRoll()
    {
        var roll = new BarrelRoll();

        roll.Update(Step, true, false);
        for (int i = 0; i < 30; i++) roll.Update(Step, false, false); // 0.5 s later
        roll.Update(Step, true, false);

        Assert.False(roll.IsRolling);
    }

    [Fact]
    public void Roll_EndsAfterDuration_AndAngleReturnsToZero()
    {
        var roll = new BarrelRoll();
        Assert.True(roll.TryStart(-1));

        for (int i = 0; i < 60; i++) roll.Update(Step, false, false);

        Assert.False(roll.IsRolling);
        Assert.Equal(0f, roll.Angle);
    }

    [Fact]
    public void RightRoll_HasNegativeAngle()
    {
        var roll = new BarrelRoll();
        roll.TryStart(1);
        roll.Update(Step * 5, false, false);

        Assert.True(roll.Angle < 0f);
    }
}

public class PlayerShipTests
{
    private const float Step = 1f / 60f;

    [Fact]
    public void Cruise_AdvancesAlongRail()
    {
        var ship = new PlayerShip();

        for (int i = 0; i < 60; i++) ship.Update(Step, FlightControls.None);

        Assert.Equal(ship.Tuning.CruiseSpeed, ship.RailDistance, 1);
    }

    [Fact]
    public void Movement_IsClampedToScreenBox()
    {
        var ship = new PlayerShip();
        var controls = new FlightControls(new Vector2(1f, -1f), false, false, false, false, false, false);

        for (int i = 0; i < 600; i++) ship.Update(Step, controls);

        Assert.Equal(ship.Tuning.BoxHalfWidth, ship.Offset.X, 3);
        Assert.Equal(ship.Tuning.BoxMinY, ship.Offset.Y, 3);
    }

    [Fact]
    public void MovingRight_BanksRightWithNegativeRoll()
    {
        var ship = new PlayerShip();
        var controls = new FlightControls(Vector2.UnitX, false, false, false, false, false, false);

        for (int i = 0; i < 20; i++) ship.Update(Step, controls);

        Assert.True(ship.BankRoll < -0.1f);
    }

    [Fact]
    public void Hit_DamagesOnceThenInvulnerable()
    {
        var ship = new PlayerShip();

        Assert.True(ship.ApplyHit(Vector2.UnitY, 1f, 10f));
        Assert.False(ship.ApplyHit(Vector2.UnitY, 1f, 10f));
        Assert.Equal(ship.Tuning.MaxShield - 10f, ship.Shield);
    }

    [Fact]
    public void Hit_PushesShipAlongDirection()
    {
        var ship = new PlayerShip();

        ship.ApplyHit(new Vector2(-2f, 0f), 1.5f, 5f);

        Assert.Equal(-1.5f, ship.Offset.X, 4);
        Assert.True(ship.Velocity.X < 0f);
    }

    [Fact]
    public void ShieldDepleted_CountsCrashAndStartsGoingDown()
    {
        var ship = new PlayerShip(new FlightTuning { InvulnerableSeconds = 0f });

        ship.ApplyHit(Vector2.Zero, 0f, 150f);

        Assert.Equal(1, ship.Crashes);
        Assert.Equal(ShipState.Crashing, ship.State);
        Assert.True(ship.Events.HasFlag(ShipEvents.Crashed));
        Assert.Equal(0f, ship.Shield);
    }

    [Fact]
    public void Crash_BouncesOnTheGround_Explodes_ThenRespawns()
    {
        var ship = new PlayerShip();
        ship.ForceCrash();

        int bounces = 0, explosions = 0, respawns = 0;
        for (int i = 0; i < 60 * 12 && respawns == 0; i++)
        {
            ship.Update(1f / 60f, FlightControls.None, groundY: -8f);
            bounces += ship.Events.HasFlag(ShipEvents.Bounced) ? 1 : 0;
            explosions += ship.Events.HasFlag(ShipEvents.Exploded) ? 1 : 0;
            respawns += ship.Events.HasFlag(ShipEvents.Respawned) ? 1 : 0;

            Assert.True(ship.Offset.Y - ship.Tuning.CollisionRadius >= -8.001f, "The wreck went through the ground");
        }

        Assert.Equal(ship.Tuning.CrashBounces, bounces);
        Assert.Equal(1, explosions);
        Assert.Equal(1, respawns);
        Assert.True(ship.IsFlying);
        Assert.True(ship.IsInvulnerable);
        Assert.Equal(ship.Tuning.MaxShield, ship.Shield);
    }

    [Fact]
    public void Crash_WithNoGround_StillExplodes()
    {
        var ship = new PlayerShip();
        ship.ForceCrash();

        bool exploded = false;
        for (int i = 0; i < 60 * 5 && !exploded; i++)
        {
            ship.Update(1f / 60f, FlightControls.None);
            exploded = ship.Events.HasFlag(ShipEvents.Exploded);
        }

        Assert.True(exploded);
        Assert.Equal(ShipState.Wrecked, ship.State);
    }

    [Fact]
    public void CrashingShip_IgnoresHitsAndKeepsMovingAlongTheRail()
    {
        var ship = new PlayerShip();
        ship.ForceCrash();
        float distance = ship.RailDistance;

        Assert.False(ship.ApplyHit(Vector2.UnitY, 1f, 50f));
        ship.Update(0.1f, FlightControls.None);

        Assert.True(ship.RailDistance > distance);
        Assert.Equal(1, ship.Crashes);
    }

    [Fact]
    public void GodMode_TakesNoDamage()
    {
        var ship = new PlayerShip { GodMode = true };

        ship.ApplyHit(Vector2.UnitY, 0f, 50f);

        Assert.Equal(ship.Tuning.MaxShield, ship.Shield);
    }
}

public class RailPathTests
{
    [Fact]
    public void StraightRail_LengthMatchesDistance()
    {
        var rail = new RailPath([Vector3.Zero, new Vector3(0f, 0f, -100f), new Vector3(0f, 0f, -200f)]);

        Assert.Equal(200f, rail.Length, 1);
    }

    [Fact]
    public void StraightRail_FrameAlignsWithWorld()
    {
        var rail = new RailPath([Vector3.Zero, new Vector3(0f, 0f, -100f)]);

        RailFrame frame = rail.Evaluate(50f);

        Assert.True(Vector3.Dot(frame.Forward, -Vector3.UnitZ) > 0.999f);
        Assert.True(Vector3.Dot(frame.Right, Vector3.UnitX) > 0.999f);
        Assert.True(Vector3.Dot(frame.Up, Vector3.UnitY) > 0.999f);
        Assert.Equal(-50f, frame.Position.Z, 2);
    }

    [Fact]
    public void TestCourse_FramesAreOrthonormalEverywhere()
    {
        RailPath rail = RailPath.CreateTestCourse();

        for (float d = 0f; d <= rail.Length; d += rail.Length / 50f)
        {
            RailFrame f = rail.Evaluate(d);
            Assert.InRange(f.Forward.Length(), 0.999f, 1.001f);
            Assert.InRange(f.Right.Length(), 0.999f, 1.001f);
            Assert.InRange(f.Up.Length(), 0.999f, 1.001f);
            Assert.InRange(Vector3.Dot(f.Forward, f.Right), -0.001f, 0.001f);
            Assert.InRange(Vector3.Dot(f.Forward, f.Up), -0.001f, 0.001f);
            Assert.True(f.Up.Y > 0.9f, $"Rail up should stay near world up at {d}");
        }
    }

    [Fact]
    public void TestCourse_IsAboutFiveMinutesAtCruise()
    {
        float seconds = RailPath.CreateTestCourse().Length / new FlightTuning().CruiseSpeed;

        Assert.InRange(seconds, 240f, 360f);
    }

    [Fact]
    public void ToMatrix_MapsLocalAxesToFrame()
    {
        RailFrame frame = RailPath.CreateTestCourse().Evaluate(3000f);
        Matrix4x4 m = frame.ToMatrix();

        Vector3 localForward = Vector3.TransformNormal(-Vector3.UnitZ, m);
        Vector3 origin = Vector3.Transform(Vector3.Zero, m);

        Assert.True(Vector3.Dot(localForward, frame.Forward) > 0.999f);
        Assert.True(Vector3.Distance(origin, frame.Position) < 0.001f);
    }
}

public class PropFieldTests
{
    [Fact]
    public void Generate_IsDeterministic()
    {
        RailPath rail = RailPath.CreateTestCourse();

        PropField a = PropField.GenerateTestCourse(rail, seed: 7);
        PropField b = PropField.GenerateTestCourse(rail, seed: 7);

        Assert.Equal(a.Props.Count, b.Props.Count);
        Assert.Equal(a.Props[100], b.Props[100]);
    }

    [Fact]
    public void Range_ReturnsOnlyPropsInDistanceBand()
    {
        PropField field = PropField.GenerateTestCourse(RailPath.CreateTestCourse());

        ReadOnlySpan<Prop> range = field.Range(1000f, 1200f);

        Assert.True(range.Length > 0);
        foreach (Prop p in range)
        {
            Assert.InRange(p.RailDistance, 1000f, 1200f);
        }
    }

    [Fact]
    public void ArchOpening_IsClearAtCruiseHeight()
    {
        RailPath rail = RailPath.CreateTestCourse();
        PropField field = PropField.GenerateTestCourse(rail);
        float radius = new FlightTuning().CollisionRadius;

        Prop arch = field.Props.First(p => p.Kind == PropKind.Arch);
        Vector3 railPoint = rail.Evaluate(arch.RailDistance).Position;

        Assert.False(field.TryCollide(railPoint, radius, arch.RailDistance, out _, out _));
    }

    [Fact]
    public void LowBlock_IsClearAtCruiseHeight_ButHitWhenDiving()
    {
        RailPath rail = RailPath.CreateTestCourse();
        PropField field = PropField.GenerateTestCourse(rail);
        float radius = new FlightTuning().CollisionRadius;

        Prop block = field.Props.First(p => p.Kind == PropKind.Block);
        RailFrame frame = rail.Evaluate(block.RailDistance);
        Vector3 overBlock = new(block.Position.X, frame.Position.Y, block.Position.Z);
        Vector3 diving = overBlock with { Y = block.Scale.Y * 0.5f };

        Assert.False(field.TryCollide(overBlock, radius, block.RailDistance, out _, out _));
        Assert.True(field.TryCollide(diving, radius, block.RailDistance, out _, out _));
    }
}
