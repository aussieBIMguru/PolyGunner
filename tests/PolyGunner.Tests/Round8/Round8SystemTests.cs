using System.Numerics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Crew;
using PolyGunner.Game.Data;
using PolyGunner.Game.Enemies;
using PolyGunner.Game.Flight;
using PolyGunner.Game.Flow;
using PolyGunner.Game.World;

namespace PolyGunner.Tests.Round8;

/// <summary>A bare combat world on a long straight rail, with a ship flying it.</summary>
internal sealed class Bench
{
    public const float Step = 1f / 60f;

    public Bench(bool ground = true, bool untouchable = false, bool godMode = false)
    {
        World = new CombatWorld(new RailPath([new Vector3(0f, 8f, 0f), new Vector3(0f, 8f, -40000f)]), new PropField([]), [])
        {
            HasGround = ground,
        };
        Ship = new PlayerShip { GodMode = untouchable || godMode, IsUntouchable = untouchable };
    }

    public CombatWorld World { get; }

    public PlayerShip Ship { get; }

    public Vector3 Player => RailSpace.Of(Ship);

    public void Run(float seconds, Action? each = null)
    {
        for (int i = 0; i < seconds * 60f; i++)
        {
            Ship.Update(Step, FlightControls.None);
            World.Update(Step, Ship, false);
            each?.Invoke();
        }
    }
}

public class FogTests
{
    [Fact]
    public void FogZone_ThickensOverItsRamp_AndThinsAgain()
    {
        var zone = new FogZone { At = 1000f, Length = 600f, Ramp = 100f };

        Assert.Equal(0f, zone.WeightAt(900f));
        Assert.Equal(0.5f, zone.WeightAt(1050f), 3);
        Assert.Equal(1f, zone.WeightAt(1300f));
        Assert.Equal(0.5f, zone.WeightAt(1550f), 3);
        Assert.Equal(0f, zone.WeightAt(1700f));
    }

    [Fact]
    public void FogField_IsClearOutsideItsZones_AndCloseInInsideThem()
    {
        EnvironmentData environment = EnvironmentPresets.Create(EnvironmentPreset.GrasslandDay);
        environment.FogZones.Add(new FogZone { At = 1000f, Length = 600f, Ramp = 100f, Colour = "#FF0000", Visibility = 60f });
        var fog = new FogField(environment);

        FogState outside = fog.At(500f);
        FogState inside = fog.At(1300f);

        Assert.Equal(0f, outside.Weight);
        Assert.Equal(1f, inside.Weight, 3);
        Assert.True(inside.CullDistance < outside.CullDistance);
        Assert.True(inside.CullDistance <= 60f + 8f + 1f); // a little past the visibility, so the last band fades out
        Assert.True(inside.HidesSky);
        Assert.Equal(1f, inside.Colour.X, 2);
    }

    [Fact]
    public void ABossOverride_FogsTheWholeFight()
    {
        var fog = new FogField(EnvironmentPresets.Create(EnvironmentPreset.Space));
        var murk = new FogZone { Colour = "#00FF00", Visibility = 50f };

        FogState state = fog.At(100f, murk, 1f);

        Assert.Equal(1f, state.Weight, 3);
        Assert.Equal(1f, state.Colour.Y, 2);
    }
}

public class TelegraphTests
{
    [Fact]
    public void Halves_Quadrants_Lines_AndDiscs_CoverTheRightPartOfTheScreen()
    {
        Telegraph left = Telegraph.Half(0, 1f);
        Assert.True(left.Contains(new Vector2(-6f, 0.75f), 0.5f));
        Assert.False(left.Contains(new Vector2(6f, 0.75f), 0.5f));

        Telegraph topLeft = Telegraph.Quadrant(0, 1f);
        Assert.True(topLeft.Contains(new Vector2(-6f, 5f), 0.5f));
        Assert.False(topLeft.Contains(new Vector2(6f, -4f), 0.5f));

        Telegraph line = Telegraph.Line(new Vector2(0f, 0.75f), 0f, 1f, 1f);
        Assert.True(line.Contains(new Vector2(8f, 1.2f), 0.3f));
        Assert.False(line.Contains(new Vector2(0f, 5f), 0.3f));

        Telegraph disc = Telegraph.Disc(new Vector2(3f, 2f), 2.5f, 1f);
        Assert.True(disc.Contains(new Vector2(4f, 2f), 0.3f));
        Assert.False(disc.Contains(new Vector2(-4f, 2f), 0.3f));
    }

    [Fact]
    public void AHalfStrike_HurtsAShipInside_AndSparesOneOutside()
    {
        float Damage(float x)
        {
            var bench = new Bench();
            bench.Ship.Offset = new Vector2(x, 0.75f);
            bench.Run(0.1f);
            float before = bench.Ship.Shield;
            bench.World.Add(Telegraph.Half(0, 0.5f));
            bench.Run(1.5f, () => bench.Ship.Offset = new Vector2(x, 0.75f));
            return before - bench.Ship.Shield;
        }

        Assert.True(Damage(-6f) > 0f, "the left half strikes the ship on the left");
        Assert.Equal(0f, Damage(6f));
    }
}

public class BlackHoleTests
{
    [Fact]
    public void ABlackHole_DragsTheShipTowardIt()
    {
        var bench = new Bench(godMode: true); // untouchable ships can't be nudged
        bench.Run(0.1f);
        bench.World.Add(new BlackHole(bench.Player + new Vector3(9f, 0f, 8f), keepsPace: true, lifetime: 5f));

        float before = bench.Ship.Offset.X;
        bench.Run(1.5f);

        Assert.True(bench.Ship.Offset.X > before + 0.5f, $"moved from {before} to {bench.Ship.Offset.X}");
    }
}

public class Round8FeedbackTests
{
    [Fact]
    public void ASeekingBlackHole_ClosesIn_AndDriftsTowardTheShip()
    {
        var bench = new Bench(untouchable: true);
        bench.Run(0.1f);
        var hole = new BlackHole(bench.Player + new Vector3(8f, 3f, 60f), keepsPace: true, lifetime: 12f) { Seeks = true };
        bench.World.Add(hole);
        float startAhead = hole.Position.Z - bench.Player.Z;
        float startAcross = new Vector2(hole.Position.X - bench.Player.X, hole.Position.Y - bench.Player.Y).Length();

        bench.Run(2f);

        Assert.True(hole.Position.Z - bench.Player.Z < startAhead - 15f, "it should close in along the rail");
        Assert.True(new Vector2(hole.Position.X - bench.Player.X, hole.Position.Y - bench.Player.Y).Length() < startAcross - 3f, "it should drift toward the ship");
    }

    [Fact]
    public void TheCrabsClaw_IsHitAtThePincer_NotTheShoulder()
    {
        var bench = new Bench(untouchable: true);
        var fight = new BossFight(LavaCrab.Id);
        fight.Start(bench.World, bench.Ship);
        bench.Run(6f, () => fight.Update(Bench.Step, bench.World, bench.Ship, squad: null));
        var crab = (LavaCrab)fight.Boss!;
        WeakPoint claw = crab.Claws[0]!;

        // The pincer is drawn well up and out from the shoulder the claw pivots on: that's where shots meet it.
        Assert.True(Vector3.Distance(claw.HitCentre, claw.Position) > 6f);
        Assert.True(claw.HitCentre.Y > claw.Position.Y + 4f);
    }

    [Fact]
    public void ThePhantom_LetsItsBlackHolesPass_BeforeTheNovaTakesAim()
    {
        var bench = new Bench(untouchable: true);
        var fight = new BossFight(Phantom.Id);
        fight.Start(bench.World, bench.Ship);
        bool sawNova = false;
        for (int i = 0; i < 60 * 90 && !sawNova; i++)
        {
            bench.Ship.Update(Bench.Step, FlightControls.None);
            bench.World.Update(Bench.Step, bench.Ship, false);
            fight.Update(Bench.Step, bench.World, bench.Ship, squad: null);
            if (((Phantom)fight.Boss!).State == PhantomState.Nova)
            {
                sawNova = true;
                Assert.DoesNotContain(bench.World.Enemies, e => e is BlackHole { IsActive: true });
            }
        }

        Assert.True(sawNova);
    }
    [Fact]
    public void ThePhantomsNova_Fires_LightingUpTheDark_WithTheCoreOpenJustBeforeAndAfter()
    {
        var bench = new Bench(untouchable: true);
        var fight = new BossFight(Phantom.Id);
        fight.Start(bench.World, bench.Ship);
        float time = 0f, opened = -1f, fired = -1f, closed = -1f;
        for (int i = 0; i < 60 * 60 && closed < 0f; i++)
        {
            bench.Ship.Update(Bench.Step, FlightControls.None);
            bench.World.Update(Bench.Step, bench.Ship, false);
            fight.Update(Bench.Step, bench.World, bench.Ship, squad: null);
            time += Bench.Step;
            var phantom = (Phantom)fight.Boss!;
            bool open = phantom.Core is { IsOpen: true };
            if (open && opened < 0f)
            {
                opened = time;
            }

            if (phantom.NovaGlow > 0.9f && fired < 0f)
            {
                fired = time;
                Assert.True(phantom.ScreenFlash > 0.2f);
                Assert.True(phantom.FogOverrideWeight < 0.5f);
            }

            if (fired > 0f && !open && closed < 0f)
            {
                closed = time;
            }
        }

        Assert.True(fired > 0f, "the nova never went off");
        Assert.InRange(fired - opened, 0.8f, 1.8f);
        Assert.InRange(closed - fired, 1.5f, 3.5f);
    }

    [Fact]
    public void Telegraphs_AreQuiet_MarkersVanishAsTheyStrike_AndHiddenOnesNeverShow()
    {
        Telegraph marker = Telegraph.Line(Vector2.Zero, 0f, 1.2f, warnSeconds: 0.2f, strikeSeconds: 0.5f);
        Telegraph hidden = Telegraph.Line(Vector2.Zero, 0f, 1.2f, warnSeconds: 0.2f).As(TelegraphStyle.Hidden);
        Telegraph beam = Telegraph.Line(Vector2.Zero, 0f, 1.2f, warnSeconds: 0.2f, strikeSeconds: 0.5f).As(TelegraphStyle.Beam);
        var bench = new Bench(untouchable: true);
        bench.World.Add(marker);
        bench.World.Add(hidden);
        bench.World.Add(beam);

        bench.Run(0.05f);
        Assert.True(marker.IsVisible);
        Assert.False(hidden.IsVisible);

        bench.Run(0.3f);
        Assert.True(marker.IsStriking);
        Assert.False(marker.IsVisible);
        Assert.True(beam.IsVisible);
        Assert.Equal(Telegraph.LineBeam, beam.Frame);
    }

    [Fact]
    public void NoBossThrowsHalfTheScreenAtYou_AnyMore()
    {
        foreach (string id in new[] { Silverback.Id, Squid.Id, LavaCrab.Id, Phantom.Id, Terraformer.Id, Combiner.Id, FangClaw.Id })
        {
            var bench = new Bench(untouchable: true);
            var fight = new BossFight(id);
            fight.Start(bench.World, bench.Ship);
            for (int i = 0; i < 90 * 60; i++)
            {
                bench.Ship.Update(Bench.Step, FlightControls.None);
                bench.World.Update(Bench.Step, bench.Ship, false);
                fight.Update(Bench.Step, bench.World, bench.Ship, squad: null);
                Assert.DoesNotContain(bench.World.Enemies.OfType<Telegraph>(), t => t.Shape == TelegraphShape.Half);
            }
        }
    }

    [Fact]
    public void Arborea_KeepsItsTreetopsGoing_UnderTheBossFight()
    {
        LevelFile level = DefaultCampaign.CreateArborea();
        RailPath arena = LevelBuilder.BuildRail(level, extendForBoss: true);
        List<Prop> props = LevelBuilder.BuildProps(level, arena);
        float goal = level.Placements.Checkpoints.Goal;
        Assert.Contains(props, p => p.Kind == PropKind.Canopy && p.RailDistance > goal + 500f);
        Assert.DoesNotContain(props, p => p.Kind == PropKind.TallTree && p.RailDistance > goal + 50f);
    }

    [Fact]
    public void AReactor_CanBeShotOut_OnTheRunIn()
    {
        // Single lasers, tapped about five times a second, over the clear run from the gate to the reactor.
        LevelFile level = DefaultCampaign.CreateFangBlockade();
        var rail = LevelBuilder.BuildRail(level);
        PropPlacement station = level.Placements.Props.First(p => p.Kind == PropPlacementKind.Station);
        (float start, float reactor, _) = LevelBuilder.StationSpan(station, rail);
        float clearRun = reactor - (start + ((reactor - start) * 0.25f));
        float seconds = clearRun / level.Rail.BaseSpeed;
        Assert.True(seconds * 5f >= Reactor.Strength * 1.5f, $"{seconds:0.0} s of clear shooting for {Reactor.Strength} hits");
    }
}
public class BossPilotTests
{
    [Fact]
    public void EveryBuiltInPilotLine_FitsTheCommsWindow()
    {
        foreach ((PilotId pilot, BossPilotCue cue) in BossPilots.Keys)
        {
            foreach (string line in BossPilots.Lines(pilot, cue))
            {
                string said = CrewLines.Fill(line, "Grizz");
                Assert.True(said.Length <= CrewLines.MaxLength, $"{pilot} {cue}: '{said}' is {said.Length} characters");
            }
        }
    }

    [Fact]
    public void SilverbackAndTheFangClaw_HaveTheirPilots_AndAnyBossCanBeGivenOne()
    {
        Assert.Equal(BossPilots.Gorrak, BossPilots.Resolve(Silverback.Id, null));
        Assert.Equal(BossPilots.Kragg, BossPilots.Resolve(FangClaw.Id, null));
        Assert.Null(BossPilots.Resolve(Squid.Id, null));
        Assert.Equal(EnemyAces.Vex, BossPilots.Resolve(Squid.Id, new BossPilotData { Pilot = "Vex" }));
        Assert.Null(BossPilots.Resolve(Silverback.Id, new BossPilotData { Pilot = BossPilots.None }));
    }

    [Fact]
    public void TheDirector_Introduces_Taunts_GrowlsWhenHurt_AndSaysItsDyingLine()
    {
        var comms = new CommsChannel();
        var director = new BossPilotDirector(BossPilots.Gorrak, null);
        director.Update(0.1f, comms, fighting: true, defeated: false, health: 1f, playerHitByBoss: false, phaseCalled: false);
        Assert.Equal(1, director.LinesSaid);

        // Hurt past a step (after the cooldown).
        for (int i = 0; i < 6 * 60; i++)
        {
            director.Update(1f / 60f, comms, true, false, 0.8f, false, false);
        }

        Assert.True(director.LinesSaid >= 2);
        int beforeDeath = director.LinesSaid;
        director.Update(1f / 60f, comms, fighting: false, defeated: true, health: 0f, playerHitByBoss: false, phaseCalled: false);
        Assert.Equal(beforeDeath + 1, director.LinesSaid);

        // The level's own lines replace the built-in ones.
        var own = new BossPilotData { Lines = { ["Intro"] = ["Hello from the level file, {lead}."] } };
        var custom = new BossPilotDirector(BossPilots.Gorrak, own, leadName: "Sable");
        var radio = new CommsChannel();
        custom.Update(0.1f, radio, true, false, 1f, false, false);
        Assert.Equal("Hello from the level file, Sable.", radio.Current?.Text ?? radio.History.LastOrDefault()?.Text);
    }

    [Fact]
    public void ASilentBoss_SaysNothing()
    {
        var director = new BossPilotDirector(null, null);
        director.Update(0.1f, new CommsChannel(), true, false, 1f, true, true);
        Assert.Equal(0, director.LinesSaid);
    }
}

/// <summary>Each Round 8 boss, fought in a bare world by a ship that hits everything it can every few frames.</summary>
public class Round8BossTests
{
    public static TheoryData<string> Bosses => [Silverback.Id, Squid.Id, LavaCrab.Id, Phantom.Id, Terraformer.Id, Combiner.Id, FangClaw.Id];

    [Theory]
    [MemberData(nameof(Bosses))]
    public void TheBoss_IsInTheCatalog_WithAThemeAndAMesh(string id)
    {
        Assert.True(BossCatalog.HasBoss(id));
        Assert.NotNull(MusicTracks.BossThemeFor(id));
        Assert.NotNull(Game.Meshes.EnemyMeshes.For(BossCatalog.PreviewKind(id)));
    }

    [Theory]
    [MemberData(nameof(Bosses))]
    public void TheBoss_CanBeBeaten(string id)
    {
        var bench = new Bench(untouchable: true);
        var fight = new BossFight(id);
        Assert.Equal(BossEvents.Started, fight.Start(bench.World, bench.Ship));

        BossEvents events = BossEvents.None;
        int step = 0;
        bool everVulnerable = false;
        for (; step < 600 * 60 && !events.HasFlag(BossEvents.Defeated); step++)
        {
            bench.Ship.Update(Bench.Step, FlightControls.None);
            bench.World.Update(Bench.Step, bench.Ship, false);
            events |= fight.Update(Bench.Step, bench.World, bench.Ship, squad: null);
            everVulnerable |= fight.IsVulnerableNow;

            if (step % 6 == 0)
            {
                foreach (Enemy enemy in bench.World.Enemies.ToList())
                {
                    if (enemy.IsHittable && enemy.StopsShots && !enemy.IsShielded && enemy.Radius > 0f)
                    {
                        enemy.TakeDamage(1);
                    }
                }
            }
        }

        Assert.True(events.HasFlag(BossEvents.Defeated), $"{id} still standing after {step / 60} s (health {fight.HealthFraction:0.00})");
        Assert.True(everVulnerable, $"{id} was never open to fire");
        Assert.True(step > 10 * 60, $"{id} fell in {step / 60f:0.0} s: too easy to be a real fight");
    }

    /// <summary>
    /// Every boss falls to plain single lasers fired from the ship: no charge shots, no splash. Bolts are aimed (with
    /// lead) at whatever is open, and they have to get past the boss's armoured body to its weak points.
    /// </summary>
    [Theory]
    [MemberData(nameof(Bosses))]
    public void TheBoss_FallsToPlainLasers(string id)
    {
        var bench = new Bench(untouchable: true);
        var fight = new BossFight(id);
        fight.Start(bench.World, bench.Ship);
        var tuning = new WeaponTuning();

        BossEvents events = BossEvents.None;
        int step = 0;
        for (; step < 900 * 60 && !events.HasFlag(BossEvents.Defeated); step++)
        {
            bench.Ship.Update(Bench.Step, FlightControls.None);
            bench.World.Update(Bench.Step, bench.Ship, false);
            events |= fight.Update(Bench.Step, bench.World, bench.Ship, squad: null);

            if (step % 6 != 0)
            {
                continue;
            }

            Vector3 muzzle = bench.Player + new Vector3(0f, 0f, tuning.MuzzleForward);
            foreach (Enemy enemy in bench.World.Enemies.ToList())
            {
                if (!enemy.IsHittable || !enemy.StopsShots || enemy.IsShielded || enemy.Radius <= 0f)
                {
                    continue;
                }

                var shipVelocity = new Vector3(0f, 0f, bench.Ship.Speed);
                Vector3 relative = enemy.Velocity - shipVelocity;
                float time = Vector3.Distance(enemy.HitCentre, muzzle) / tuning.LaserSpeed;
                Vector3 aim = Vector3.Normalize(enemy.HitCentre + (relative * time) - muzzle);
                bench.World.Projectiles.Spawn(new Projectile
                {
                    Kind = ProjectileKind.Laser,
                    Owner = ProjectileOwner.Player,
                    Position = muzzle,
                    Previous = muzzle,
                    Velocity = (aim * tuning.LaserSpeed) + shipVelocity,
                    Radius = tuning.LaserRadius,
                    Damage = tuning.LaserDamage,
                    Life = tuning.LaserLife,
                });
            }
        }

        Assert.True(events.HasFlag(BossEvents.Defeated), $"{id} still standing after {step / 60} s of lasers (health {fight.HealthFraction:0.00})");
    }
}

public class Round8ValidatorTests
{
    private static List<ValidationIssue> Check(LevelFile level)
    {
        List<ValidationIssue> issues = [];
        CampaignValidator.ValidateLevel(level, new CampaignSettings(), issues);
        return issues;
    }

    [Fact]
    public void TheShippedRound8Levels_HaveNoErrors()
    {
        foreach (LevelFile level in DefaultCampaign.CreateRound8Levels())
        {
            Assert.DoesNotContain(Check(level), i => i.Severity == IssueSeverity.Error);
        }
    }

    [Fact]
    public void AnUnknownPilot_OrAnOverlongLine_IsAnError()
    {
        LevelFile level = DefaultCampaign.CreateArborea();
        level.BossPilot = new BossPilotData { Pilot = "Nobody-we-know", Lines = { ["Taunt"] = [new string('x', 91)] } };

        List<ValidationIssue> issues = Check(level);

        Assert.Contains(issues, i => i.Severity == IssueSeverity.Error && i.Target.Path == "bossPilot.pilot");
        Assert.Contains(issues, i => i.Severity == IssueSeverity.Error && i.Target.Path == "bossPilot.lines.Taunt[0]");
    }

    [Fact]
    public void AStationOnABend_OrWithTailsInside_IsWarnedAbout()
    {
        LevelFile level = DefaultCampaign.CreateArborea();
        level.Rail.ControlPoints = [new Vec3(0f, 8f, 0f), new Vec3(0f, 8f, -1600f), new Vec3(300f, 8f, -1900f), new Vec3(600f, 8f, -2200f), new Vec3(600f, 8f, -7000f)];
        level.Placements.Props.Add(new PropPlacement { Kind = PropPlacementKind.Station, At = 1500f });
        level.Placements.Tails.Add(new TailPlacement { At = 1700f });

        List<ValidationIssue> issues = Check(level);

        Assert.Contains(issues, i => i.Severity == IssueSeverity.Warning && i.Message.Contains("bends"));
        Assert.Contains(issues, i => i.Severity == IssueSeverity.Warning && i.Message.Contains("Tail chasers"));
    }

    [Fact]
    public void ABadFogZone_IsAnError()
    {
        LevelFile level = DefaultCampaign.CreateIgnus();
        level.Environment.FogZones.Add(new FogZone { Length = 0f, Colour = "red", Darken = 2f });

        List<ValidationIssue> issues = Check(level);

        Assert.True(issues.Count(i => i.Severity == IssueSeverity.Error && i.Target.Path.StartsWith("environment.fogZones")) >= 3);
    }
}