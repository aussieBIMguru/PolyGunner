using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Crew;
using PolyGunner.Game.Enemies;
using PolyGunner.Game.Flight;
using PolyGunner.Game.Hud;
using PolyGunner.Tests.Combat;

namespace PolyGunner.Tests.Crew;

/// <summary>Ship, combat and crew on the straight test rail.</summary>
internal sealed class CrewArena
{
    public CrewArena(IEnumerable<CrewEventCue>? cues = null, SquadSetup? squad = null)
    {
        Squad = new Squadron(cues ?? [], squad: squad) { AssistsEnabled = false };
    }

    // God mode, so stray bandit shots can't crash the player mid-test.
    public PlayerShip Ship { get; } = new() { GodMode = true };

    public CombatWorld World { get; } = Arena.World();

    public Squadron Squad { get; }

    public void Run(float seconds)
    {
        int steps = (int)MathF.Round(seconds / Arena.Step);
        for (int i = 0; i < steps; i++)
        {
            Ship.Update(Arena.Step, FlightControls.None);
            World.Update(Arena.Step, Ship, false);
            Squad.Update(Arena.Step, Ship, World);
        }
    }

    public bool Said(PilotId member, CrewCue cue) =>
        Squad.Comms.History.Any(line => line.Speaker == member && line.Cue == cue);
}

public class ChaseEventTests
{
    [Fact]
    public void PlayerKillsTheFugitive_WingmateComplainsAboutTheStolenKill()
    {
        var arena = new CrewArena();
        Assert.True(arena.Squad.Trigger(CrewEventKind.Chase, arena.Ship, arena.World, PilotId.Maive));
        var chase = Assert.IsType<ChaseEvent>(arena.Squad.ActiveEvent);
        Assert.True(arena.Said(PilotId.Maive, CrewCue.ChaseStart));

        arena.Run(1f);
        chase.Fugitive.TakeDamage(99, byPlayer: true);
        arena.Run(0.1f);

        Assert.True(arena.Said(PilotId.Maive, CrewCue.KillStolen));
        Assert.Equal(1, arena.World.Hits);
        Assert.Equal(0, arena.Squad.Get(PilotId.Maive).Kills);
    }

    [Fact]
    public void LeftAlone_TheWingmateGetsTheKill()
    {
        var arena = new CrewArena();
        arena.Squad.Trigger(CrewEventKind.Chase, arena.Ship, arena.World, PilotId.Pedro);
        var chase = Assert.IsType<ChaseEvent>(arena.Squad.ActiveEvent);

        arena.Run(ChaseEvent.WingmateHitsFrom - 0.5f);
        Assert.True(chase.Fugitive.IsActive, "The player should get a few seconds' chance first");

        arena.Run(4f);

        Assert.True(chase.Fugitive.IsDestroyed);
        Assert.False(chase.Fugitive.LastHitByPlayer);
        Assert.True(arena.Said(PilotId.Pedro, CrewCue.ChaseGotIt));
        Assert.Equal(1, arena.Squad.Get(PilotId.Pedro).Kills);
        Assert.Equal(0, arena.World.Hits);
    }

    [Fact]
    public void Fugitive_ComesFromBehind_ThenRunsAheadOfThePlayer()
    {
        var arena = new CrewArena();
        arena.Squad.Trigger(CrewEventKind.Chase, arena.Ship, arena.World, PilotId.Lizzie);
        var chase = Assert.IsType<ChaseEvent>(arena.Squad.ActiveEvent);

        Assert.True(chase.Fugitive.Position.Z < arena.Ship.RailDistance);
        arena.Run(3f);
        Assert.InRange(chase.Fugitive.Position.Z - arena.Ship.RailDistance, 25f, 60f);
        Assert.True(arena.Squad.Get(PilotId.Lizzie).IsOnScreen);
    }

    [Fact]
    public void AfterTheChase_TheWingmateFliesOff()
    {
        var arena = new CrewArena();
        arena.Squad.Trigger(CrewEventKind.Chase, arena.Ship, arena.World, PilotId.Lizzie);

        arena.Run(16f);

        Assert.Null(arena.Squad.ActiveEvent);
        Assert.False(arena.Squad.Get(PilotId.Lizzie).IsOnScreen);
    }
}

public class RescueEventTests
{
    [Fact]
    public void Ignored_AfterAGracePeriod_TheWingmateTakesHits()
    {
        var arena = new CrewArena();
        arena.Squad.Trigger(CrewEventKind.Rescue, arena.Ship, arena.World, PilotId.Lizzie);
        Wingmate lizzie = arena.Squad.Get(PilotId.Lizzie);
        Assert.True(arena.Said(PilotId.Lizzie, CrewCue.RescuePlea));
        Assert.Equal(PilotId.Lizzie, arena.Squad.InTrouble);

        arena.Run(RescueEvent.GraceSeconds + (RescueEvent.HitIntervalMin * 0.5f) - 0.1f);
        Assert.Equal(Wingmate.MaxHealth, lizzie.Health);

        arena.Run(((RescueEvent.HitIntervalMax - RescueEvent.HitIntervalMin) * 0.5f) + 0.2f);
        Assert.Equal(Wingmate.MaxHealth - 1, lizzie.Health);
        Assert.True(arena.Said(PilotId.Lizzie, CrewCue.RescueHit));
    }

    [Fact]
    public void PursuersShotDown_TheWingmateThanksYou()
    {
        var arena = new CrewArena();
        arena.Squad.Trigger(CrewEventKind.Rescue, arena.Ship, arena.World, PilotId.Pedro);
        var rescue = Assert.IsType<RescueEvent>(arena.Squad.ActiveEvent);

        arena.Run(1f);
        foreach (Bandit bandit in rescue.Pursuers)
        {
            bandit.TakeDamage(99, byPlayer: true);
        }

        arena.Run(0.1f);

        Assert.True(arena.Said(PilotId.Pedro, CrewCue.Rescued));
        Assert.Equal(Wingmate.MaxHealth, arena.Squad.Get(PilotId.Pedro).Health);
        Assert.Null(arena.Squad.InTrouble);
    }

    [Fact]
    public void Pursuers_ShootAtTheWingmate()
    {
        var arena = new CrewArena();
        arena.Squad.Trigger(CrewEventKind.Rescue, arena.Ship, arena.World, PilotId.Maive);

        arena.Run(1f);
        Assert.DoesNotContain(arena.World.Projectiles.Active.ToArray(), p => p.Owner == ProjectileOwner.Enemy);

        arena.Run(RescueEvent.GraceSeconds + 0.5f);

        Assert.Contains(arena.World.Projectiles.Active.ToArray(), p => p.Owner == ProjectileOwner.Enemy);
    }

    [Fact]
    public void IgnoredOftenEnough_TheWingmatePullsOutForGood()
    {
        var arena = new CrewArena();
        Wingmate pedro = arena.Squad.Get(PilotId.Pedro);

        for (int attempt = 0; attempt < 4 && !pedro.IsOut; attempt++)
        {
            arena.Squad.Trigger(CrewEventKind.Rescue, arena.Ship, arena.World, PilotId.Pedro);
            arena.Run(14f);
        }

        Assert.True(pedro.IsOut);
        Assert.True(arena.Said(PilotId.Pedro, CrewCue.PullingOut));

        // Asking for Pedro again gets someone else.
        arena.Run(5f);
        Assert.True(arena.Squad.Trigger(CrewEventKind.Chase, arena.Ship, arena.World, PilotId.Pedro));
        Assert.NotEqual(PilotId.Pedro, arena.Squad.ActiveEvent!.Wingmate.Member);
    }

    [Fact]
    public void Reset_BringsLostWingmatesBack()
    {
        var arena = new CrewArena();
        Wingmate maive = arena.Squad.Get(PilotId.Maive);
        while (!maive.IsOut)
        {
            maive.TakeHit();
        }

        arena.Squad.Reset();

        Assert.False(maive.IsOut);
        Assert.Equal(Wingmate.MaxHealth, maive.Health);
    }
}

public class SquadronTests
{
    [Fact]
    public void Cue_StartsItsEventWhenThePlayerReachesIt()
    {
        var arena = new CrewArena([new CrewEventCue(100f, CrewEventKind.Chase, PilotId.Pedro)]);
        arena.Ship.RailDistance = 90f;

        arena.Run(0.1f);
        Assert.Null(arena.Squad.ActiveEvent);

        arena.Run(0.5f);
        var chase = Assert.IsType<ChaseEvent>(arena.Squad.ActiveEvent);
        Assert.Equal(PilotId.Pedro, chase.Wingmate.Member);
    }

    [Fact]
    public void ACueForAPilotNotInTheSquad_IsFlownByAnotherWingmate()
    {
        var squad = new SquadSetup(PilotId.Sable, [PilotId.Rook, PilotId.Brock, PilotId.Rivet]);
        var arena = new CrewArena([new CrewEventCue(100f, CrewEventKind.Chase, PilotId.Pedro)], squad);
        arena.Ship.RailDistance = 99f;

        arena.Run(0.5f);

        var chase = Assert.IsType<ChaseEvent>(arena.Squad.ActiveEvent);
        Assert.Contains(chase.Wingmate.Member, squad.Wingmates);
    }

    [Fact]
    public void ACustomSquad_RollCallIsLedByTheLead_AndAddressesThem()
    {
        var squad = new SquadSetup(PilotId.Sable, [PilotId.Rook, PilotId.Grizz, PilotId.Rivet]);
        var arena = new CrewArena([new CrewEventCue(10f, CrewEventKind.Intro)], squad);

        arena.Run(30f);

        List<CommsLine> lines = arena.Squad.Comms.History.ToList();
        Assert.Equal(PilotId.Sable, lines[0].Speaker);
        Assert.Equal(CrewCue.Intro, lines[0].Cue);
        Assert.Equal(["Grizz", "Rivet", "Rook"], lines.Where(l => l.Cue == CrewCue.CheckIn).Select(l => l.Speaker.Value).Order());
        Assert.Equal(CrewCue.FormUp, lines.Last(l => l.Speaker == PilotId.Sable).Cue);
        Assert.All(lines, l => Assert.DoesNotContain("{lead}", l.Text));
    }

    [Fact]
    public void IntroCue_IsGrizzOnTheRadio()
    {
        var arena = new CrewArena([new CrewEventCue(10f, CrewEventKind.Intro, PilotId.Grizz)]);

        arena.Run(0.5f);

        Assert.True(arena.Said(PilotId.Grizz, CrewCue.Intro));
        Assert.Equal(PilotId.Grizz, arena.Squad.Comms.Current?.Speaker);
    }

    [Fact]
    public void RollCall_EveryWingmateChecksIn_ThenGrizzFormsUp()
    {
        var arena = new CrewArena([new CrewEventCue(10f, CrewEventKind.Intro, PilotId.Grizz)]);

        arena.Run(30f);

        List<CommsLine> lines = arena.Squad.Comms.History.ToList();
        Assert.Equal(CrewCue.Intro, lines[0].Cue);
        Assert.Equal(
            arena.Squad.Squad.Wingmates.Select(m => m.Value).Order(),
            lines.Where(l => l.Cue == CrewCue.CheckIn).Select(l => l.Speaker.Value).Order());
        Assert.Equal(CrewCue.FormUp, lines.Last(l => l.Speaker == PilotId.Grizz).Cue);
        Assert.True(lines.FindIndex(l => l.Cue == CrewCue.FormUp) > lines.FindLastIndex(l => l.Cue == CrewCue.CheckIn));
        Assert.False(arena.Squad.IsRollCallActive);
    }

    [Fact]
    public void RollCall_SkipsWingmatesWhoAreOut()
    {
        var arena = new CrewArena([new CrewEventCue(10f, CrewEventKind.Intro, PilotId.Grizz)]);
        Wingmate pedro = arena.Squad.Get(PilotId.Pedro);
        while (!pedro.IsOut)
        {
            pedro.TakeHit();
        }

        arena.Run(30f);

        Assert.False(arena.Said(PilotId.Pedro, CrewCue.CheckIn));
        Assert.True(arena.Said(PilotId.Lizzie, CrewCue.CheckIn));
        Assert.True(arena.Said(PilotId.Grizz, CrewCue.FormUp));
    }

    [Fact]
    public void ChaserOnTheTail_AWingmateShoutsToBrake_ThenCheersTheOvershoot()
    {
        var arena = new CrewArena();
        arena.World.Add(new Chaser(new Vector3(0f, 0f, -40f)));

        arena.Run(6f);
        Assert.Contains(arena.Squad.Comms.History, l => l.Cue == CrewCue.BogeyOnSix && l.Speaker != PilotId.Grizz);

        var brake = new FlightControls(Vector2.Zero, false, true, false, false, false, false);
        for (int i = 0; i < 96; i++)
        {
            arena.Ship.Update(Arena.Step, brake);
            arena.World.Update(Arena.Step, arena.Ship, false);
            arena.Squad.Update(Arena.Step, arena.Ship, arena.World);
        }

        arena.Run(1f);
        Assert.Contains(arena.Squad.Comms.History, l => l.Cue == CrewCue.Overshot);
    }

    [Fact]
    public void ChaserLeftOnTheTail_GetsANagToBrake()
    {
        var arena = new CrewArena();
        arena.World.Add(new Chaser(new Vector3(0f, 0f, -40f)));

        arena.Run(14f);

        Assert.Contains(arena.Squad.Comms.History, l => l.Cue == CrewCue.TailReminder);
    }

    [Fact]
    public void PlayerCrash_AWingmateCriesOut_AndGrizzAnswersOnRespawn()
    {
        var arena = new CrewArena();
        arena.Run(0.1f);
        arena.Ship.ForceCrash(); // as combat would, after the ship's own update
        arena.Squad.Update(Arena.Step, arena.Ship, arena.World);

        CommsLine? cry = arena.Squad.Comms.Current;
        Assert.NotNull(cry);
        Assert.Equal(CrewCue.PlayerCrashed, cry.Cue);
        Assert.NotEqual(PilotId.Grizz, cry.Speaker);
        Assert.Equal(CommsPriority.Critical, cry.Priority);

        arena.Run(8f); // no ground on the test rail: the wreck explodes on its timer, then respawns
        Assert.True(arena.Ship.IsFlying);
        Assert.True(arena.Said(PilotId.Grizz, CrewCue.Respawned));
    }

    [Fact]
    public void Assist_ShootsSomethingAhead_WithoutCreditingThePlayer()
    {
        var arena = new CrewArena();
        var target = new DummyEnemy(new Vector3(2f, 1f, 60f));
        arena.World.Add(target);

        Assert.True(arena.Squad.Trigger(CrewEventKind.Assist, arena.Ship, arena.World, PilotId.Lizzie));
        arena.Run(6f);

        Assert.True(target.IsDestroyed);
        Assert.Equal(0, arena.World.Hits);
        Assert.True(arena.Said(PilotId.Lizzie, CrewCue.Assist));
    }

    [Fact]
    public void Assist_WithNothingToShoot_DoesNotStart()
    {
        var arena = new CrewArena();

        Assert.False(arena.Squad.Trigger(CrewEventKind.Assist, arena.Ship, arena.World));
        Assert.Null(arena.Squad.ActiveEvent);
    }

    [Fact]
    public void TestCourseCues_SpreadEventsThroughTheLevel()
    {
        IReadOnlyList<CrewEventCue> cues = TestCourseCrewEvents.Create(12000f);

        CrewEventCue[] events = cues.Where(c => c.Kind != CrewEventKind.Intro).ToArray();
        Assert.Equal(8, events.Length);
        Assert.All(events, c => Assert.InRange(c.At, 500f, 12000f));
        Assert.Contains(events, c => c.Kind == CrewEventKind.Chase);
        Assert.Contains(events, c => c.Kind == CrewEventKind.Rescue);
    }
}

public class WingmateFireTests
{
    [Fact]
    public void AllyShot_KillsAnEnemy_ButNotForThePlayersHitCount()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip();
        var dummy = new DummyEnemy(new Vector3(0f, 0f, 40f));
        world.Add(dummy);

        world.FireAlly(new Vector3(0f, 0f, 5f), new Vector3(0f, 0f, ship.Speed + 150f));
        Arena.Run(world, ship, 30);

        Assert.True(dummy.IsDestroyed);
        Assert.Equal(0, world.Hits);
        Assert.Empty(world.Pickups);
    }

    [Fact]
    public void CrashingShip_CantShoot_OrBeHit()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip();
        ship.ForceCrash();
        float shield = ship.Shield;

        world.Update(Arena.Step, ship, fireHeld: true);
        Assert.DoesNotContain(world.Projectiles.Active.ToArray(), p => p.Owner == ProjectileOwner.Player);

        world.Projectiles.Spawn(new Projectile
        {
            Kind = ProjectileKind.EnemyBolt,
            Owner = ProjectileOwner.Enemy,
            Position = RailSpace.Of(ship) + new Vector3(0f, 0f, 2f),
            Velocity = new Vector3(0f, 0f, ship.Speed - 30f),
            Radius = 0.5f,
            ShieldDamage = 10f,
            Life = 2f,
        });
        CombatStepResult result = world.Update(Arena.Step, ship, false);

        Assert.False(result.PlayerHit);
        Assert.Equal(shield, ship.Shield);
    }
}

public class CommsChannelTests
{
    private static CommsLine Line(PilotId who, string text, CommsPriority priority = CommsPriority.Reaction) =>
        new(who, CrewCue.Assist, text, priority);

    private static void Run(CommsChannel comms, SoundQueue sounds, float seconds)
    {
        for (float t = 0f; t < seconds; t += 1f / 60f)
        {
            comms.Update(1f / 60f, sounds);
        }
    }

    [Fact]
    public void Line_SlidesIn_TypesOut_WithVoice_ThenCloses()
    {
        var comms = new CommsChannel();
        var sounds = new SoundQueue();
        comms.Say(Line(PilotId.Pedro, "Target eliminated. As predicted."));

        Run(comms, sounds, CommsChannel.SlideSeconds + 0.3f);
        Assert.True(comms.IsTalking);
        Assert.InRange(comms.VisibleCharacters, 1, 31);
        Assert.True(sounds.Contains(Sfx.CommsOpen));
        Assert.True(sounds.Contains(Sfx.VoicePedro));
        Assert.False(sounds.Contains(Sfx.VoiceLizzie));

        Run(comms, sounds, 5f);
        Assert.Null(comms.Current);
        Assert.True(sounds.Contains(Sfx.CommsClose));
    }

    [Fact]
    public void BusyChannel_QueuesByPriority()
    {
        var comms = new CommsChannel();
        var sounds = new SoundQueue();
        comms.Say(Line(PilotId.Grizz, "First."));
        comms.Say(Line(PilotId.Maive, "Banter.", CommsPriority.Banter));
        comms.Say(Line(PilotId.Lizzie, "Help!", CommsPriority.Urgent));

        Assert.Equal(PilotId.Grizz, comms.Current?.Speaker);
        Run(comms, sounds, 2.2f);
        Assert.Equal(PilotId.Lizzie, comms.Current?.Speaker);
    }

    [Fact]
    public void CriticalLine_CutsIn()
    {
        var comms = new CommsChannel();
        comms.Say(Line(PilotId.Grizz, "All wings, form up. Keep it tight and stay sharp."));
        comms.Say(Line(PilotId.Maive, "GRIZZ! Nooo!", CommsPriority.Critical));

        Assert.Equal(PilotId.Maive, comms.Current?.Speaker);
    }

    [Fact]
    public void StaleBanter_IsDropped()
    {
        var comms = new CommsChannel();
        var sounds = new SoundQueue();
        comms.Say(Line(PilotId.Grizz, "A long line that keeps the channel busy for quite a while, honestly, far too long."));
        comms.Say(Line(PilotId.Maive, "Old news.", CommsPriority.Banter));

        Run(comms, sounds, 3.5f);

        Assert.Equal(0, comms.QueuedCount);
    }
}

public class CrewContentTests
{
    /// <summary>The longest pilot name, so length checks hold whoever leads.</summary>
    private static string LongestLead => Roster.All.Select(p => Roster.Profile(p).SpokenName).MaxBy(n => n.Length)!;

    [Fact]
    public void EveryPilot_HasAtLeastTwoVariants_ForEveryCue_AsLeadAndAsWingmate()
    {
        foreach (PilotId pilot in Roster.All)
        {
            foreach (CrewCue cue in CrewLines.WingmateCues.Concat(CrewLines.LeadCues))
            {
                Assert.True(CrewLines.Variants(pilot, cue).Count >= 2, $"{pilot} needs two lines for {cue}");
            }
        }
    }

    [Fact]
    public void EveryLine_Is90CharactersOrLess_WithTheLongestLeadName()
    {
        foreach ((PilotId member, CrewCue cue) in CrewLines.Keys)
        {
            foreach (string line in CrewLines.Variants(member, cue))
            {
                string filled = CrewLines.Fill(line, LongestLead);
                Assert.True(filled.Length <= CrewLines.MaxLength, $"\"{filled}\" is {filled.Length} characters");
                Assert.DoesNotContain("{", filled);
            }
        }
    }

    [Fact]
    public void LeadLines_NeverNameTheLeadInTheThirdPerson()
    {
        // The lead's own lines are spoken by the lead, so they can't address "{lead}".
        foreach (PilotId pilot in Roster.All)
        {
            foreach (CrewCue cue in CrewLines.LeadCues)
            {
                Assert.All(CrewLines.Variants(pilot, cue), line => Assert.DoesNotContain(CrewLines.LeadToken, line));
            }
        }
    }

    [Fact]
    public void LinesAddressWhoeverLeads()
    {
        string? line = CrewLines.Pick(PilotId.Maive, CrewCue.KillStolen, new Random(2), "Sable");
        Assert.NotNull(line);
        Assert.DoesNotContain("{lead}", line);
        Assert.DoesNotContain("Grizz", string.Join(' ', CrewLines.Variants(PilotId.Lizzie, CrewCue.RescuePlea)));
    }

    [Fact]
    public void EveryLine_UsesDrawableCharacters_AndFitsTheWindow()
    {
        foreach ((PilotId member, CrewCue cue) in CrewLines.Keys)
        {
            foreach (string line in CrewLines.Variants(member, cue))
            {
                string shown = CrewLines.Fill(line, LongestLead).ToUpperInvariant();
                Assert.All(shown, c => Assert.True(PixelFont.CanDraw(c), $"'{c}' in \"{line}\" has no glyph"));
                Assert.True(PixelFont.Wrap(shown, CommsHud.CharactersPerRow).Count <= 3, $"\"{line}\" is too long");
            }
        }
    }

    [Fact]
    public void Portraits_Are16x16_WithEveryColourDefined()
    {
        foreach (Portrait portrait in Portraits.All)
        {
            Assert.Equal(Portrait.Size, portrait.Rows.Length);
            IEnumerable<string> rows = portrait.Rows.Concat(portrait.MouthOpen.Values).Concat(portrait.Blink.Values);
            foreach (string row in rows)
            {
                Assert.Equal(Portrait.Size, row.Length);
                Assert.All(row, key => Assert.True(key == '.' || portrait.Palette.ContainsKey(key), $"No colour for '{key}' in {row}"));
            }
        }
    }

    [Fact]
    public void Wrap_BreaksAtSpaces()
    {
        List<string> rows = PixelFont.Wrap("ONE TWO THREE FOUR", 9);

        Assert.Equal(["ONE TWO", "THREE", "FOUR"], rows);
    }

    [Fact]
    public void Wrap_SplitsOverlongWords()
    {
        Assert.Equal(["ABCD", "EF"], PixelFont.Wrap("ABCDEF", 4));
    }
}
