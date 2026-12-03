using System.Numerics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Enemies;
using PolyGunner.Game.Flight;

namespace PolyGunner.Tests.Combat;

public class ChaserTests
{
    private static readonly FlightControls Brake = new(Vector2.Zero, false, true, false, false, false, false);
    private static readonly FlightControls Boost = new(Vector2.Zero, true, false, false, false, false, false);

    /// <summary>A chaser spawned behind a god-mode ship, run until it has settled on the tail.</summary>
    private static (CombatWorld World, PlayerShip Ship, Chaser Chaser) Tailed()
    {
        CombatWorld world = Arena.World([new Wave(0f, EnemyKind.Chaser) { Ahead = -45f }]);
        var ship = new PlayerShip { GodMode = true };
        Arena.Run(world, ship, 60 * 6);
        return (world, ship, Assert.IsType<Chaser>(Assert.Single(world.Enemies)));
    }

    private static void Fly(CombatWorld world, PlayerShip ship, FlightControls controls, float seconds, Action? each = null)
    {
        for (int i = 0; i < (int)(seconds * 60f); i++)
        {
            ship.Update(Arena.Step, controls);
            world.Update(Arena.Step, ship, false);
            each?.Invoke();
        }
    }

    [Fact]
    public void Chaser_ClosesFromBehind_AndSitsOnTheTail()
    {
        (CombatWorld world, PlayerShip ship, Chaser chaser) = Tailed();

        Assert.Equal(ChaserState.Tailing, chaser.State);
        float behind = ship.RailDistance - chaser.Position.Z;
        Assert.InRange(behind, Chaser.TailDistance - 3f, Chaser.TailDistance + 3f);
        Assert.Contains(world.ChasersBehind, c => c == chaser);
    }

    [Fact]
    public void Chaser_WarnsThenFiresForward_FromBehind()
    {
        (CombatWorld world, PlayerShip ship, _) = Tailed();
        world.Sounds.Clear();

        Fly(world, ship, FlightControls.None, 2.5f);

        Assert.True(world.Sounds.Contains(Sfx.TailLock));
        Assert.True(world.Sounds.Contains(Sfx.EnemyShot));
    }

    [Fact]
    public void Braking_MakesTheChaserOvershoot_IntoView()
    {
        (CombatWorld world, PlayerShip ship, Chaser chaser) = Tailed();
        bool overshootReported = false;
        float furthestAhead = float.NegativeInfinity;

        Fly(world, ship, Brake, 1.6f, () => overshootReported |= world.LastStep.Chasers.HasFlag(ChaserEvents.Overshot));
        Fly(world, ship, FlightControls.None, 1.5f, () =>
        {
            overshootReported |= world.LastStep.Chasers.HasFlag(ChaserEvents.Overshot);
            furthestAhead = MathF.Max(furthestAhead, chaser.Position.Z - ship.RailDistance);
        });

        Assert.True(overshootReported);
        Assert.Equal(1, chaser.Overshoots);
        Assert.True(furthestAhead > 5f, $"Only got {furthestAhead:0.0} ahead");
        Assert.Empty(world.ChasersBehind);
    }

    [Fact]
    public void OvershotChaser_SlipsBackBehind_IfNotShot()
    {
        (CombatWorld world, PlayerShip ship, Chaser chaser) = Tailed();

        Fly(world, ship, Brake, 1.6f);
        Fly(world, ship, FlightControls.None, 12f);

        Assert.True(chaser.IsActive);
        Assert.Equal(ChaserState.Tailing, chaser.State);
    }

    [Fact]
    public void Cruising_NeverOvershoots()
    {
        (CombatWorld world, PlayerShip ship, Chaser chaser) = Tailed();

        Fly(world, ship, FlightControls.None, 10f);

        Assert.Equal(0, chaser.Overshoots);
    }

    [Fact]
    public void Boosting_LeavesTheChaserBehind_ForGood()
    {
        (CombatWorld world, PlayerShip ship, Chaser chaser) = Tailed();

        // Boost, let the meter refill, boost again.
        Fly(world, ship, Boost, 1.6f);
        Fly(world, ship, FlightControls.None, 2.5f);
        Fly(world, ship, Boost, 1.6f);
        Fly(world, ship, FlightControls.None, 2f);

        Assert.False(chaser.IsActive);
        Assert.Equal(0, world.Hits);
    }
}

public class EvasionTests
{
    [Fact]
    public void Weaver_InTheLineOfFire_DodgesWhenThePlayerShoots()
    {
        // Same weaver twice: once with the trigger held, once without; the shot-at one should end up elsewhere.
        static float FinalX(bool firing)
        {
            CombatWorld world = Arena.World(tuning: new WeaponTuning { LaserDamage = 0 });
            var ship = new PlayerShip { GodMode = true };
            var weaver = new Weaver(new Vector3(0f, 0f, 90f));
            world.Add(weaver);
            Arena.Run(world, ship, 40, firing ? Arena.Tap(6) : null);
            return weaver.Position.X;
        }

        Assert.True(MathF.Abs(FinalX(true) - FinalX(false)) > 1f);
    }

    [Fact]
    public void LeadingShot_AimsAheadOfAMovingPlayer()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip { GodMode = true };
        var right = new FlightControls(Vector2.UnitX, false, false, false, false, false, false);

        // Get the ship sliding right, then fire a gunner dart's leading shot at it from straight ahead.
        for (int i = 0; i < 30; i++)
        {
            ship.Update(Arena.Step, right);
            world.Update(Arena.Step, ship, false);
        }

        world.Add(new Dart(new Vector3(ship.Offset.X - 1f, ship.Offset.Y, ship.RailDistance + 60f), 1f, gunner: true));
        world.Update(Arena.Step, ship, false);

        Projectile shot = Assert.Single(world.Projectiles.Active.ToArray(), p => p.Owner == ProjectileOwner.Enemy);
        Assert.True(shot.Velocity.X > 1f, "Expected the shot to lead to the right");
    }
}
