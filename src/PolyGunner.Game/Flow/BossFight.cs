using System.Numerics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Crew;
using PolyGunner.Game.Data;
using PolyGunner.Game.Enemies;
using PolyGunner.Game.Flight;

namespace PolyGunner.Game.Flow;

/// <summary>Where a boss fight has got to.</summary>
public enum BossPhase
{
    /// <summary>The player hasn't reached the goal yet.</summary>
    Waiting,

    /// <summary>The boss is up and fighting.</summary>
    Fighting,

    /// <summary>The boss is beaten and going up in a chain of explosions.</summary>
    Defeated,

    /// <summary>All over: time for the squad to form up.</summary>
    Done,
}

/// <summary>What happened in a boss fight this step.</summary>
[Flags]
public enum BossEvents
{
    None = 0,
    Started = 1,
    Exposed = 2,
    Defeated = 4,
    Finished = 8,
}

/// <summary>
/// The boss fight at the end of a level: puts the boss in, keeps the crew chipping in now and then, passes the boss's
/// callouts on to the scene, and once the boss is destroyed clears the field and plays out its death throes. The
/// fight lasts as long as it takes (the rail runs on past the goal); crashing out of it puts the player back at the
/// last checkpoint and the fight starts afresh (a long boss sequence resumes from the stage it had reached). Pure.
/// </summary>
public sealed class BossFight
{
    /// <summary>How long the boss takes to blow apart.</summary>
    public const float DefeatSeconds = 3f;

    /// <summary>How often a wingmate swoops in to help.</summary>
    public const float AssistInterval = 14f;

    private const float FirstAssistDelay = 12f;
    private const float BlastInterval = 0.16f;

    private readonly Random _random = new(19);
    private readonly List<BossCallout> _callouts = [];
    private float _assistTimer;
    private float _defeatTime;
    private float _blastTimer;
    private int _resumeStage;
    private Vector3 _wreck;

    /// <summary>Creates the fight for a boss id from <see cref="BossCatalog"/>.</summary>
    public BossFight(string bossId)
    {
        BossId = bossId;
    }

    public string BossId { get; }

    /// <summary>The name on the health bar.</summary>
    public string Name => Boss?.DisplayName ?? BossCatalog.NameOf(BossId).ToUpperInvariant();

    public BossPhase Phase { get; private set; }

    /// <summary>The boss, once the fight has started.</summary>
    public BossEnemy? Boss { get; private set; }

    /// <summary>True while the health bar should show.</summary>
    public bool ShowsHealthBar => Phase is BossPhase.Fighting or BossPhase.Defeated;

    /// <summary>The boss's remaining health, 0..1.</summary>
    public float HealthFraction => Phase == BossPhase.Fighting && Boss is { } boss ? boss.HealthFraction : Phase == BossPhase.Waiting ? 1f : 0f;

    /// <summary>True while the boss can be hurt (the health bar flashes).</summary>
    public bool IsVulnerableNow => Phase == BossPhase.Fighting && Boss is { IsVulnerableNow: true };

    /// <summary>The boss's objective line (a countdown, parts left), while fighting.</summary>
    public string? Objective => Phase == BossPhase.Fighting ? Boss?.Objective : null;

    /// <summary>Banners the boss asked for since the scene last looked.</summary>
    public IReadOnlyList<BossCallout> Callouts => _callouts;

    /// <summary>Makes the boss for <paramref name="bossId"/>, <paramref name="stage"/> stages in, ahead of the player.</summary>
    public static BossEnemy Create(string bossId, Vector3 playerPosition, int stage = 0) => bossId switch
    {
        TrainingBot.Id => new TrainingBot(playerPosition),
        AsteroidHarvester.Id => new AsteroidHarvester(playerPosition),
        Battlecruiser.Id => new Battlecruiser(playerPosition, stage),
        RoboWarrior.Id => new RoboWarrior(playerPosition),
        AstroSpider.Id => new AstroSpider(playerPosition),
        UltraTank.Id => new UltraTank(playerPosition),
        Hydra.Id => new Hydra(playerPosition),
        Silverback.Id => new Silverback(playerPosition),
        Squid.Id => new Squid(playerPosition),
        LavaCrab.Id => new LavaCrab(playerPosition),
        Phantom.Id => new Phantom(playerPosition),
        Terraformer.Id => new Terraformer(playerPosition),
        Combiner.Id => new Combiner(playerPosition, stage),
        FangClaw.Id => new FangClaw(playerPosition),
        _ => new PirateStation(playerPosition),
    };

    /// <summary>Brings the boss in ahead of the player.</summary>
    public BossEvents Start(CombatWorld combat, PlayerShip ship)
    {
        if (Phase != BossPhase.Waiting)
        {
            return BossEvents.None;
        }

        Boss = Create(BossId, RailSpace.Of(ship), _resumeStage);
        combat.Add(Boss);
        Phase = BossPhase.Fighting;
        _assistTimer = FirstAssistDelay;
        return BossEvents.Started;
    }

    /// <summary>Advances the fight. Call after combat and before the crew.</summary>
    public BossEvents Update(float deltaSeconds, CombatWorld combat, PlayerShip ship, Squadron? squad)
    {
        _callouts.Clear();
        switch (Phase)
        {
            case BossPhase.Fighting:
                return UpdateFighting(deltaSeconds, combat, ship, squad);

            case BossPhase.Defeated:
                return UpdateDefeated(deltaSeconds, combat, ship);

            default:
                return BossEvents.None;
        }
    }

    /// <summary>
    /// Back to before the fight (the player respawned at a checkpoint before the goal). A boss that was beaten stays
    /// beaten; a long sequence remembers the stage it had reached.
    /// </summary>
    public void Reset()
    {
        if (Phase is BossPhase.Defeated or BossPhase.Done)
        {
            return;
        }

        _resumeStage = Math.Max(_resumeStage, Boss?.Stage ?? 0);
        Boss = null;
        Phase = BossPhase.Waiting;
        _defeatTime = 0f;
    }

    /// <summary>Forgets everything, the stage reached included (a full restart of the level).</summary>
    public void Restart()
    {
        Boss = null;
        Phase = BossPhase.Waiting;
        _defeatTime = 0f;
        _resumeStage = 0;
    }

    private BossEvents UpdateFighting(float deltaSeconds, CombatWorld combat, PlayerShip ship, Squadron? squad)
    {
        if (Boss is not { } boss)
        {
            return BossEvents.None;
        }

        BossEvents events = BossEvents.None;
        if (boss is PirateStation { BecameExposed: true })
        {
            events |= BossEvents.Exposed;
        }

        while (boss.TryTakeCallout(out BossCallout callout))
        {
            _callouts.Add(callout);
        }

        if (boss.IsDestroyed)
        {
            _wreck = boss.WreckPosition;
            combat.ClearHostiles();
            Phase = BossPhase.Defeated;
            _defeatTime = 0f;
            _blastTimer = 0f;
            return events | BossEvents.Defeated;
        }

        if (!boss.IsActive)
        {
            // Lost somehow (it never should be): bring it back rather than leave the player flying forever.
            Phase = BossPhase.Waiting;
            _resumeStage = Math.Max(_resumeStage, boss.Stage);
            return events | Start(combat, ship);
        }

        // The crew chip in now and then.
        _assistTimer -= deltaSeconds;
        if (_assistTimer <= 0f && squad is not null && ship.IsFlying)
        {
            _assistTimer = squad.TryAssist(ship, combat) ? AssistInterval : 2f;
        }

        return events;
    }

    private BossEvents UpdateDefeated(float deltaSeconds, CombatWorld combat, PlayerShip ship)
    {
        _defeatTime += deltaSeconds;

        // The wreck drifts on with the player while it blows apart, then goes up in one last big one.
        _wreck += new Vector3(0f, -1.5f * deltaSeconds, ship.Speed * deltaSeconds);
        _blastTimer -= deltaSeconds;
        if (_blastTimer <= 0f && _defeatTime < DefeatSeconds - 0.4f)
        {
            _blastTimer = BlastInterval;
            var offset = new Vector3((_random.NextSingle() - 0.5f) * 22f, (_random.NextSingle() - 0.5f) * 12f, (_random.NextSingle() - 0.5f) * 8f);
            combat.Explosions.Explode(_wreck + offset, new Vector3(0f, 0f, ship.Speed), 1.5f + (_random.NextSingle() * 2f));
            combat.Sounds.Play(_random.Next(3) == 0 ? Sfx.ExplosionLarge : Sfx.ExplosionSmall, 0.9f, 0.8f + (_random.NextSingle() * 0.4f));
        }

        if (_defeatTime < DefeatSeconds)
        {
            return BossEvents.None;
        }

        combat.Explosions.Explode(_wreck, new Vector3(0f, 0f, ship.Speed), 7f);
        combat.Sounds.Play(Sfx.BossExplosion);
        Phase = BossPhase.Done;
        return BossEvents.Finished;
    }
}
