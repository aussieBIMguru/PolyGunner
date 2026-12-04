using System.Numerics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;

namespace PolyGunner.Game.Enemies;

/// <summary>What the Asteroid Harvester is doing.</summary>
public enum HarvesterState
{
    /// <summary>Moving in from ahead.</summary>
    Arriving,

    /// <summary>Holding station, the arms firing laser bursts.</summary>
    Attacking,

    /// <summary>Hauling in big asteroids from either side with its tractor field.</summary>
    Harvesting,

    /// <summary>Spitting a cluster of rocks back at the player.</summary>
    Spitting,

    /// <summary>The arms flash and can be hurt, and the whole thing turns slowly.</summary>
    Vulnerable,
}

/// <summary>
/// The Asteroid Harvester, Ironhold Belt's boss: a big diamond-shaped ship with a processing core in the middle and
/// four laser arms. It fires from its arms, then hauls in big asteroids from the belt and spits them back as a cluster
/// of rocks the player has to weave through. After that its arms flash and it turns slowly: that's when the arms can
/// be shot. Taking one arm off ends the window (it seals up and starts again); destroy all four and it's finished.
/// </summary>
public sealed class AsteroidHarvester : BossEnemy
{
    /// <summary>The id levels use to ask for this boss.</summary>
    public const string Id = "asteroid-harvester";

    /// <summary>How far ahead it keeps station.</summary>
    public const float StationDistance = 95f;

    /// <summary>Hits to blow an arm off.</summary>
    public const int ArmHealth = 14;

    /// <summary>Distance from the core to each arm's mount.</summary>
    public const float ArmReach = 11f;

    private const float ArrivalDistance = 260f;
    private const float AttackSeconds = 7f;
    private const float HarvestSeconds = 4.5f;
    private const float VulnerableSeconds = 9f;
    private const float SpinRate = 0.45f;
    private const float BurstInterval = 0.85f;
    private const int RocksToHaul = 3;

    private readonly List<HarvesterArm> _arms = [];
    private readonly List<HarvesterRock> _hauled = [];
    private readonly Random _random = new(23);
    private bool _built;
    private float _stateTime;
    private float _spin;
    private float _burstTimer = 1f;
    private int _nextArm;
    private int _armsAtWindowStart;
    private int _cycle;

    /// <summary>Creates the harvester well ahead of <paramref name="playerPosition"/>.</summary>
    public AsteroidHarvester(Vector3 playerPosition)
        : base(EnemyKind.Harvester, playerPosition + new Vector3(0f, 3f, ArrivalDistance), health: 1, radius: 4.5f)
    {
    }

    /// <summary>What it's doing now.</summary>
    public HarvesterState State { get; private set; } = HarvesterState.Arriving;

    /// <summary>Its four arms (destroyed ones included).</summary>
    public IReadOnlyList<HarvesterArm> Arms => _arms;

    /// <summary>Arms still attached.</summary>
    public int ArmsLeft => _arms.Count(a => a.IsActive);

    /// <summary>How far it has turned (radians); the arms sit round it at this angle.</summary>
    public float Spin => _spin;

    /// <inheritdoc />
    public override string DisplayName => "ASTEROID HARVESTER";

    /// <inheritdoc />
    public override float HealthFraction =>
        !_built ? 1f : _arms.Where(a => a.IsActive).Sum(a => a.Health) / (float)(ArmHealth * 4);

    /// <inheritdoc />
    public override bool IsVulnerableNow => State == HarvesterState.Vulnerable;

    /// <inheritdoc />
    public override string? Objective => _built ? $"ARMS LEFT {ArmsLeft}" : null;

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override float ExplosionSize => 7f;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        if (!_built)
        {
            Build(context);
        }

        _stateTime += deltaSeconds;
        float ahead = context.AheadOfPlayer(Position);

        // Keep station ahead, drifting lazily across to follow the player.
        float targetX = context.PlayerPosition.X * 0.3f + (5f * MathF.Sin(Age * 0.35f));
        float targetY = 3f + (2f * MathF.Sin(Age * 0.5f));
        float closing = Math.Clamp((ahead - StationDistance) * 0.8f, -20f, 70f);
        Velocity = new Vector3(
            Math.Clamp((targetX - Position.X) * 0.6f, -5f, 5f),
            Math.Clamp((targetY - Position.Y) * 0.6f, -4f, 4f),
            context.PlayerSpeed - closing);

        // Spin while vulnerable, otherwise settle back square.
        if (State == HarvesterState.Vulnerable)
        {
            _spin += SpinRate * deltaSeconds;
        }
        else
        {
            float square = MathF.Round(_spin / (MathF.PI / 2f)) * (MathF.PI / 2f);
            _spin = Approach(_spin, square, 2f, deltaSeconds);
        }

        PlaceArms();
        Roll = -_spin; // drawn facing the player, which mirrors X: a rail-space turn of +a is a roll of -a
        Frame = State is HarvesterState.Harvesting or HarvesterState.Spitting ? 1 + ((int)(Age * 10f) & 1) : 0;

        // Every arm gone: it's finished.
        if (_arms.All(a => !a.IsActive))
        {
            Destroy(_arms.Any(a => a.LastHitByPlayer));
            return;
        }

        switch (State)
        {
            case HarvesterState.Arriving:
                if (ahead < StationDistance + 30f)
                {
                    Enter(HarvesterState.Attacking);
                }

                break;

            case HarvesterState.Attacking:
                FireArms(deltaSeconds, context);
                if (_stateTime >= AttackSeconds)
                {
                    StartHarvest(context);
                }

                break;

            case HarvesterState.Harvesting:
                PullRocks(deltaSeconds, context);
                if (_stateTime >= HarvestSeconds || _hauled.All(r => !r.IsActive))
                {
                    foreach (HarvesterRock rock in _hauled.Where(r => r.IsActive))
                    {
                        rock.Leave();
                    }

                    _hauled.Clear();
                    Enter(HarvesterState.Spitting);
                    SpitCluster(context);
                }

                break;

            case HarvesterState.Spitting:
                if (_stateTime >= 3.2f)
                {
                    Enter(HarvesterState.Vulnerable);
                    _armsAtWindowStart = ArmsLeft;
                    foreach (HarvesterArm arm in _arms.Where(a => a.IsActive))
                    {
                        arm.Open(VulnerableSeconds);
                    }

                    context.Play(Sfx.HatchOpen, 1f, 0.8f);
                    Callout("ARMS EXPOSED - FIRE!");
                }

                break;

            case HarvesterState.Vulnerable:
                // One arm off ends the window; so does running out of time.
                if (ArmsLeft < _armsAtWindowStart || _stateTime >= VulnerableSeconds)
                {
                    foreach (HarvesterArm arm in _arms)
                    {
                        arm.Close();
                    }

                    _cycle++;
                    Enter(HarvesterState.Attacking);
                    if (ArmsLeft < _armsAtWindowStart && ArmsLeft > 0)
                    {
                        Callout($"ARM DOWN - {ArmsLeft} TO GO");
                    }
                }

                break;
        }
    }

    /// <inheritdoc />
    public override void OnDestroyed(EnemyContext context)
    {
        context.Play(Sfx.BossExplosion);
        for (int i = 0; i < 4; i++)
        {
            float angle = (i * MathF.Tau / 4f) + 0.4f;
            var drift = new Vector3(MathF.Cos(angle) * 7f, MathF.Sin(angle) * 7f, context.PlayerSpeed * 0.8f);
            context.Spawn(new Wreckage(EnemyKind.Harvester, Position + (drift * 0.3f), drift, 0, new Vector3(0.35f),
                sinkRate: 4f, lifetime: 2.5f + (i * 0.3f), spin: new Vector3(0.9f, 0.6f, 2.2f) * (i % 2 == 0 ? 1f : -1f)));
        }
    }

    private void Enter(HarvesterState state)
    {
        State = state;
        _stateTime = 0f;
    }

    private void Build(EnemyContext context)
    {
        _built = true;
        for (int i = 0; i < 4; i++)
        {
            var arm = new HarvesterArm(i);
            arm.AttachTo(this, ArmMount(i));
            _arms.Add(arm);
            context.Spawn(arm);
        }
    }

    /// <summary>Rail-space offset of arm <paramref name="index"/> at the current spin (up, right, down, left).</summary>
    private Vector3 ArmMount(int index)
    {
        float angle = (MathF.PI / 2f) - (index * MathF.PI / 2f) + _spin;
        return new Vector3(MathF.Cos(angle) * ArmReach, MathF.Sin(angle) * ArmReach, -1f);
    }

    private void PlaceArms()
    {
        for (int i = 0; i < _arms.Count; i++)
        {
            _arms[i].Mount = ArmMount(i);
            _arms[i].Angle = (MathF.PI / 2f) - (i * MathF.PI / 2f) + _spin;
        }
    }

    /// <summary>Each arm in turn fires a quick three-bolt laser burst at the player.</summary>
    private void FireArms(float deltaSeconds, EnemyContext context)
    {
        _burstTimer -= deltaSeconds;
        if (_burstTimer > 0f)
        {
            return;
        }

        _burstTimer = BurstInterval - MathF.Min(0.3f, _cycle * 0.08f);
        for (int tries = 0; tries < 4; tries++)
        {
            HarvesterArm arm = _arms[_nextArm++ % 4];
            if (!arm.IsActive)
            {
                continue;
            }

            Vector3 muzzle = arm.Position + new Vector3(0f, 0f, -2f);
            for (int s = -1; s <= 1; s++)
            {
                context.FireAtPlayer(muzzle, speedScale: 1.2f + (s * 0.12f), spreadX: s * 1.2f, lead: 0.4f);
            }

            arm.Flash();
            return;
        }
    }

    /// <summary>Big rocks drift in from the belt on both sides, ahead of the player.</summary>
    private void StartHarvest(EnemyContext context)
    {
        Enter(HarvesterState.Harvesting);
        context.Play(Sfx.HatchOpen, 1f, 0.6f);
        Callout("WARNING  HARVESTING", 1);
        for (int i = 0; i < RocksToHaul; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f;
            var start = new Vector3(side * (34f + (i * 4f)), -6f + (i * 6f), Position.Z - 30f + (i * 12f));
            var rock = new HarvesterRock(start, Vector3.Zero, size: 7f, breakable: false, lifetime: 12f);
            _hauled.Add(rock);
            context.Spawn(rock);
        }
    }

    /// <summary>The tractor field pulls the rocks into the core, where they're swallowed.</summary>
    private void PullRocks(float deltaSeconds, EnemyContext context)
    {
        foreach (HarvesterRock rock in _hauled.Where(r => r.IsActive))
        {
            Vector3 toCore = Position - rock.Position;
            float distance = toCore.Length();
            if (distance < 5f)
            {
                rock.Leave();
                context.Play(Sfx.Impact, 0.8f, 0.6f);
                context.Effects.Spark(Position + new Vector3(0f, 0f, -3f), Velocity, 3f);
                continue;
            }

            float pull = 10f + (_stateTime * 10f);
            rock.Velocity = (Vector3.Normalize(toCore) * pull) + new Vector3(0f, 0f, Velocity.Z);

            // The beam: sparks along the line from the core to the rock.
            if (((int)(Age * 30f) & 1) == 0)
            {
                float t = _random.NextSingle();
                context.Effects.Spark(Vector3.Lerp(Position, rock.Position, t), Velocity, 0.7f);
            }
        }
    }

    /// <summary>
    /// A cluster of rocks spat back at the player: a loose grid with a couple of gaps big enough to fly through. Small
    /// ones can be shot apart; the big ones have to be dodged.
    /// </summary>
    private void SpitCluster(EnemyContext context)
    {
        context.Play(Sfx.MissileLaunch, 1f, 0.6f);
        context.Play(Sfx.ExplosionLarge, 0.7f, 0.7f);
        Callout("WARNING  ROCKS INCOMING", 1);

        int gapA = _random.Next(9);
        int gapB = (gapA + 3 + _random.Next(5)) % 9;
        Vector3 mouth = Position + new Vector3(0f, 0f, -5f);
        for (int wave = 0; wave < 3; wave++)
        {
            for (int cell = 0; cell < 9; cell++)
            {
                if (cell == gapA || cell == gapB)
                {
                    continue;
                }

                // Aim each rock at a spot on a 3 x 3 grid round where the player is, arriving staggered in waves.
                float gx = ((cell % 3) - 1) * 7.5f, gy = ((cell / 3) - 1) * 5.5f;
                Vector3 target = new(context.PlayerPosition.X + gx + ((_random.NextSingle() - 0.5f) * 2f),
                    Math.Clamp(context.PlayerPosition.Y + gy, -5f, 7f), context.PlayerPosition.Z);
                float closing = 30f + (wave * 4f);
                float time = MathF.Max(0.5f, (mouth.Z - target.Z) / closing);
                Vector3 relative = new((target.X - mouth.X) / time, (target.Y - mouth.Y) / time, -closing);
                bool big = (cell + wave) % 3 == 0;
                var rock = new HarvesterRock(mouth + new Vector3(0f, 0f, wave * 14f), relative, big ? 3.6f : 2.2f, breakable: !big, lifetime: 9f)
                {
                    RelativeToPlayer = true,
                };
                context.Spawn(rock);
            }
        }
    }
}

/// <summary>
/// One of the Asteroid Harvester's laser arms. Armoured until the harvester opens them up (they flash), then it can be
/// shot off; it falls away smoking.
/// </summary>
public sealed class HarvesterArm : VulnerablePart
{
    private float _muzzleFlash;

    /// <summary>Creates arm <paramref name="index"/> (0 up, 1 right, 2 down, 3 left).</summary>
    public HarvesterArm(int index)
        : base(EnemyKind.HarvesterArm, AsteroidHarvester.ArmHealth, radius: 3.2f)
    {
        Index = index;
    }

    /// <summary>Which arm it is.</summary>
    public int Index { get; }

    /// <summary>The direction it points out from the core in rail space (radians from +X, counter-clockwise).</summary>
    public float Angle { get; set; }

    /// <inheritdoc />
    public override float ExplosionSize => 3.5f;

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => (PickupKind.LargeShield, 1f);

    /// <summary>Lights the emitter for a moment (it just fired).</summary>
    public void Flash() => _muzzleFlash = 0.25f;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        UpdateOpen(deltaSeconds);
        _muzzleFlash = MathF.Max(0f, _muzzleFlash - deltaSeconds);

        // The mesh points up (+Y); the scene draws enemies turned to face the player, which mirrors X, so a rail-space
        // angle a needs a roll of a - pi/2 mirrored: pi/2 - a.
        Roll = (MathF.PI / 2f) - Angle;

        // Frame 0 sealed, 1 firing, 2/3 open and flashing.
        Frame = IsOpen ? 2 + ((int)(Age * 8f) & 1) : _muzzleFlash > 0f ? 1 : 0;
    }

    /// <inheritdoc />
    public override void OnDestroyed(EnemyContext context)
    {
        Vector3 outward = new(MathF.Cos(Angle), MathF.Sin(Angle), 0f);
        var drift = (outward * 6f) + new Vector3(0f, 0f, (Parent?.Velocity.Z ?? context.PlayerSpeed) * 0.85f);
        context.Spawn(new Wreckage(Kind, Position, drift, 0, Vector3.One, sinkRate: 5f, lifetime: 3f,
            spin: new Vector3(0.6f, 1.1f, 1.8f)));
        context.Play(Sfx.BossExplosion, 0.8f, 1.3f);
    }
}

/// <summary>
/// A rock in the Harvester's fight: a big asteroid being hauled in, or one of the cluster it spits back. Spat rocks
/// fly at a fixed velocity relative to the player; small ones break up when shot, big ones shrug shots off. Either
/// kind breaks on the player for heavy damage.
/// </summary>
public sealed class HarvesterRock : Enemy
{
    private readonly float _lifetime;
    private readonly Vector3 _relative;
    private readonly Vector3 _spin;
    private readonly bool _breakable;

    /// <summary>Creates a rock <paramref name="size"/> across.</summary>
    public HarvesterRock(Vector3 position, Vector3 relativeVelocity, float size, bool breakable, float lifetime)
        : base(EnemyKind.HarvesterRock, position, health: breakable ? 3 : 99, radius: size * 0.45f)
    {
        _relative = relativeVelocity;
        _lifetime = lifetime;
        _breakable = breakable;
        VisualScale = new Vector3(size);
        float s = position.X * 0.37f + position.Y * 0.71f;
        _spin = new Vector3(0.6f + MathF.Abs(MathF.Sin(s)), 0.4f + MathF.Abs(MathF.Cos(s * 1.3f)), 0.3f);
        Frame = (int)MathF.Abs(s * 7f) % 3;
    }

    /// <summary>True for spat rocks: they keep a velocity relative to the player.</summary>
    public bool RelativeToPlayer { get; init; }

    /// <inheritdoc />
    public override bool IsShielded => !_breakable;

    /// <inheritdoc />
    public override bool DiesOnContact => true;

    /// <inheritdoc />
    public override float ContactDamage => _breakable ? 12f : 20f;

    /// <inheritdoc />
    public override bool CountsAsHit => _breakable;

    /// <inheritdoc />
    public override bool IsTough => !_breakable;

    /// <inheritdoc />
    public override float ExplosionSize => Radius * 1.2f;

    /// <inheritdoc />
    public override bool ExplodesWhenLeaving => Detonated;

    /// <inheritdoc />
    public override float DespawnDistance => 30f;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        if (RelativeToPlayer)
        {
            Velocity = _relative + new Vector3(0f, 0f, context.PlayerSpeed);
        }

        Yaw += _spin.X * deltaSeconds;
        Pitch += _spin.Y * deltaSeconds;
        Roll += _spin.Z * deltaSeconds;
        if (Age >= _lifetime)
        {
            Leave();
        }
    }
}
