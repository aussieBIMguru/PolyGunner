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

/// <summary>Runs the Astro Spider through its cycles in a bare world (no scenery collisions, an invulnerable ship).</summary>
public class AstroSpiderTests
{
    private sealed class Fight
    {
        public required BossFight Boss { get; init; }

        public required CombatWorld World { get; init; }

        public required PlayerShip Ship { get; init; }

        public HashSet<string> Callouts { get; } = [];

        public BossEvents Events { get; private set; }

        public AstroSpider Spider => (AstroSpider)Boss.Boss!;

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

        /// <summary>Waits for it to be standing and walking, then shoots out three right-hand legs to bring it down.</summary>
        public void KnockItDown()
        {
            Until(() => Spider.State == SpiderState.Walking, 40f);
            foreach (SpiderLeg leg in Spider.Legs.Take(3))
            {
                Assert.True(leg.TakeDamage(999));
            }

            Until(() => Spider.State == SpiderState.Down, 5f);
        }
    }

    private static Fight Start(bool hasGround = true)
    {
        var world = new CombatWorld(new RailPath([new Vector3(0f, 8f, 0f), new Vector3(0f, 8f, -40000f)]), new PropField([]), []);
        if (!hasGround)
        {
            world.HasGround = false;
        }

        var ship = new PlayerShip { GodMode = true, IsUntouchable = true };
        var fight = new Fight { Boss = new BossFight(AstroSpider.Id), World = world, Ship = ship };
        Assert.Equal(BossEvents.Started, fight.Boss.Start(world, ship));
        fight.Step(2);
        return fight;
    }

    [Fact]
    public void IsInTheCatalog_AndStartsWithAFullBar_OnEightLegs()
    {
        Assert.True(BossCatalog.HasBoss(AstroSpider.Id));
        Fight fight = Start();
        Assert.Equal("ASTRO SPIDER", fight.Boss.Name);
        Assert.Equal(1f, fight.Boss.HealthFraction, 2);
        Assert.Equal(8, fight.Spider.LegsLeft);
        Assert.Equal("LEGS LEFT 8", fight.Boss.Objective);
        Assert.True(fight.Boss.IsVulnerableNow, "its legs can always be shot while it stands");
        Assert.Equal(8, fight.World.Enemies.Count(e => e.Kind == EnemyKind.SpiderLeg));
        Assert.Single(fight.World.Enemies, e => e.Kind == EnemyKind.SpiderCore);
    }

    [Fact]
    public void HoldsStationAhead_Scuttling_AndShootsBoltsAndMissiles_ButNoLavaInTheFirstCycle()
    {
        Fight fight = Start();
        fight.Until(() => fight.Spider.State == SpiderState.Walking, 40f);

        float minX = float.MaxValue, maxX = float.MinValue;
        bool bolts = false, missiles = false, lava = false;
        for (int i = 0; i < 60 * 14; i++)
        {
            fight.Step();
            float ahead = fight.Spider.Position.Z - fight.Ship.RailDistance;
            Assert.InRange(ahead, 55f, 110f);
            minX = MathF.Min(minX, fight.Spider.Position.X);
            maxX = MathF.Max(maxX, fight.Spider.Position.X);
            missiles |= fight.World.Enemies.Any(e => e.Kind == EnemyKind.Missile);
            lava |= fight.AnyLava();
            for (int p = 0; p < fight.World.Projectiles.Count; p++)
            {
                bolts |= fight.World.Projectiles[p].Kind == ProjectileKind.EnemyBolt;
            }
        }

        Assert.True(maxX - minX > 8f, "it scuttles from side to side");
        Assert.True(bolts);
        Assert.True(missiles);
        Assert.False(lava);
        Assert.Equal(SpiderState.Walking, fight.Spider.State);
    }

    [Fact]
    public void ALeg_SplaysPastHalfDamage_ThenBreaksOff()
    {
        Fight fight = Start();
        fight.Until(() => fight.Spider.State == SpiderState.Walking, 40f);
        SpiderLeg leg = fight.Spider.Legs[5];

        Assert.False(leg.TakeDamage(AstroSpider.LegHealth - AstroSpider.SplayHealth - 1));
        fight.Step(2);
        Assert.False(leg.IsSplayed);
        Assert.True(leg.Frame is SpiderLeg.PlantedPose or SpiderLeg.LiftedPose);

        Assert.False(leg.TakeDamage(1));
        fight.Step(2);
        Assert.True(leg.IsSplayed);
        Assert.True(leg.Frame is SpiderLeg.SplayedPose or SpiderLeg.SplayedSparkFrame);

        Assert.True(leg.TakeDamage(AstroSpider.SplayHealth));
        fight.Step(2);
        Assert.Equal(7, fight.Spider.LegsLeft);
        Assert.Contains(fight.World.Enemies, e => e is Wreckage { MeshKind: EnemyKind.SpiderLeg });
        Assert.Equal(SpiderState.Walking, fight.Spider.State);
        Assert.Equal("LEGS LEFT 7", fight.Boss.Objective);
    }

    [Fact]
    public void TwoLegsASide_StillStands_ButOneSideDownToOne_BringsItDown_AndOpensTheCore()
    {
        Fight fight = Start();
        fight.Until(() => fight.Spider.State == SpiderState.Walking, 40f);
        SpiderCore core = fight.Spider.Core!;
        Assert.False(core.IsOpen);
        Assert.False(core.TakeDamage(5), "the core is sealed while it stands");

        // Two off each side: four legs left, two a side, and it still stands.
        foreach (int slot in new[] { 0, 3, 4, 7 })
        {
            fight.Spider.Legs[slot].TakeDamage(999);
        }

        fight.Step(30);
        Assert.Equal(SpiderState.Walking, fight.Spider.State);

        // A third off one side: it can't stand.
        fight.Spider.Legs[1].TakeDamage(999);
        fight.Step(2);
        Assert.Equal(SpiderState.Falling, fight.Spider.State);
        Assert.False(fight.Boss.IsVulnerableNow);
        Assert.False(fight.Spider.Legs[2].TakeDamage(5), "the remaining legs can't be hurt while it's down");

        fight.Until(() => fight.Spider.State == SpiderState.Down, 3f);
        fight.Step();
        Assert.True(core.IsOpen);
        Assert.True(fight.Boss.IsVulnerableNow);
        Assert.Equal("CORE EXPOSED", fight.Boss.Objective);
        Assert.Contains("CORE EXPOSED - FIRE!", fight.Callouts);
        float ground = fight.World.Context.GroundY(fight.Spider.Position.Z);
        Assert.True(fight.Spider.Position.Y - ground < 4f, "it's down on the ground");
    }

    [Fact]
    public void OneFall_TakesAThird_ThenTheCoreSeals_AndItStandsUpOnFreshLegs()
    {
        Fight fight = Start();
        fight.KnockItDown();
        SpiderCore core = fight.Spider.Core!;

        // Chip away until the core seals: that's one third.
        int shots = 0;
        while (core.IsOpen && shots < 200)
        {
            core.TakeDamage(1);
            shots++;
            fight.Step();
        }

        Assert.InRange(shots, AstroSpider.ThirdHealth, AstroSpider.ThirdHealth + 2);
        Assert.Equal(2f / 3f, fight.Boss.HealthFraction, 1);
        Assert.Equal(1, fight.Spider.ThirdsTaken);
        float before = fight.Boss.HealthFraction;
        Assert.False(core.TakeDamage(10));
        Assert.Equal(before, fight.Boss.HealthFraction);

        fight.Until(() => fight.Spider.State == SpiderState.Walking, 5f);
        Assert.Equal(8, fight.Spider.LegsLeft);
        Assert.Equal(2, fight.Spider.Cycle);
        Assert.Equal(8, fight.World.Enemies.Count(e => e.Kind == EnemyKind.SpiderLeg && e.IsActive));
    }

    [Fact]
    public void IgnoringTheCore_ItGetsUpAnyway_WithoutLosingAThird()
    {
        Fight fight = Start();
        fight.KnockItDown();
        fight.Until(() => fight.Spider.State == SpiderState.Walking, AstroSpider.DownSeconds + 5f);
        Assert.Equal(1f, fight.Boss.HealthFraction, 2);
        Assert.Equal(1, fight.Spider.Cycle);
        Assert.Contains("IT'S GETTING BACK UP", fight.Callouts);
    }

    [Fact]
    public void InTheSecondCycle_ItSpitsLava()
    {
        Fight fight = Start();
        fight.KnockItDown();
        fight.Spider.Core!.TakeDamage(AstroSpider.ThirdHealth);
        fight.Until(() => fight.Spider.State == SpiderState.Walking, 5f);
        Assert.Equal(2, fight.Spider.Cycle);

        fight.Until(fight.AnyLava, 20f);
        Assert.Contains("WARNING  LAVA", fight.Callouts);
    }

    [Fact]
    public void ThreeFalls_FinishIt()
    {
        Fight fight = Start();
        for (int cycle = 1; cycle <= 3; cycle++)
        {
            fight.KnockItDown();
            fight.Step();
            fight.Spider.Core!.TakeDamage(AstroSpider.ThirdHealth);
            fight.Step(3);
            if (cycle < 3)
            {
                Assert.Equal(cycle, fight.Spider.ThirdsTaken);
                Assert.Equal(SpiderState.Rising, fight.Spider.State);
            }
        }

        fight.Step(3);
        Assert.True(fight.Events.HasFlag(BossEvents.Defeated));
        Assert.Equal(BossPhase.Defeated, fight.Boss.Phase);
    }

    [Fact]
    public void WithNoGround_ItStillStandsFallsAndGetsUp()
    {
        Fight fight = Start(hasGround: false);
        fight.KnockItDown();
        fight.Spider.Core!.TakeDamage(AstroSpider.ThirdHealth);
        fight.Until(() => fight.Spider.State == SpiderState.Walking, 5f);
        Assert.True(float.IsFinite(fight.Spider.Position.Y));
        Assert.Equal(8, fight.Spider.LegsLeft);
    }

    /// <summary>
    /// What a laser flying straight up the rail at <paramref name="target"/>'s box position strikes first, by the world's
    /// rule (the first hittable shot-stopper in the list whose sphere the step's segment touches).
    /// </summary>
    private static Enemy? FirstStruck(Fight fight, Vector3 target)
    {
        float radius = fight.World.Tuning.LaserRadius;
        const float StepLength = 5f;
        for (float z = target.Z - 40f; z < target.Z + 20f; z += StepLength)
        {
            var from = new Vector3(target.X, target.Y, z);
            Vector3 to = from + new Vector3(0f, 0f, StepLength);
            foreach (Enemy enemy in fight.World.Enemies)
            {
                if (enemy.IsHittable && enemy.Radius > 0f && enemy.StopsShots &&
                    Engine.Physics.Collision.SegmentVsSphere(from, to, enemy.Position, radius + enemy.Radius))
                {
                    return enemy;
                }
            }
        }

        return null;
    }

    [Fact]
    public void ShotsHitTheFrontLegs_ThenTheOnesBehindThem_ThenTheOpenCore()
    {
        Fight fight = Start();
        fight.Until(() => fight.Spider.State == SpiderState.Walking, 40f);

        // The front two legs a side are in the clear; the back two stand behind them.
        foreach (int slot in new[] { 0, 1, 4, 5 })
        {
            SpiderLeg leg = fight.Spider.Legs[slot];
            Assert.Same(leg, FirstStruck(fight, leg.Position));
        }

        fight.Spider.Legs[0].TakeDamage(999);
        fight.Spider.Legs[1].TakeDamage(999);
        fight.Step(2);
        Assert.Same(fight.Spider.Legs[2], FirstStruck(fight, fight.Spider.Legs[2].Position));

        fight.Spider.Legs[2].TakeDamage(999);
        fight.Until(() => fight.Spider.State == SpiderState.Down, 5f);
        fight.Step();
        SpiderCore core = fight.Spider.Core!;
        Assert.Same(core, FirstStruck(fight, core.Position));
    }

    [Fact]
    public void EveryKindHasFrames_ForEveryFrameItUses()
    {
        Assert.Equal(5, EnemyMeshes.Frames(EnemyKind.AstroSpider).Length);
        Assert.Equal(5, EnemyMeshes.Frames(EnemyKind.SpiderLeg).Length);
        Assert.Equal(3, EnemyMeshes.Frames(EnemyKind.SpiderCore).Length);
        Assert.Single(EnemyMeshes.Frames(EnemyKind.SpiderPart));
        Assert.All(EnemyMeshes.Frames(EnemyKind.SpiderLeg), mesh => Assert.True(mesh.TriangleCount > 20));
    }
}
