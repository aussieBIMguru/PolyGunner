using System.Numerics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;

namespace PolyGunner.Game.Enemies;

/// <summary>
/// The Pirate Station, the first boss: a central hull with two generator boxes on its left and a hangar dock on its
/// right, keeping station ahead of the player as they fly. The generators take turns opening to show a glowing weak
/// point; hit one enough while it's open and it breaks off. The station fires homing torpedoes every so often, and the
/// hangar opens to launch fighters (it can only be hurt while open). Once all three parts are gone the core is
/// exposed and starts throwing plasma until it's destroyed.
/// </summary>
public sealed class PirateStation : BossEnemy
{
    /// <summary>The id levels use to ask for this boss.</summary>
    public const string Id = "pirate-station";

    /// <summary>Shown on the boss health bar.</summary>
    public const string BarName = "PIRATE STATION";

    /// <inheritdoc />
    public override string DisplayName => BarName;

    /// <inheritdoc />
    public override bool IsVulnerableNow => IsExposed || _parts.Any(p => p.IsActive && p.IsOpen);

    /// <summary>How far ahead of the player it keeps station.</summary>
    public const float StationDistance = 80f;

    /// <summary>How far ahead it appears before moving in.</summary>
    public const float ArrivalDistance = 230f;

    private const float GeneratorOpenSeconds = 4.5f;
    private const float GeneratorGapSeconds = 1.6f;
    private const float HangarFirstOpen = 7f;
    private const float HangarInterval = 11f;
    private const float HangarOpenSeconds = 4.5f;
    private const int FightersPerLaunch = 3;
    private const float MissileInterval = 5.5f;
    private const float ExposedMissileInterval = 7.5f;
    private const float PlasmaInterval = 2.1f;

    private readonly List<BossPart> _parts = [];
    private BossPart? _upperGenerator;
    private BossPart? _lowerGenerator;
    private BossPart? _hangar;
    private bool _built;
    private int _openGenerator;
    private float _generatorTimer = 2f;
    private float _hangarTimer = HangarFirstOpen;
    private float _launchTimer = -1f;
    private int _fightersLeft;
    private float _missileTimer = 3.5f;
    private float _plasmaTimer = 1.5f;
    private int _plasmaPattern;
    private bool _wasExposed;

    /// <summary>Creates the station <see cref="ArrivalDistance"/> ahead of <paramref name="playerPosition"/>.</summary>
    public PirateStation(Vector3 playerPosition)
        : base(EnemyKind.BossCore, playerPosition + new Vector3(0f, 4f, ArrivalDistance), health: 40, radius: 5.5f)
    {
    }

    /// <summary>The generators and hangar (destroyed ones included).</summary>
    public IReadOnlyList<BossPart> Parts => _parts;

    /// <summary>Parts still attached.</summary>
    public int PartsLeft => _parts.Count(p => p.IsActive);

    /// <summary>True once every part has broken off: the core can be hurt, and it fights back with plasma.</summary>
    public bool IsExposed => _built && PartsLeft == 0;

    /// <summary>True when the exposed core changed this step (the scene's cue for a warning).</summary>
    public bool BecameExposed { get; private set; }

    /// <summary>Health across the core and every part still attached, 0..1, for the boss bar.</summary>
    public override float HealthFraction
    {
        get
        {
            int max = MaxHealth + (_built ? _parts.Sum(p => p.MaxHealth) : BossPart.GeneratorHealth * 2 + BossPart.HangarHealth);
            int now = Health + _parts.Where(p => p.IsActive).Sum(p => p.Health);
            if (!_built)
            {
                now = max;
            }

            return max > 0 ? Math.Clamp(now / (float)max, 0f, 1f) : 0f;
        }
    }

    /// <inheritdoc />
    public override bool IsShielded => !IsExposed;

    /// <inheritdoc />
    public override float ExplosionSize => 6f;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        if (!_built)
        {
            Build(context);
        }

        BecameExposed = IsExposed && !_wasExposed;
        _wasExposed = IsExposed;
        if (BecameExposed)
        {
            context.Play(Sfx.HatchOpen, 1f, 0.7f);
            context.Play(Sfx.BossWarning);
            Callout("WARNING  CORE EXPOSED", 2);
        }

        float ahead = context.AheadOfPlayer(Position);
        bool arrived = ahead < StationDistance + 40f;

        // Keep station ahead, drifting across to follow the player and weaving more once exposed.
        float sway = IsExposed ? 7f * MathF.Sin(Age * 0.9f) : 4f * MathF.Sin(Age * 0.45f);
        float targetX = (context.PlayerPosition.X * 0.35f) + sway;
        float targetY = 4f + (MathF.Sin(Age * 0.6f) * (IsExposed ? 2.5f : 1.2f));
        float closing = Math.Clamp((ahead - StationDistance) * 0.8f, -20f, 60f);
        Velocity = new Vector3(
            Math.Clamp((targetX - Position.X) * 0.8f, -6f, 6f),
            Math.Clamp((targetY - Position.Y) * 0.8f, -4f, 4f),
            context.PlayerSpeed - closing);
        Roll = -Velocity.X * 0.015f;
        Frame = IsExposed ? 1 + ((int)(Age * 6f) & 1) : 0;

        if (!arrived)
        {
            return;
        }

        UpdateGenerators(deltaSeconds, context);
        UpdateHangar(deltaSeconds, context);
        UpdateWeapons(deltaSeconds, context);
    }

    /// <inheritdoc />
    public override void OnDestroyed(EnemyContext context)
    {
        context.Play(Sfx.BossExplosion);
        for (int i = 0; i < 4; i++)
        {
            float angle = i * MathF.Tau / 4f;
            var drift = new Vector3(MathF.Cos(angle) * 6f, (MathF.Sin(angle) * 6f) + 2f, Velocity.Z * 0.8f);
            context.Spawn(new Wreckage(EnemyKind.BossCore, Position + (drift * 0.3f), drift, 0, new Vector3(0.35f),
                sinkRate: 9f, lifetime: 2.5f + (i * 0.3f), spin: new Vector3(1.2f, 0.8f, 2f) * (i % 2 == 0 ? 1f : -1f)));
        }
    }

    private void Build(EnemyContext context)
    {
        _built = true;
        _upperGenerator = new BossPart(EnemyKind.BossGenerator, BossPart.GeneratorHealth, 2.8f);
        _lowerGenerator = new BossPart(EnemyKind.BossGenerator, BossPart.GeneratorHealth, 2.8f);
        _hangar = new BossPart(EnemyKind.BossHangar, BossPart.HangarHealth, 3.6f);
        _upperGenerator.AttachTo(this, new Vector3(-12.5f, 3.6f, 0f));
        _lowerGenerator.AttachTo(this, new Vector3(-12.5f, -3.6f, 0f));
        _hangar.AttachTo(this, new Vector3(13.5f, 0f, 0f));

        foreach (BossPart part in new[] { _upperGenerator, _lowerGenerator, _hangar })
        {
            _parts.Add(part);
            context.Spawn(part);
        }
    }

    /// <summary>The generators take turns opening up.</summary>
    private void UpdateGenerators(float deltaSeconds, EnemyContext context)
    {
        BossPart?[] generators = [_upperGenerator, _lowerGenerator];
        if (generators.All(g => g is null || !g.IsActive))
        {
            return;
        }

        _generatorTimer -= deltaSeconds;
        if (_generatorTimer > 0f || generators.Any(g => g is { IsActive: true, IsOpen: true }))
        {
            return;
        }

        // Next generator still standing, alternating.
        for (int tries = 0; tries < 2; tries++)
        {
            _openGenerator = (_openGenerator + 1) % 2;
            if (generators[_openGenerator] is { IsActive: true } generator)
            {
                generator.Open(GeneratorOpenSeconds);
                context.Play(Sfx.HatchOpen);
                _generatorTimer = GeneratorOpenSeconds + GeneratorGapSeconds;
                return;
            }
        }
    }

    /// <summary>The hangar opens now and then and launches fighters.</summary>
    private void UpdateHangar(float deltaSeconds, EnemyContext context)
    {
        if (_hangar is not { IsActive: true } hangar)
        {
            return;
        }

        _hangarTimer -= deltaSeconds;
        if (_hangarTimer <= 0f)
        {
            _hangarTimer = HangarInterval;
            hangar.Open(HangarOpenSeconds);
            context.Play(Sfx.HatchOpen, 1f, 0.85f);
            _fightersLeft = FightersPerLaunch;
            _launchTimer = 0.9f;
        }

        if (_fightersLeft > 0 && hangar.IsOpen)
        {
            _launchTimer -= deltaSeconds;
            if (_launchTimer <= 0f)
            {
                _launchTimer = 0.6f;
                _fightersLeft--;
                context.Spawn(new Weaver(hangar.Position + new Vector3(-1f, 0f, -4f), phase: _fightersLeft * 1.3f));
                context.Play(Sfx.Boost, 0.5f, 1.3f);
            }
        }
    }

    /// <summary>Torpedoes throughout; plasma once the core is exposed.</summary>
    private void UpdateWeapons(float deltaSeconds, EnemyContext context)
    {
        _missileTimer -= deltaSeconds;
        if (_missileTimer <= 0f)
        {
            _missileTimer = IsExposed ? ExposedMissileInterval : MissileInterval;
            Vector3 relative = Vector3.Normalize(new Vector3(0f, 0.6f, -1f)) * context.Tuning.MissileSpeed;
            context.Spawn(new Missile(Position + new Vector3(0f, 5.5f, -2f), relative, context.Tuning));
            context.Play(Sfx.MissileLaunch);
        }

        if (!IsExposed)
        {
            return;
        }

        _plasmaTimer -= deltaSeconds;
        if (_plasmaTimer > 0f)
        {
            return;
        }

        _plasmaTimer = PlasmaInterval;
        Vector3 muzzle = Position + new Vector3(0f, 0f, -4f);
        if ((_plasmaPattern++ & 1) == 0)
        {
            for (int i = -2; i <= 2; i++)
            {
                context.FirePlasmaAtPlayer(muzzle, speedScale: 0.7f, spreadX: i * 4.5f, playSound: i == 0);
            }
        }
        else
        {
            for (int i = -1; i <= 1; i++)
            {
                context.FirePlasmaAtPlayer(muzzle, speedScale: 0.85f, spreadY: i * 3f, playSound: i == 0);
            }
        }
    }
}

/// <summary>
/// A breakable part of the Pirate Station: a generator box or the hangar. Armoured while closed; open, it shows a
/// glowing weak point (or an open dock) and takes damage. When it's destroyed it breaks off and falls away.
/// </summary>
public sealed class BossPart : Enemy
{
    /// <summary>Hits to break a generator off.</summary>
    public const int GeneratorHealth = 12;

    /// <summary>Hits to wreck the hangar.</summary>
    public const int HangarHealth = 16;

    private float _openFor;

    /// <summary>Creates a part (attach it to the station).</summary>
    public BossPart(EnemyKind kind, int health, float radius)
        : base(kind, Vector3.Zero, health, radius)
    {
    }

    /// <summary>True while open (vulnerable).</summary>
    public bool IsOpen => _openFor > 0f;

    /// <inheritdoc />
    public override bool IsShielded => !IsOpen;

    /// <inheritdoc />
    public override bool IsTough => true;

    /// <inheritdoc />
    public override float ExplosionSize => 3.5f;

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => (PickupKind.LargeShield, 1f);

    /// <summary>Opens up for <paramref name="seconds"/>.</summary>
    public void Open(float seconds) => _openFor = seconds;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        _openFor = MathF.Max(0f, _openFor - deltaSeconds);

        // Frame 0 closed, 1 open; an open part pulses so the weak point reads at a glance.
        Frame = IsOpen ? 1 + ((int)(Age * 8f) & 1) : 0;
    }

    /// <inheritdoc />
    public override void OnDestroyed(EnemyContext context)
    {
        // Breaks off and tumbles away, smoking.
        float side = Mount.X >= 0f ? 1f : -1f;
        var drift = new Vector3(side * 5f, 3f, (Parent?.Velocity.Z ?? context.PlayerSpeed) * 0.85f);
        context.Spawn(new Wreckage(Kind, Position, drift, 0, Vector3.One, sinkRate: 10f, lifetime: 3f,
            spin: new Vector3(0.6f * side, 1.1f, 1.8f * side)));
        context.Play(Sfx.BossExplosion, 0.8f, 1.3f);
    }
}
