using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Crew;
using PolyGunner.Game.Data;
using PolyGunner.Game.Dogfight;
using PolyGunner.Game.Flight;
using PolyGunner.Game.Flow;
using PolyGunner.Game.Hud;
using PolyGunner.Game.Scenes;

namespace PolyGunner.Tests.Dogfight;

/// <summary>Helpers: a fight, a fixed step, and running it for a while.</summary>
internal static class Fight
{
    public const float Step = 1f / 60f;

    /// <summary>A fight with the default squad (Grizz, Lizzie, Pedro, Maive) in space.</summary>
    public static DogfightWorld World(DogfightTuning? tuning = null, IReadOnlyList<PilotId>? aces = null, bool ground = false) => new(new DogfightSetup
    {
        Tuning = tuning ?? new DogfightTuning(),
        Aces = aces ?? EnemyAces.All,
        HasGround = ground,
    });

    /// <summary>Runs the fight; <paramref name="each"/> is called after every step.</summary>
    public static void Run(DogfightWorld world, float seconds, FlightControls controls = default, Func<int, bool>? fire = null,
        Action? each = null)
    {
        int steps = (int)MathF.Round(seconds / Step);
        for (int i = 0; i < steps; i++)
        {
            world.Update(Step, controls, fire?.Invoke(i) ?? false);
            each?.Invoke();
        }
    }

    /// <summary>Tapping fire: pressed for four steps, released for four.</summary>
    public static bool Tapping(int step) => (step / 4) % 2 == 0;

    /// <summary>A fight where nobody dodges and the guns are live from the start.</summary>
    public static DogfightTuning Steady(int aceHealth = 8) => new() { HoldFireSeconds = 0f, EvadeChancePerSecond = 0f, AceHealth = aceHealth };

    /// <summary>Moves every wingmate except <paramref name="keep"/> far out of the way.</summary>
    public static void ParkWingmates(DogfightWorld world, Fighter? keep = null)
    {
        Vector3 centre = world.Arena.Centre;
        int i = 0;
        foreach (Fighter wingmate in world.Wingmates.Where(w => w != keep))
        {
            wingmate.Place(centre + new Vector3(-450f + (i++ * 60f), 150f, 450f), 0f, 0f, 40f);
        }
    }
}

public class DogfightFlightTests
{
    private static readonly FighterHandling _handling = new(1.5f, 1.3f, 1.2f, 0.75f);

    [Fact]
    public void Fighter_FliesAlongMinusZ_AtHeadingZero()
    {
        var fighter = new Fighter(FighterSide.Squad, PilotId.Grizz, _handling, 1);
        fighter.Place(Vector3.Zero, 0f, 0f, 40f);

        for (int i = 0; i < 60; i++)
        {
            fighter.Fly(Fight.Step, new FighterInput(0f, 0f, 40f));
        }

        Assert.InRange(fighter.Position.Z, -41f, -39f);
        Assert.Equal(0f, fighter.Position.X, 3);
    }

    [Fact]
    public void Fighter_TurnRight_GoesRight_AndBanksRight()
    {
        var fighter = new Fighter(FighterSide.Squad, PilotId.Grizz, _handling, 1);
        fighter.Place(Vector3.Zero, 0f, 0f, 40f);

        for (int i = 0; i < 60; i++)
        {
            fighter.Fly(Fight.Step, new FighterInput(1f, 0f, 40f));
        }

        Assert.True(fighter.Position.X > 3f, $"x = {fighter.Position.X}");
        Assert.True(fighter.Heading < 0f);
        Assert.True(fighter.BankRoll < 0f, "a right turn banks right (negative roll)");
    }

    [Fact]
    public void Fighter_Climb_PitchesUp_AndClampsAtMaxPitch()
    {
        var fighter = new Fighter(FighterSide.Squad, PilotId.Grizz, _handling, 1);
        fighter.Place(Vector3.Zero, 0f, 0f, 40f);

        for (int i = 0; i < 180; i++)
        {
            fighter.Fly(Fight.Step, new FighterInput(0f, 1f, 40f));
        }

        Assert.True(fighter.Position.Y > 20f);
        Assert.Equal(_handling.MaxPitch, fighter.Pitch, 3);
    }

    [Fact]
    public void AnglesOf_IsTheInverseOf_DirectionOf()
    {
        Vector3 direction = Vector3.Normalize(new Vector3(0.4f, 0.3f, 0.8f));
        (float heading, float pitch) = Fighter.AnglesOf(direction);
        Vector3 back = Fighter.DirectionOf(heading, pitch);

        Assert.True(Vector3.Distance(direction, back) < 1e-4f);
    }

    [Fact]
    public void Player_StickUp_IsNoseUp()
    {
        DogfightWorld world = Fight.World();
        float startY = world.Player.Position.Y;

        Fight.Run(world, 1f, new FlightControls(new Vector2(0f, 1f), false, false, false, false, false, false));

        Assert.True(world.Player.Pitch > 0.3f, $"pitch = {world.Player.Pitch}");
        Assert.True(world.Player.Position.Y > startY + 5f);
    }

    [Fact]
    public void Player_StickRight_TurnsRight_AndBankHeldTurnsTighter()
    {
        DogfightWorld plain = Fight.World();
        DogfightWorld banked = Fight.World();
        var right = new FlightControls(new Vector2(1f, 0f), false, false, false, false, false, false);
        var rightBanked = right with { BankRightHeld = true };

        Fight.Run(plain, 0.8f, right);
        Fight.Run(banked, 0.8f, rightBanked);

        Assert.True(plain.Player.Heading < -0.3f, $"heading = {plain.Player.Heading}");
        Assert.True(banked.Player.Heading < plain.Player.Heading - 0.1f, "holding the bank turns harder");
    }

    [Fact]
    public void Player_Boost_IsFaster_AndBrake_IsSlower()
    {
        DogfightWorld boosting = Fight.World();
        DogfightWorld braking = Fight.World();

        Fight.Run(boosting, 0.8f, new FlightControls(Vector2.Zero, true, false, false, false, false, false));
        Fight.Run(braking, 0.8f, new FlightControls(Vector2.Zero, false, true, false, false, false, false));

        float cruise = boosting.Tuning.PlayerCruiseSpeed;
        Assert.True(boosting.Player.Speed > cruise + 10f, $"boost speed {boosting.Player.Speed}");
        Assert.True(braking.Player.Speed < cruise - 10f, $"brake speed {braking.Player.Speed}");
    }
}

public class DogfightArenaTests
{
    private static readonly ArenaBounds _space = ArenaBounds.For(new DogfightTuning(), hasGround: false);

    [Fact]
    public void Inside_IsNotLeaving()
    {
        Assert.False(_space.IsLeaving(Vector3.Zero, Vector3.UnitX));
    }

    [Fact]
    public void PastTheEdge_HeadingOut_IsLeaving_ButHeadingBackIn_IsNot()
    {
        var outside = new Vector3(_space.Radius + 5f, 0f, 0f);

        Assert.True(_space.IsLeaving(outside, Vector3.UnitX));
        Assert.False(_space.IsLeaving(outside, -Vector3.UnitX));
    }

    [Fact]
    public void BelowTheFloor_Diving_IsLeaving()
    {
        var low = new Vector3(0f, _space.Floor - 1f, 0f);

        Assert.True(_space.IsLeaving(low, Vector3.Normalize(new Vector3(0f, -0.5f, -1f))));
        Assert.False(_space.IsLeaving(low, Vector3.Normalize(new Vector3(0f, 0.5f, -1f))));
    }

    [Fact]
    public void ReachingTheEdge_StartsTheTurnAround_WhichTakesControl_AndBringsTheShipBackIn()
    {
        DogfightWorld world = Fight.World();
        world.Status.GodMode = true;
        Vector3 centre = world.Arena.Centre;
        world.Player.Place(centre with { Z = world.Arena.Radius + 1f }, MathF.PI, 0f, 46f); // heading +Z: outward

        var events = new List<DogfightEventKind>();
        bool shotDuringTurn = false;
        bool turnedAtFirst = false;

        // Fight the autopilot: hard right, boost and fire the whole time.
        var controls = new FlightControls(new Vector2(1f, 0f), true, false, false, false, false, false);
        for (int i = 0; i < 300; i++)
        {
            world.Update(Fight.Step, controls, Fight.Tapping(i));
            events.AddRange(world.Events.Select(e => e.Kind));
            turnedAtFirst |= i == 0 && world.IsTurningAround;
            shotDuringTurn |= world.IsTurningAround && world.Shots.Any(s => s.Owner.IsPlayer && s.Age <= Fight.Step * 1.01f);
        }

        Assert.True(turnedAtFirst);
        Assert.Contains(DogfightEventKind.TurnAroundStarted, events);
        Assert.Contains(DogfightEventKind.TurnAroundEnded, events);
        Assert.False(shotDuringTurn, "no shooting while the autopilot has the stick");
        Assert.True(ArenaBounds.HorizontalDistance(world.Player.Position) < world.Arena.Radius + 60f);
    }

    [Fact]
    public void TurnAround_EndsPointingInward()
    {
        DogfightWorld world = Fight.World();
        world.Status.GodMode = true;
        Vector3 centre = world.Arena.Centre;
        world.Player.Place(centre with { X = world.Arena.Radius + 1f }, -MathF.PI / 2f, 0f, 46f); // heading +X: outward

        bool ended = false;
        for (int i = 0; i < 300 && !ended; i++)
        {
            world.Update(Fight.Step, default, false);
            ended = world.Events.Any(e => e.Kind == DogfightEventKind.TurnAroundEnded);
        }

        Assert.True(ended);
        Assert.True(Vector3.Dot(world.Player.Forward, world.Arena.Inward(world.Player.Position)) > 0.7f);
        Assert.False(world.IsTurningAround);
    }

    [Fact]
    public void DivingThroughTheFloor_PullsUp()
    {
        DogfightWorld world = Fight.World(ground: true);
        world.Status.GodMode = true;
        world.Player.Place(new Vector3(0f, world.Arena.Floor - 1f, 0f), 0f, -0.6f, 46f);

        world.Update(Fight.Step, default, false);
        Assert.True(world.IsTurningAround);

        Fight.Run(world, 3.5f);
        Assert.True(world.Player.Position.Y > 1f, "never hit the ground");
        Assert.True(world.Player.Pitch > -0.2f);
    }
}

public class DogfightAiTests
{
    [Fact]
    public void EveryAi_PicksATargetOnTheOtherSide_AndAcesDontAllMobThePlayer()
    {
        DogfightWorld world = Fight.World();
        world.Update(Fight.Step, default, false);

        foreach (FighterBrain brain in world.Brains)
        {
            Assert.NotNull(brain.Target);
            Assert.NotEqual(brain.Self.Side, brain.Target!.Side);
        }

        int onPlayer = world.Brains.Count(b => b.Self.Side == FighterSide.Rivals && b.Target == world.Player);
        Assert.InRange(onPlayer, 1, world.Tuning.MaxAcesOnPlayer);
    }

    [Fact]
    public void FangSquadron_ScramblesAtTheStart_InsteadOfFlyingIntoTheSquadsGuns()
    {
        DogfightWorld world = Fight.World();
        List<Fighter> aces = [.. world.Aces];
        Assert.All(world.Brains.Where(b => b.Self.Side == FighterSide.Rivals), b => Assert.True(b.IsScrambling));
        Assert.All(world.Brains.Where(b => b.Self.Side == FighterSide.Squad), b => Assert.False(b.IsScrambling));

        static float Spread(List<Fighter> fighters)
        {
            Vector3 middle = fighters.Aggregate(Vector3.Zero, (s, f) => s + f.Position) / fighters.Count;
            return fighters.Max(f => Vector3.Distance(f.Position, middle));
        }

        float before = Spread(aces);
        Fight.Run(world, 2f);
        Assert.True(Spread(aces) > before + 15f, "the formation breaks up");
        Assert.All(aces, a => Assert.True(a.IsFlying, "nobody is shot down in the opening seconds"));

        Fight.Run(world, 2f);
        Assert.All(world.Brains, b => Assert.False(b.IsScrambling));
    }

    [Fact]
    public void AnAceOnThePlayersTail_Fires_AndHits()
    {
        DogfightWorld world = Fight.World(Fight.Steady(), [EnemyAces.Vex]);
        Fight.ParkWingmates(world);
        Vector3 centre = world.Arena.Centre;
        Fighter ace = world.Aces[0];
        world.Player.Place(centre, 0f, 0f, 46f);
        ace.Place(centre + new Vector3(0f, 0f, 60f), 0f, 0f, 44f);
        world.BrainOf(ace)!.SetTarget(world.Player);

        Assert.True(DogfightGeometry.IsOnTail(ace, world.Player, world.Tuning.TailRange));

        bool fired = false;
        Fight.Run(world, 2f, each: () => fired |= world.Shots.Any(s => s.Kind == DogfightShotKind.RivalLaser));

        Assert.True(fired);
        Assert.True(world.Status.Shield < world.Status.Tuning.MaxShield, "the player took hits");
    }

    [Fact]
    public void AnAceBeingTailed_BreaksAway()
    {
        DogfightWorld world = Fight.World(new DogfightTuning { EvadeChancePerSecond = 50f }, [EnemyAces.Vex]);
        Fight.ParkWingmates(world);
        Vector3 centre = world.Arena.Centre;
        Fighter ace = world.Aces[0];
        ace.Place(centre, 0f, 0f, 44f);
        world.Player.Place(centre + new Vector3(0f, 0f, 40f), 0f, 0f, 46f);
        world.Status.GodMode = true;

        Fight.Run(world, 0.2f);

        Assert.Equal(BrainMode.Evade, world.BrainOf(ace)!.Mode);
    }

    [Fact]
    public void WingmateShots_HitAces_AndCountAsTheirKill()
    {
        DogfightWorld world = Fight.World(Fight.Steady(aceHealth: 3), [EnemyAces.Vex]);
        DogfightComms comms = new(world.Setup.Squad);
        Fighter wingmate = world.Wingmates[0];
        Fighter ace = world.Aces[0];
        Fight.ParkWingmates(world, keep: wingmate);
        Vector3 centre = world.Arena.Centre;

        world.Status.GodMode = true;
        world.Player.Place(centre + new Vector3(0f, 0f, -320f), 0f, 0f, 46f); // far ahead: out of the ace's range
        ace.Place(centre, 0f, 0f, 44f);
        wingmate.Place(centre + new Vector3(0f, 0f, 50f), 0f, 0f, 44f);
        world.BrainOf(ace)!.SetTarget(world.Player);
        world.BrainOf(wingmate)!.SetTarget(ace);

        bool downed = false;
        Fight.Run(world, 5f, each: () =>
        {
            downed |= world.Events.Any(e => e.Kind == DogfightEventKind.Downed && e.Subject == ace && e.Other == wingmate);
            comms.Update(Fight.Step, world, world.Sounds);
        });

        Assert.True(downed);
        Assert.Equal(1, wingmate.Kills);
        Assert.Equal(0, world.PlayerKills);
        Assert.True(world.AllAcesDown);
        Assert.True(comms.Said(EnemyAces.Vex, AceCue.Defeat), "the ace says their piece going down");
    }

    [Fact]
    public void SquadShots_NeverHurtTheSquad()
    {
        DogfightWorld world = Fight.World(Fight.Steady(), [EnemyAces.Vex]);
        Fighter wingmate = world.Wingmates[0];
        Fighter ace = world.Aces[0];
        Fight.ParkWingmates(world, keep: wingmate);
        Vector3 centre = world.Arena.Centre;

        // The wingmate fires at the ace straight through the player.
        ace.Place(centre + new Vector3(0f, 0f, -70f), 0f, 0f, 46f);
        world.Player.Place(centre, 0f, 0f, 46f);
        wingmate.Place(centre + new Vector3(0f, 0f, 30f), 0f, 0f, 46f);
        world.BrainOf(ace)!.SetTarget(world.Wingmates[1]);
        world.BrainOf(wingmate)!.SetTarget(ace);

        bool allyFired = false;
        Fight.Run(world, 1.5f, each: () => allyFired |= world.Shots.Any(s => s.Kind == DogfightShotKind.AllyLaser));

        Assert.True(allyFired);
        Assert.Equal(world.Status.Tuning.MaxShield, world.Status.Shield);
    }

    [Fact]
    public void ThePlayer_CanShootDownAnAce()
    {
        DogfightWorld world = Fight.World(Fight.Steady(aceHealth: 3), [EnemyAces.Vex]);
        Fight.ParkWingmates(world);
        Vector3 centre = world.Arena.Centre;
        Fighter ace = world.Aces[0];
        world.Status.GodMode = true;
        world.Player.Place(centre, 0f, 0f, 46f);
        ace.Place(centre + new Vector3(0f, 0f, -40f), 0f, 0f, 44f);
        world.BrainOf(ace)!.SetTarget(world.Wingmates[0]);

        Fight.Run(world, 2f, fire: Fight.Tapping);

        Assert.Equal(1, world.PlayerKills);
        Assert.Equal(1, world.Player.Kills);
        Assert.NotEqual(FighterState.Flying, ace.State);
    }

    [Fact]
    public void ADownedWingmate_FallsAndIsReportedAtZeroHealth()
    {
        DogfightWorld world = Fight.World();
        Fighter wingmate = world.Wingmates[1];

        wingmate.TakeHit(999, world.Aces[0]);
        Assert.Equal(FighterState.Falling, wingmate.State);
        Fight.Run(world, world.Tuning.FallSeconds + 0.2f);

        Assert.Equal(FighterState.Destroyed, wingmate.State);
        WingmateResult result = world.WingmateResults().Single(r => r.PilotId == wingmate.Pilot.ToString());
        Assert.Equal(0, result.Health);
        Assert.All(world.WingmateResults().Where(r => r.PilotId != wingmate.Pilot.ToString()), r => Assert.Equal(Wingmate.MaxHealth, r.Health));
    }

    [Fact]
    public void AWingmateOutOfTheRun_SitsTheFightOut()
    {
        var world = new DogfightWorld(new DogfightSetup
        {
            WingmateHealth = new Dictionary<PilotId, int> { [PilotId.Pedro] = 0, [PilotId.Maive] = 2 },
        });

        Assert.Equal(2, world.Wingmates.Count);
        Assert.DoesNotContain(world.Wingmates, w => w.Pilot == PilotId.Pedro);
        Assert.Equal(2 * world.Tuning.WingmateHullPerHealth, world.Wingmates.Single(w => w.Pilot == PilotId.Maive).MaxHealth);

        IReadOnlyList<WingmateResult> results = world.WingmateResults();
        Assert.Equal(3, results.Count);
        Assert.Equal(0, results.Single(r => r.PilotId == "Pedro").Health);
        Assert.Equal(2, results.Single(r => r.PilotId == "Maive").Health);
    }

    [Fact]
    public void TheFight_RunsFor30Seconds_WithoutAnyoneLeavingTheArenaForGood()
    {
        DogfightWorld world = Fight.World();
        world.Status.GodMode = true;

        Fight.Run(world, 30f);

        foreach (Fighter fighter in world.Fighters.Where(f => f.IsFlying))
        {
            Assert.True(ArenaBounds.HorizontalDistance(fighter.Position) < world.Arena.Radius + 150f, $"{fighter.Pilot} at {fighter.Position}");
        }
    }
}

public class DogfightSceneTests
{
    private static LevelFile Level() => new()
    {
        Id = "dogfight-test",
        Name = "Fang Ambush",
        Mode = LevelMode.Dogfight,
        Environment = EnvironmentPresets.Create(EnvironmentPreset.Space),
    };

    private static DogfightScene Scene(RunState run) => new(Level(), null, new LevelSessionOptions { Run = run, DebugKeys = false });

    [Fact]
    public void TheLevelClears_OnceEveryAceIsDown_AfterAVictoryBeat()
    {
        var run = new RunState(new CampaignFile());
        DogfightScene scene = Scene(run);
        scene.Step(Fight.Step, default, false);
        Assert.Equal(LevelOutcome.Playing, scene.Outcome);

        foreach (Fighter ace in scene.World.Aces.Take(3))
        {
            ace.TakeHit(100, scene.World.Player);
        }

        scene.Step(Fight.Step, default, false);
        Assert.Equal(LevelOutcome.Playing, scene.Outcome); // one still flying

        scene.World.Aces[3].TakeHit(100, scene.World.Player);
        scene.Step(Fight.Step, default, false);

        Assert.Equal(LevelOutcome.Cleared, scene.Outcome);
        Assert.NotNull(scene.Result);
        Assert.Equal("dogfight-test", scene.Result!.LevelId);
        Assert.Equal(3, scene.Result.Wingmates.Count);
        Assert.Equal(run.Lives, scene.Result.Lives);
        Assert.False(scene.IsFinished, "a short victory beat first");
        Assert.True(scene.Comms.Said(PilotId.Grizz, SquadDogfightCue.Victory));

        for (int i = 0; i < 60 * 10 && !scene.IsFinished; i++)
        {
            scene.Step(Fight.Step, default, false);
        }

        Assert.True(scene.IsFinished);
    }

    [Fact]
    public void ACrash_CostsALife_AndOutOfLives_IsGameOver()
    {
        var run = new RunState(new CampaignFile { Settings = new CampaignSettings { StartingLives = 1 } });
        DogfightScene scene = Scene(run);
        scene.Step(Fight.Step, default, false);

        scene.World.ForceCrash();
        for (int i = 0; i < 60 * 8 && scene.Outcome == LevelOutcome.Playing; i++)
        {
            scene.Step(Fight.Step, default, false);
        }

        Assert.Equal(0, run.Lives);
        Assert.Equal(LevelOutcome.GameOver, scene.Outcome);
        Assert.True(scene.IsFinished);
    }

    [Fact]
    public void ACrash_WithLivesLeft_RespawnsInsideTheArena()
    {
        var run = new RunState(new CampaignFile());
        DogfightScene scene = Scene(run);
        scene.Step(Fight.Step, default, false);
        scene.World.ForceCrash();

        bool respawned = false;
        for (int i = 0; i < 60 * 8 && !respawned; i++)
        {
            scene.Step(Fight.Step, default, false);
            respawned = scene.World.Events.Any(e => e.Kind == DogfightEventKind.Respawned);
        }

        Assert.True(respawned);
        Assert.Equal(2, run.Lives);
        Assert.True(scene.World.Player.IsFlying);
        Assert.True(scene.World.Arena.Contains(scene.World.Player.Position));
        Assert.Equal(LevelOutcome.Playing, scene.Outcome);
    }

    [Fact]
    public void TheOpening_HasTheSquadCheckIn_ThenTheAcesBreakIn()
    {
        DogfightScene scene = Scene(new RunState(new CampaignFile()));
        scene.World.Status.GodMode = true;

        for (int i = 0; i < 60 * 40 && scene.Comms.IsOpening; i++)
        {
            scene.Step(Fight.Step, default, false);
        }

        IReadOnlyList<DogfightLine> history = scene.Comms.History;
        Assert.Equal(PilotId.Grizz, history[0].Speaker);
        Assert.Equal(CrewCue.Intro, history[0].Cue);
        Assert.True(scene.Comms.Said(PilotId.Lizzie, CrewCue.CheckIn));
        Assert.Equal(EnemyAces.Vex, history[1].Speaker);
        Assert.Equal(AceCue.Intro, history[1].Cue);
        Assert.True(scene.Comms.Said(PilotId.Grizz, CrewCue.FormUp));
    }
}

public class EnemyAceContentTests
{
    private static string LongestLead => Roster.All.Select(p => Roster.Profile(p).SpokenName).MaxBy(n => n.Length)!;

    [Fact]
    public void EveryAce_HasAtLeastTwoLines_ForEveryCue()
    {
        foreach (PilotId ace in EnemyAces.All)
        {
            foreach (AceCue cue in Enum.GetValues<AceCue>())
            {
                Assert.True(AceLines.Variants(ace, cue).Count >= 2, $"{ace} needs two lines for {cue}");
            }
        }
    }

    [Fact]
    public void EveryAceLine_Fits_AndUsesDrawableCharacters()
    {
        foreach ((PilotId ace, AceCue cue) in AceLines.Keys)
        {
            foreach (string line in AceLines.Variants(ace, cue))
            {
                string filled = CrewLines.Fill(line, LongestLead);
                Assert.True(filled.Length <= CrewLines.MaxLength, $"\"{filled}\" is {filled.Length} characters");
                Assert.DoesNotContain("{", filled);

                string shown = filled.ToUpperInvariant();
                Assert.All(shown, c => Assert.True(PixelFont.CanDraw(c), $"'{c}' in \"{line}\" has no glyph"));
                Assert.True(PixelFont.Wrap(shown, CommsHud.CharactersPerRow).Count <= 3, $"\"{line}\" is too long");
            }
        }
    }

    [Fact]
    public void EveryPilot_HasVictoryLines_ThatFit_AndNeverNameTheLead()
    {
        foreach (PilotId pilot in Roster.All)
        {
            IReadOnlyList<string> lines = DogfightSquadLines.Variants(pilot, SquadDogfightCue.Victory);
            Assert.True(lines.Count >= 2, $"{pilot} needs two victory lines");
            Assert.All(lines, line =>
            {
                Assert.DoesNotContain(CrewLines.LeadToken, line);
                Assert.True(line.Length <= CrewLines.MaxLength);
                Assert.All(line.ToUpperInvariant(), c => Assert.True(PixelFont.CanDraw(c), $"'{c}' in \"{line}\" has no glyph"));
            });
        }
    }

    [Fact]
    public void AcePortraits_Are16x16_WithEveryColourDefined()
    {
        foreach (Portrait portrait in AcePortraits.All)
        {
            Assert.Equal(Portrait.Size, portrait.Rows.Length);
            IEnumerable<string> rows = portrait.Rows.Concat(portrait.MouthOpen.Values).Concat(portrait.Blink.Values);
            foreach (string row in rows)
            {
                Assert.True(row.Length == Portrait.Size, $"row is {row.Length} wide: {row}");
                Assert.All(row, key => Assert.True(key == '.' || portrait.Palette.ContainsKey(key), $"No colour for '{key}' in {row}"));
            }
        }
    }

    [Fact]
    public void Aces_HaveProfiles_ButCantJoinTheSquad()
    {
        foreach (PilotId ace in EnemyAces.All)
        {
            PilotProfile profile = Roster.Profile(ace);
            Assert.Equal(ace, profile.Id);
            Assert.Equal(ace.Value.ToUpperInvariant(), profile.Name);
            Assert.Same(profile.Portrait, Portraits.For(ace));
            Assert.DoesNotContain(ace, Roster.All);
            Assert.False(Roster.IsKnown(ace.Value));
        }

        Assert.Equal(4, EnemyAces.All.Distinct().Count());
        Assert.Equal(4, EnemyAces.All.Select(a => Roster.Profile(a).Livery.Accent).Distinct().Count());
    }

    [Fact]
    public void Geometry_OnTail_NeedsToBeBehindAndPointingAtIt()
    {
        var handling = new FighterHandling(1f, 1f, 1f, 0.5f);
        var prey = new Fighter(FighterSide.Squad, PilotId.Grizz, handling, 1);
        var hunter = new Fighter(FighterSide.Rivals, EnemyAces.Vex, handling, 1);
        prey.Place(Vector3.Zero, 0f, 0f, 40f);

        hunter.Place(new Vector3(0f, 0f, 50f), 0f, 0f, 40f); // behind, same way
        Assert.True(DogfightGeometry.IsOnTail(hunter, prey, 120f));

        hunter.Place(new Vector3(0f, 0f, -50f), MathF.PI, 0f, 40f); // in front, head-on
        Assert.False(DogfightGeometry.IsOnTail(hunter, prey, 120f));

        hunter.Place(new Vector3(0f, 0f, 200f), 0f, 0f, 40f); // too far
        Assert.False(DogfightGeometry.IsOnTail(hunter, prey, 120f));
    }
}
