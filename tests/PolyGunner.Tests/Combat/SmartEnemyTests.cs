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

        Assert.Equal(TailState.Tailing, chaser.State);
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
    public void FullBrake_PutsTheChaserWellAhead_InTheReticleLane_ForThreeSeconds()
    {
        (CombatWorld world, PlayerShip ship, Chaser chaser) = Tailed();
        bool overshootReported = false;
        float inLane = 0f;
        float longestInLane = 0f;
        float furthestAhead = float.NegativeInfinity;
        string trace = string.Empty;

        void Measure()
        {
            overshootReported |= world.LastStep.Chasers.HasFlag(ChaserEvents.Overshot);
            float ahead = chaser.Position.Z - ship.RailDistance;
            if (ahead > furthestAhead)
            {
                trace = $"ahead {ahead:0.0} dx {chaser.Position.X - ship.Offset.X:0.0} dy {chaser.Position.Y - ship.Offset.Y:0.0} {chaser.State} active {chaser.IsActive}";
            }

            furthestAhead = MathF.Max(furthestAhead, ahead);
            bool lane = ahead >= 25f &&
                        MathF.Abs(chaser.Position.X - ship.Offset.X) < 5f &&
                        MathF.Abs(chaser.Position.Y - ship.Offset.Y) < 5f;
            inLane = lane ? inLane + Arena.Step : 0f;
            longestInLane = MathF.Max(longestInLane, inLane);
        }

        Fly(world, ship, Brake, 1.6f, Measure);
        Fly(world, ship, FlightControls.None, 6f, Measure);

        Assert.True(overshootReported);
        Assert.Equal(1, chaser.Overshoots);
        Assert.True(furthestAhead >= 25f, $"Only got {furthestAhead:0.0} ahead");
        Assert.True(longestInLane >= 3f, $"Only {longestInLane:0.0} s in the lane; furthest: {trace}");
    }

    [Fact]
    public void OvershotChaser_SlipsBackBehind_IfNotShot()
    {
        (CombatWorld world, PlayerShip ship, Chaser chaser) = Tailed();

        Fly(world, ship, Brake, 1.6f);
        Fly(world, ship, FlightControls.None, 14f);

        Assert.True(chaser.IsActive);
        Assert.Equal(TailState.Tailing, chaser.State);
    }

    [Fact]
    public void HittingAChaser_MakesItVeerOff_ThenComeBackRound()
    {
        (CombatWorld world, PlayerShip ship, Chaser chaser) = Tailed();
        bool veered = false;
        bool backOnTail = false;

        chaser.TakeDamage(1);
        Fly(world, ship, FlightControls.None, 8f, () =>
        {
            veered |= world.LastStep.Chasers.HasFlag(ChaserEvents.VeeredOff);
            backOnTail |= veered && world.LastStep.Chasers.HasFlag(ChaserEvents.OnTail);
        });

        Assert.True(veered);
        Assert.True(backOnTail);
        Assert.Equal(1, chaser.Behaviour.Veers);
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

/// <summary>The tail state machine on its own: a player flying straight at a steady speed.</summary>
public class TailBehaviourTests
{
    private const float Step = 1f / 60f;

    private sealed class Sim
    {
        public TailBehaviour Behaviour { get; }
        public Vector3 Position;
        public Vector3 Player;
        public float PlayerSpeed = 40f;
        public BoostMode Boost = BoostMode.Cruise;
        public List<(TailState From, TailState To)> Transitions { get; } = [];

        public Sim(float behind = 45f, TailTuning? tuning = null)
        {
            Behaviour = new TailBehaviour(tuning: tuning) { };
            Behaviour.OnTransition = (from, to) => Transitions.Add((from, to));
            Position = new Vector3(0f, 0f, -behind);
        }

        public TailOutput Run(float seconds, bool hitFirst = false)
        {
            TailOutput last = default;
            for (int i = 0; i < (int)(seconds * 60f); i++)
            {
                Player += new Vector3(0f, 0f, PlayerSpeed * Step);
                last = Behaviour.Update(Step, new TailInput(Position, Player, PlayerSpeed, Boost, hitFirst && i == 0));
                Position += last.Velocity * Step;
            }

            return last;
        }

        public float Ahead => Position.Z - Player.Z;
    }

    [Fact]
    public void Approach_ThenTailing_AndMayFireOnlyOnTheTail()
    {
        var sim = new Sim();
        TailOutput approaching = sim.Run(0.1f);
        Assert.Equal(TailState.Approach, sim.Behaviour.State);
        Assert.False(approaching.MayFire);

        TailOutput tailing = sim.Run(5f);
        Assert.Equal(TailState.Tailing, sim.Behaviour.State);
        Assert.True(tailing.MayFire);
        Assert.Contains((TailState.Approach, TailState.Tailing), sim.Transitions);
    }

    [Fact]
    public void Tailing_Brake_Overshot_ThenReacquire_ThenTailing()
    {
        var sim = new Sim();
        sim.Run(5f);

        sim.Boost = BoostMode.Brake;
        sim.PlayerSpeed = 20f;
        sim.Run(1f);
        Assert.Equal(TailState.Overshot, sim.Behaviour.State);

        sim.Boost = BoostMode.Cruise;
        sim.PlayerSpeed = 40f;
        sim.Run(6f);
        Assert.Contains((TailState.Overshot, TailState.Reacquire), sim.Transitions);

        sim.Run(8f);
        Assert.Equal(TailState.Tailing, sim.Behaviour.State);
        Assert.Contains((TailState.Reacquire, TailState.Tailing), sim.Transitions);
    }

    [Fact]
    public void Hit_VeerOff_LeavesTheLane_ThenReacquires()
    {
        var sim = new Sim();
        sim.Run(5f);

        sim.Run(0.6f, hitFirst: true);
        Assert.Equal(TailState.VeerOff, sim.Behaviour.State);
        Vector2 offset = new(sim.Position.X - sim.Player.X, sim.Position.Y - sim.Player.Y);
        Assert.True(offset.Length() > 5f, $"Only {offset.Length():0.0} out of the lane");

        sim.Run(sim.Behaviour.Tuning.ReacquireDelay);
        Assert.Contains((TailState.VeerOff, TailState.Reacquire), sim.Transitions);

        sim.Run(8f);
        Assert.Equal(TailState.Tailing, sim.Behaviour.State);
    }

    [Fact]
    public void HitWhileOvershot_AlsoVeersOff()
    {
        var sim = new Sim();
        sim.Run(5f);
        sim.Boost = BoostMode.Brake;
        sim.PlayerSpeed = 20f;
        sim.Run(1f);
        sim.Boost = BoostMode.Cruise;

        sim.Run(0.1f, hitFirst: true);
        Assert.Contains((TailState.Overshot, TailState.VeerOff), sim.Transitions);
    }

    [Fact]
    public void GivesUp_AfterTheGiveUpTime()
    {
        var sim = new Sim(tuning: new TailTuning { GiveUpTime = 6f });
        sim.Run(7f);
        Assert.Equal(TailState.Disengage, sim.Behaviour.State);
        Assert.Contains((TailState.Tailing, TailState.Disengage), sim.Transitions);
    }

    [Fact]
    public void Boosting_Away_Disengages()
    {
        var sim = new Sim();
        sim.Run(5f);
        sim.PlayerSpeed = 75f;
        sim.Boost = BoostMode.Boost;
        sim.Run(3f);
        Assert.Equal(TailState.Disengage, sim.Behaviour.State);
    }

    [Fact]
    public void ReacquireTooFarBehind_Disengages()
    {
        var sim = new Sim();
        sim.Run(5f);
        sim.Behaviour.ForceState(TailState.Reacquire);
        sim.Position = sim.Player + new Vector3(0f, 0f, -60f);
        sim.Run(0.1f);
        Assert.Equal(TailState.Disengage, sim.Behaviour.State);
    }
}

public class BanditVeerTests
{
    [Fact]
    public void RescuePursuer_HitButNotKilled_VeersOffThenReturnsToItsGoal()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip { GodMode = true };
        var bandit = new Bandit(new Vector3(0f, 2f, 30f), new Vector3(0f, 0f, 40f), health: 3) { VeersWhenHit = true };
        bandit.Goal = bandit.Position;
        bandit.GoalVelocity = new Vector3(0f, 0f, 40f);
        world.Add(bandit);

        Arena.Run(world, ship, 10);
        bandit.TakeDamage(1);
        Arena.Run(world, ship, 2);
        Assert.True(bandit.IsVeering);

        for (int i = 0; i < 60 * 3; i++)
        {
            bandit.Goal = new Vector3(0f, 2f, ship.RailDistance + 30f); // the rescue event keeps moving its goal
            Arena.Run(world, ship, 1);
        }

        Assert.True(bandit.IsActive);
        Assert.False(bandit.IsVeering);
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
