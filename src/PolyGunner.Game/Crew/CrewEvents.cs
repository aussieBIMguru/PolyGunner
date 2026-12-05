using System.Numerics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Enemies;
using PolyGunner.Game.Flight;

namespace PolyGunner.Game.Crew;

/// <summary>
/// A crew event in progress: brings a wingmate on screen, runs the scene, says the lines,
/// then flies the wingmate away. Subclasses run the part before the outcome in <see cref="Play"/>.
/// </summary>
public abstract class CrewEvent
{
    private const float PeelOffAhead = 170f;
    private const float PeelOffSeconds = 5f;
    private const float FallSeconds = 3.5f;

    private float _exitTime;

    /// <summary>Creates an event for <paramref name="wingmate"/>.</summary>
    protected CrewEvent(Squadron squadron, Wingmate wingmate)
    {
        Squadron = squadron;
        Wingmate = wingmate;
    }

    /// <summary>Which kind of event this is.</summary>
    public abstract CrewEventKind Kind { get; }

    public Wingmate Wingmate { get; }

    /// <summary>Seconds since the event started.</summary>
    public float Time { get; private set; }

    /// <summary>True once the outcome is decided and the wingmate is leaving.</summary>
    public bool IsResolved { get; private set; }

    /// <summary>True when the wingmate has gone and the squadron can start something else.</summary>
    public bool IsFinished { get; private set; }

    /// <summary>True while the wingmate needs the player's help (the HUD marks them).</summary>
    public virtual bool WingmateInTrouble => false;

    protected Squadron Squadron { get; }

    /// <summary>Advances the event.</summary>
    public void Update(float deltaSeconds, PlayerShip ship, CombatWorld combat)
    {
        Time += deltaSeconds;

        if (!IsResolved)
        {
            Play(deltaSeconds, ship, combat);
            return;
        }

        // ---- Leaving: climb away ahead, or (shot out) fall behind --------------------------
        _exitTime += deltaSeconds;
        float ahead = Wingmate.Position.Z - ship.RailDistance;

        if (Wingmate.IsFalling)
        {
            if (_exitTime > FallSeconds || ahead < -20f)
            {
                Finish();
            }

            return;
        }

        Wingmate.Goal = new Vector3(Wingmate.Position.X * 1.3f, Wingmate.Position.Y + 18f, ship.RailDistance + PeelOffAhead + 60f);
        Wingmate.GoalVelocity = new Vector3(0f, 0f, ship.Speed + 45f);

        if (ahead > PeelOffAhead || _exitTime > PeelOffSeconds)
        {
            Finish();
        }
    }

    /// <summary>Ends the event at once (restart, or a debug trigger replacing it).</summary>
    public virtual void Abort()
    {
        Finish();
    }

    /// <summary>The event's own logic until <see cref="Resolve"/> is called.</summary>
    protected abstract void Play(float deltaSeconds, PlayerShip ship, CombatWorld combat);

    /// <summary>The outcome is decided: the wingmate starts leaving.</summary>
    protected void Resolve() => IsResolved = true;

    /// <summary>A shot from the wingmate at a moving target, led so it connects; <paramref name="miss"/> offsets the aim.</summary>
    protected static void FireAt(Wingmate wingmate, CombatWorld combat, Vector3 target, Vector3 targetVelocity, Vector3 miss = default)
    {
        const float shotSpeed = 150f;
        Vector3 muzzle = wingmate.Position + new Vector3(0f, 0f, 1.5f);

        // Lead in the wingmate's frame: the shot leaves at its velocity plus the muzzle speed.
        Vector3 relativeVelocity = targetVelocity - wingmate.Velocity;
        float time = Vector3.Distance(target, muzzle) / shotSpeed;
        Vector3 aimPoint = target + (relativeVelocity * time) + miss;
        Vector3 direction = aimPoint - muzzle;
        if (direction.LengthSquared() < 1e-4f)
        {
            return;
        }

        combat.FireAlly(muzzle, (Vector3.Normalize(direction) * shotSpeed) + wingmate.Velocity);
    }

    private void Finish()
    {
        IsResolved = true;
        IsFinished = true;
        Wingmate.Disappear();
    }
}

/// <summary>
/// Chase: a bandit breaks past over the player's shoulder with a wingmate on its tail. The wingmate's
/// shots go wide for a few seconds (the player's chance), then they land. Shoot it first and the
/// wingmate complains about the stolen kill; let it be and they brag.
/// </summary>
public sealed class ChaseEvent : CrewEvent
{
    /// <summary>When the wingmate's shots start landing.</summary>
    public const float WingmateHitsFrom = 5.5f;

    private const float ForceKillTime = 7.5f;
    private const float FirstShotTime = 1.8f;
    private const float ShotInterval = 0.45f;
    private const float GiveUpTime = 14f;

    private readonly float _side;
    private float _shotTimer;
    private int _shotCount;

    /// <summary>Starts the chase behind the player.</summary>
    public ChaseEvent(Squadron squadron, Wingmate wingmate, PlayerShip ship, CombatWorld combat, Random random)
        : base(squadron, wingmate)
    {
        _side = random.Next(2) == 0 ? -1f : 1f;
        Vector3 player = RailSpace.Of(ship);
        var fast = new Vector3(0f, 0f, ship.Speed + 30f);

        Fugitive = new Bandit(new Vector3(player.X + (_side * 4f), player.Y + 4f, player.Z - 14f), fast, health: 2);
        Steer(ship);
        combat.Add(Fugitive);

        wingmate.Appear(new Vector3(player.X + (_side * 5f), player.Y + 5.5f, player.Z - 26f), fast);
        squadron.Say(wingmate.Member, CrewCue.ChaseStart, CommsPriority.Reaction);
    }

    /// <inheritdoc />
    public override CrewEventKind Kind => CrewEventKind.Chase;

    /// <summary>The bandit being chased.</summary>
    public Bandit Fugitive { get; }

    /// <inheritdoc />
    public override void Abort()
    {
        Fugitive.Leave();
        base.Abort();
    }

    /// <inheritdoc />
    protected override void Play(float deltaSeconds, PlayerShip ship, CombatWorld combat)
    {
        if (Fugitive.IsDestroyed)
        {
            if (Fugitive.LastHitByPlayer)
            {
                Squadron.Say(Wingmate.Member, CrewCue.KillStolen, CommsPriority.Reaction);
            }
            else
            {
                Wingmate.Kills++;
                Squadron.Say(Wingmate.Member, CrewCue.ChaseGotIt, CommsPriority.Reaction);
            }

            Resolve();
            return;
        }

        if (Fugitive.HasLeft || Time > GiveUpTime)
        {
            Fugitive.Flee();
            Resolve();
            return;
        }

        Steer(ship);

        // The wingmate sits on its tail...
        Wingmate.Goal = Fugitive.Position + new Vector3(_side * 1.5f, 1f, -10f);
        Wingmate.GoalVelocity = new Vector3(0f, 0f, ship.Speed);

        // ...and keeps firing: wide at first, then for real.
        if (Time < FirstShotTime)
        {
            return;
        }

        _shotTimer -= deltaSeconds;
        if (_shotTimer <= 0f)
        {
            _shotTimer = ShotInterval;
            _shotCount++;
            bool hitting = Time >= WingmateHitsFrom;
            Vector3 miss = hitting ? Vector3.Zero : new Vector3((_shotCount & 1) == 0 ? 3.2f : -3.2f, 2.4f, 0f);
            FireAt(Wingmate, combat, Fugitive.Position, Fugitive.Velocity, miss);
        }

        if (Time >= ForceKillTime)
        {
            Fugitive.TakeDamage(99, byPlayer: false); // the shot that "connects", if the real ones keep missing
        }
    }

    /// <summary>The fugitive jinks around in front of the player: easy to see, not trivial to hit.</summary>
    private void Steer(PlayerShip ship)
    {
        float t = Time;
        Fugitive.Goal = new Vector3(
            _side * 7f * MathF.Cos(t * 1.1f),
            3f + (3f * MathF.Sin(t * 1.6f)),
            ship.RailDistance + 32f + (5f * MathF.Sin(t * 0.8f)));
        Fugitive.GoalVelocity = new Vector3(0f, 0f, ship.Speed);
    }
}

/// <summary>
/// Rescue: a wingmate crosses the screen, drifting slightly forward, with one or two bandits on its tail
/// shooting at it. For the first <see cref="GraceSeconds"/> the bandits are only lining up (no hits); after that,
/// every 3–4 seconds the player doesn't clear them, the wingmate takes a hit; at zero health they pull out for the rest of the run.
/// </summary>
public sealed class RescueEvent : CrewEvent
{
    /// <summary>Shortest gap between hits on the wingmate.</summary>
    public const float HitIntervalMin = 3f;

    /// <summary>Longest gap between hits on the wingmate.</summary>
    public const float HitIntervalMax = 4f;

    /// <summary>Seconds at the start of a chase in which the wingmate is safe while the bandits line up.</summary>
    public const float GraceSeconds = 2.5f;

    private const float Distance = 32f;
    private const float CrossWidth = 18f;
    private const float CrossRate = 0.42f;
    private const float Timeout = 13f;
    private const float RewardChance = 0.5f;

    private readonly List<Bandit> _pursuers = [];
    private readonly Random _random;
    private readonly float _side;
    private float _nextHit;

    /// <summary>Starts the rescue: the wingmate enters from one side with its pursuers.</summary>
    /// <param name="squadron">The squad (for comms).</param>
    /// <param name="wingmate">Who needs rescuing.</param>
    /// <param name="ship">The player.</param>
    /// <param name="combat">Where the pursuers are added.</param>
    /// <param name="random">Side, hit timing and reward rolls.</param>
    /// <param name="pursuerCount">1 or 2 bandits (0 picks at random).</param>
    public RescueEvent(Squadron squadron, Wingmate wingmate, PlayerShip ship, CombatWorld combat, Random random, int pursuerCount = 0)
        : base(squadron, wingmate)
    {
        _random = random;
        _side = random.Next(2) == 0 ? -1f : 1f;
        _nextHit = GraceSeconds + (NextHitInterval() * 0.5f);

        float z = ship.RailDistance + Distance;
        var start = new Vector3(-_side * (CrossWidth + 4f), 5f, z);
        var velocity = new Vector3(_side * 6f, 0f, ship.Speed);
        wingmate.Appear(start, velocity);
        SteerWingmate(ship);

        int count = pursuerCount > 0 ? pursuerCount : 1 + random.Next(2);
        for (int i = 0; i < count; i++)
        {
            var bandit = new Bandit(start + new Vector3(-_side * (6f + (6f * i)), i == 0 ? 1f : -1f, -4f - (5f * i)), velocity, health: 2)
            {
                FireInterval = 1.1f,
                VeersWhenHit = true,
            };
            bandit.HoldFire(GraceSeconds + (0.5f * i));
            _pursuers.Add(bandit);
            combat.Add(bandit);
        }

        SteerPursuers();
        squadron.Say(wingmate.Member, CrewCue.RescuePlea, CommsPriority.Urgent);
    }

    /// <inheritdoc />
    public override CrewEventKind Kind => CrewEventKind.Rescue;

    /// <summary>The bandits on the wingmate's tail.</summary>
    public IReadOnlyList<Bandit> Pursuers => _pursuers;

    /// <inheritdoc />
    public override bool WingmateInTrouble => !IsResolved;

    /// <inheritdoc />
    public override void Abort()
    {
        foreach (Bandit bandit in _pursuers)
        {
            bandit.Leave();
        }

        base.Abort();
    }

    /// <inheritdoc />
    protected override void Play(float deltaSeconds, PlayerShip ship, CombatWorld combat)
    {
        SteerWingmate(ship);

        bool anyAlive = _pursuers.Any(b => b.IsActive);
        if (!anyAlive)
        {
            // Saved, if the player did it (bandits can also leave by falling behind).
            if (_pursuers.Any(b => b.IsDestroyed && b.LastHitByPlayer))
            {
                Squadron.Say(Wingmate.Member, CrewCue.Rescued, CommsPriority.Reaction);
                if (_random.NextSingle() < RewardChance)
                {
                    combat.AddPickup(PickupKind.SmallShield, RailSpace.Of(ship) + new Vector3(0f, 0f, 40f));
                }
            }

            Resolve();
            return;
        }

        SteerPursuers();

        _nextHit -= deltaSeconds;
        if (_nextHit <= 0f)
        {
            _nextHit = NextHitInterval();
            combat.Explosions.Spark(Wingmate.Position, Wingmate.Velocity, 1.4f);
            combat.Sounds.Play(Sfx.AllyHit);

            if (Wingmate.TakeHit())
            {
                Squadron.Say(Wingmate.Member, CrewCue.PullingOut, CommsPriority.Critical);
                combat.Explosions.Explode(Wingmate.Position, Wingmate.Velocity, 1.2f);
                BreakOff();
                Resolve();
                return;
            }

            Squadron.Say(Wingmate.Member, CrewCue.RescueHit, CommsPriority.Urgent);
        }

        if (Time > Timeout)
        {
            BreakOff();
            Squadron.Say(Wingmate.Member, CrewCue.RescueEscaped, CommsPriority.Reaction);
            Resolve();
        }
    }

    private float NextHitInterval() => HitIntervalMin + (_random.NextSingle() * (HitIntervalMax - HitIntervalMin));

    /// <summary>Across the screen and back, bobbing, creeping slowly ahead of the player.</summary>
    private void SteerWingmate(PlayerShip ship)
    {
        float t = Time;
        float x = -_side * CrossWidth * MathF.Cos(t * CrossRate);
        float y = 4f + (2.5f * MathF.Sin(t * 0.9f));
        float z = ship.RailDistance + Distance + MathF.Min(1f * t, 12f);

        Wingmate.Goal = new Vector3(x, y, z);
        Wingmate.GoalVelocity = new Vector3(
            _side * CrossWidth * CrossRate * MathF.Sin(t * CrossRate),
            2.5f * 0.9f * MathF.Cos(t * 0.9f),
            ship.Speed + (t < 12f ? 1f : 0f));
    }

    /// <summary>Pursuers trail the wingmate along its path and shoot at it.</summary>
    private void SteerPursuers()
    {
        // Which way the wingmate is crossing the screen (ignoring the forward scroll).
        var heading = new Vector3(Wingmate.Velocity.X, Wingmate.Velocity.Y, 0f);
        if (heading.LengthSquared() < 1f)
        {
            heading = new Vector3(_side, 0f, 0f);
        }

        heading = Vector3.Normalize(heading);

        for (int i = 0; i < _pursuers.Count; i++)
        {
            Bandit bandit = _pursuers[i];
            if (!bandit.IsActive || bandit.IsFleeing)
            {
                continue;
            }

            float trail = 7f + (6f * i);
            bandit.Goal = Wingmate.Position - (heading * trail) + new Vector3(0f, i == 0 ? 1.2f : -1.2f, -3f - (2f * i));
            bandit.GoalVelocity = Wingmate.Velocity;
            bandit.ShootAt = Wingmate.Position;
        }
    }

    private void BreakOff()
    {
        foreach (Bandit bandit in _pursuers.Where(b => b.IsActive))
        {
            bandit.Flee();
        }
    }
}

/// <summary>
/// Assist: a wingmate swoops in from behind, shoots one of the enemies ahead of the player, and climbs away.
/// </summary>
public sealed class AssistEvent : CrewEvent
{
    private const float FirstShotTime = 0.8f;
    private const float ShotInterval = 0.3f;
    private const float FireRange = 70f;
    private const float ForceKillTime = 4.5f;
    private const float GiveUpTime = 8f;

    private readonly float _side;
    private float _shotTimer;

    /// <summary>Starts the assist on <paramref name="target"/>.</summary>
    public AssistEvent(Squadron squadron, Wingmate wingmate, PlayerShip ship, Enemy target, Random random)
        : base(squadron, wingmate)
    {
        Target = target;
        _side = random.Next(2) == 0 ? -1f : 1f;
        Vector3 player = RailSpace.Of(ship);
        wingmate.Appear(player + new Vector3(_side * 7f, 5f, -18f), new Vector3(0f, 0f, ship.Speed + 40f));
        squadron.Say(wingmate.Member, CrewCue.Assist, CommsPriority.Banter);
    }

    /// <inheritdoc />
    public override CrewEventKind Kind => CrewEventKind.Assist;

    /// <summary>The enemy the wingmate is going after.</summary>
    public Enemy Target { get; }

    /// <summary>
    /// Picks something worth helping with: an enemy in front of the player and not too far, that can be hurt right
    /// now, nearest the middle of the screen. Gunships, bandits and spinners (which burst when shot) are left alone;
    /// a boss's open weak points are fair game.
    /// </summary>
    public static Enemy? ChooseTarget(IEnumerable<Enemy> enemies, PlayerShip ship)
    {
        Vector3 player = RailSpace.Of(ship);
        return enemies
            .Where(e => e.IsHittable && !e.IsShielded && IsAssistable(e.Kind))
            .Where(e => e.Position.Z - player.Z is > 35f and < 110f)
            .OrderBy(e => MathF.Abs(e.Position.X - player.X) + MathF.Abs(e.Position.Y - player.Y))
            .FirstOrDefault();
    }

    /// <summary>Kinds a wingmate will swoop in on.</summary>
    public static bool IsAssistable(EnemyKind kind) => kind is
        EnemyKind.Dart or EnemyKind.Weaver or EnemyKind.Turret or EnemyKind.Dummy or
        EnemyKind.PlasmaBaller or EnemyKind.MissileLauncher or EnemyKind.Splitter or EnemyKind.Kamikaze or
        EnemyKind.Phoenix or EnemyKind.Missile or EnemyKind.MountedTurret or EnemyKind.MountedLauncher or
        EnemyKind.Window or EnemyKind.BossGenerator or EnemyKind.BossHangar or EnemyKind.BossCore;

    /// <inheritdoc />
    protected override void Play(float deltaSeconds, PlayerShip ship, CombatWorld combat)
    {
        if (!Target.IsActive)
        {
            if (Target.IsDestroyed && !Target.LastHitByPlayer)
            {
                Wingmate.Kills++;
            }

            Resolve();
            return;
        }

        if (Time > GiveUpTime)
        {
            Resolve();
            return;
        }

        Wingmate.Goal = Target.Position + new Vector3(_side * 2f, 2.5f, -14f);
        Wingmate.GoalVelocity = Target.Velocity;

        float distance = Vector3.Distance(Wingmate.Position, Target.Position);
        if (Time >= FirstShotTime && distance < FireRange)
        {
            _shotTimer -= deltaSeconds;
            if (_shotTimer <= 0f)
            {
                _shotTimer = ShotInterval;
                FireAt(Wingmate, combat, Target.Position, Target.Velocity);
            }
        }

        // The shot that "connects" if the real ones keep missing - but a boss part has to be worn down properly.
        if (Time >= ForceKillTime && distance < FireRange && !Target.IsTough)
        {
            Target.TakeDamage(99, byPlayer: false);
        }
    }
}
