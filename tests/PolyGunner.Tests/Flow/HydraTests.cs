using System.Numerics;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Data;
using PolyGunner.Game.Enemies;
using PolyGunner.Game.Flight;
using PolyGunner.Game.Flow;
using PolyGunner.Game.Meshes;
using PolyGunner.Game.World;
using PolyGunner.Tests.Combat;

namespace PolyGunner.Tests.Flow;

/// <summary>Runs the Hydra through its fight in a bare world (no scenery collisions, an invulnerable ship).</summary>
public class HydraTests
{
    private sealed class Fight
    {
        public required BossFight Boss { get; init; }

        public required CombatWorld World { get; init; }

        public required PlayerShip Ship { get; init; }

        public HashSet<string> Callouts { get; } = [];

        public BossEvents Events { get; private set; }

        public Hydra Hydra => (Hydra)Boss.Boss!;

        public Vector3 Player => RailSpace.Of(Ship);

        public void Step(int steps = 1)
        {
            for (int i = 0; i < steps; i++)
            {
                Ship.Update(Arena.Step, FlightControls.None);
                World.Update(Arena.Step, Ship, false);
                Events |= Boss.Update(Arena.Step, World, Ship, squad: null);
                foreach (BossCallout callout in Boss.Callouts)
                {
                    Callouts.Add(callout.Text);
                }
            }
        }

        /// <summary>Steps until <paramref name="done"/> holds, or fails after <paramref name="seconds"/>.</summary>
        public void Until(Func<bool> done, float seconds)
        {
            for (int i = 0; i < seconds * 60f; i++)
            {
                if (done())
                {
                    return;
                }

                Step();
            }

            Assert.Fail($"Not reached within {seconds} s.");
        }

        public bool AnyLava()
        {
            for (int i = 0; i < World.Projectiles.Count; i++)
            {
                if (World.Projectiles[i].Kind == ProjectileKind.EnemyLava)
                {
                    return true;
                }
            }

            return false;
        }
    }

    private static Fight Start(bool ground = true)
    {
        var world = new CombatWorld(new RailPath([new Vector3(0f, 8f, 0f), new Vector3(0f, 8f, -40000f)]), new PropField([]), [])
        {
            HasGround = ground,
        };
        var ship = new PlayerShip { GodMode = true, IsUntouchable = true };
        var fight = new Fight { Boss = new BossFight(Hydra.Id), World = world, Ship = ship };
        Assert.Equal(BossEvents.Started, fight.Boss.Start(world, ship));
        fight.Step(2);
        return fight;
    }

    [Fact]
    public void Hydra_IsInTheCatalog_AndStartsWithAFullBar()
    {
        Assert.True(BossCatalog.HasBoss(Hydra.Id));
        Fight fight = Start();
        Assert.Equal("HYDRA", fight.Boss.Name);
        Assert.Equal(1f, fight.Boss.HealthFraction, 2);
        Assert.False(fight.Boss.IsVulnerableNow);
        Assert.NotNull(Game.Audio.MusicTracks.BossThemeFor(Hydra.Id));
        Assert.Equal(Hydra.HeadCount, fight.World.Enemies.Count(e => e is HydraHead));
        Assert.Single(fight.World.Enemies.OfType<HydraTail>());
        Assert.Single(fight.World.Enemies.OfType<HydraWeakPoint>());
    }

    [Fact]
    public void OverTime_ItHops_Lunges_SpitsLava_SweepsItsTail_AndTurnsToShowItsBack()
    {
        Fight fight = Start();
        Hydra hydra = fight.Hydra;
        bool lunged = false, spat = false, tailCrossed = false, tailHitAbove = false, backTurned = false, hurtWhileShut = false;

        fight.Until(
            () =>
            {
                Vector3 player = fight.Player;
                lunged |= hydra.Heads.Any(h => h.IsStriking && h.Position.Z - player.Z < 8f);
                spat |= fight.AnyLava();

                if (hydra.Tail is { IsSweeping: true } tail)
                {
                    // At the player's depth the tail passes through the sweep height, never well above it.
                    tailCrossed |= tail.TouchesPlayer(player with { Y = hydra.TailHeight }, 0.9f);
                    tailHitAbove |= tail.TouchesPlayer(player with { Y = hydra.TailHeight + 3.5f }, 0.9f);
                }

                if (hydra.WeakPoint is { } weakPoint && !weakPoint.IsOpen)
                {
                    int before = weakPoint.Health;
                    hurtWhileShut |= weakPoint.TakeDamage(1) || weakPoint.Health != before;
                }

                backTurned |= hydra.State == HydraState.Exposed && fight.Boss.IsVulnerableNow && MathF.Cos(hydra.Yaw) < -0.9f;
                return hydra.Hops > 0 && lunged && spat && tailCrossed && backTurned;
            },
            seconds: 120f);

        Assert.True(hydra.Lunges > 0);
        Assert.True(hydra.TailSweeps > 0);
        Assert.False(tailHitAbove, "the tail can be cleared by flying over it");
        Assert.False(hurtWhileShut, "the back is armoured until it turns tail");
        Assert.Equal(1f, fight.Boss.HealthFraction, 2);
        Assert.Contains("WARNING  TAIL", fight.Callouts);
        Assert.Contains("WEAK POINT EXPOSED - FIRE!", fight.Callouts);
    }

    [Fact]
    public void ShootingARearingHead_StaggersIt_AndCancelsTheBite()
    {
        Fight fight = Start();
        Hydra hydra = fight.Hydra;
        fight.Until(() => hydra.LungingHead is { IsStriking: false }, 60f);
        HydraHead head = hydra.LungingHead!;
        for (int i = 0; i < Hydra.StaggerHits; i++)
        {
            head.TakeDamage(1);
        }

        fight.Step(3);
        Assert.Equal(1, hydra.Staggers);
        Assert.Equal(0, hydra.Lunges);
        Assert.False(head.IsStriking);
        Assert.Contains("HEAD STAGGERED!", fight.Callouts);
        Assert.True(head.IsActive, "heads never go down");
    }

    [Fact]
    public void ShootingOutTheWeakPoint_InThreeRuns_WinsTheFight()
    {
        Fight fight = Start();
        Hydra hydra = fight.Hydra;
        for (int third = 1; third <= 3; third++)
        {
            fight.Until(() => fight.Boss.IsVulnerableNow, 120f);
            Assert.Equal(HydraState.Exposed, hydra.State);
            hydra.WeakPoint!.TakeDamage(Hydra.WeakPointHealth / 3);
            fight.Step(2);
            if (third < 3)
            {
                Assert.Equal(third, hydra.ThirdsTaken);
                Assert.False(fight.Boss.IsVulnerableNow, "losing a third ends the run");
            }
        }

        fight.Step(3);
        Assert.True(fight.Events.HasFlag(BossEvents.Defeated));
        Assert.Contains("WARNING  HYDRA ENRAGED", fight.Callouts);
    }

    [Fact]
    public void WithNoGround_ItStillFights()
    {
        Fight fight = Start(ground: false);
        Hydra hydra = fight.Hydra;
        var seen = new HashSet<HydraState>();
        fight.Until(
            () =>
            {
                seen.Add(hydra.State);
                Assert.True(float.IsFinite(hydra.Position.Y));
                return seen.Contains(HydraState.Exposed) && hydra.State == HydraState.Prowling;
            },
            120f);

        Assert.True(hydra.IsActive);
        Assert.InRange(hydra.Position.Z - fight.Player.Z, 40f, 160f);
    }

    [Fact]
    public void Tail_TouchesAlongItsLength_NotPastTheTip()
    {
        Fight fight = Start();
        HydraTail tail = fight.Hydra.Tail!;
        Assert.True(tail.TouchesPlayer(tail.Position + (tail.Direction * (tail.Length * 0.5f)), 0.9f));
        Assert.False(tail.TouchesPlayer(tail.Tip + (tail.Direction * 3f), 0.9f));
    }

    [Fact]
    public void EveryKind_HasFrames_ForEveryFrameItUses()
    {
        Assert.Equal(Hydra.BodyFrames, EnemyMeshes.HydraKindFrames(EnemyKind.Hydra)!.Length);
        Assert.Equal(HydraHead.NeckFrame + 1, EnemyMeshes.HydraKindFrames(EnemyKind.HydraHead)!.Length);
        Assert.Equal(2, EnemyMeshes.HydraKindFrames(EnemyKind.HydraTail)!.Length);
        Assert.Equal(3, EnemyMeshes.HydraKindFrames(EnemyKind.HydraPart)!.Length);
        Assert.Null(EnemyMeshes.HydraKindFrames(EnemyKind.Dart));
    }
}
