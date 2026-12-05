using System.Numerics;
using PolyGunner.Engine.Physics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;

namespace PolyGunner.Game.Enemies;

/// <summary>
/// The Ultra Tank: a very wide, low armoured tank on conveyor-belt tracks that drives along the ground ahead of the
/// player, keeping pace and drifting from side to side. Three plasma launchers sit across its deck, each with a
/// cone-shaped ship resting on it. Every few seconds one cone (later sometimes two) lifts off, tips its point toward
/// the player, glows to give warning and fires streams of laser bolts. While a cone is up its glowing mid-band is a
/// weak point, and the launcher it uncovered launches missiles and can be hurt too. Then the cone drops back onto its
/// launcher and both are armoured again. Destroy a cone and its launcher stays exposed for good, launching missiles
/// and plasma. Destroy all six parts and the hull collapses. The hull itself is always armoured.
/// </summary>
public sealed class UltraTank : BossEnemy
{
    /// <summary>The id levels use to ask for this boss.</summary>
    public const string Id = "ultra-tank";

    /// <summary>How far ahead of the player it drives.</summary>
    public const float StationDistance = 70f;

    /// <summary>How far ahead it appears before closing in.</summary>
    public const float ArrivalDistance = 200f;

    /// <summary>Half the hull's width across the tracks.</summary>
    public const float HalfWidth = 16.4f;

    /// <summary>Half the hull's length (along the rail).</summary>
    public const float HalfLength = 8.4f;

    /// <summary>Height of the deck above the ground.</summary>
    public const float DeckHeight = 3.3f;

    /// <summary>Sideways spacing of the three launchers.</summary>
    public const float LauncherSpacing = 9f;

    /// <summary>Height of a launcher's centre above the ground (it sits on the deck).</summary>
    public const float LauncherMountHeight = DeckHeight + TankLauncher.HalfHeight;

    /// <summary>Height of a resting cone's centre above the ground when its launcher is there to sit on.</summary>
    public const float ConeSeatOnLauncher = LauncherMountHeight + TankLauncher.HalfHeight + TankCone.BaseBelowCentre;

    /// <summary>Height of a resting cone's centre once its launcher is gone (it sits on the deck).</summary>
    public const float ConeSeatOnDeck = DeckHeight + TankCone.BaseBelowCentre;

    /// <summary>Parts to destroy: three cones and three launchers.</summary>
    public const int PartCount = 6;

    private const float FirstVolleyDelay = 1.5f;
    private const float VolleyGap = 2.4f;
    private const float MinVolleyGap = 1.6f;
    private const float SecondConeDelay = 0.45f;

    /// <summary>Which cone goes next: left, right, middle.</summary>
    private static readonly int[] LaunchOrder = [0, 2, 1];

    private readonly List<TankCone> _cones = [];
    private readonly List<TankLauncher> _launchers = [];
    private readonly Box3[] _solids = new Box3[1];
    private readonly bool[] _coneAlive = new bool[3];
    private readonly bool[] _launcherAlive = new bool[3];
    private bool _built;
    private bool _arrived;
    private float _volleyTimer = FirstVolleyDelay;
    private int _volleys;
    private int _nextPick;

    /// <summary>Creates the tank <see cref="ArrivalDistance"/> ahead of <paramref name="playerPosition"/> (it settles onto the ground).</summary>
    public UltraTank(Vector3 playerPosition)
        : base(EnemyKind.UltraTank, playerPosition + new Vector3(0f, -14f, ArrivalDistance), health: 1, radius: 0f)
    {
    }

    /// <summary>The three cones, left to right (destroyed ones included).</summary>
    public IReadOnlyList<TankCone> Cones => _cones;

    /// <summary>The three launchers, left to right (destroyed ones included).</summary>
    public IReadOnlyList<TankLauncher> Launchers => _launchers;

    /// <summary>Cones and launchers still standing.</summary>
    public int PartsLeft => _built ? _cones.Count(c => c.IsActive) + _launchers.Count(l => l.IsActive) : PartCount;

    /// <summary>True once it has closed in and started fighting.</summary>
    public bool HasArrived => _arrived;

    /// <summary>Cone volleys launched so far.</summary>
    public int Volleys => _volleys;

    /// <inheritdoc />
    public override string DisplayName => "ULTRA TANK";

    /// <inheritdoc />
    public override float HealthFraction
    {
        get
        {
            if (!_built)
            {
                return 1f;
            }

            int max = _cones.Sum(c => c.MaxHealth) + _launchers.Sum(l => l.MaxHealth);
            int now = _cones.Where(c => c.IsActive).Sum(c => c.Health) + _launchers.Where(l => l.IsActive).Sum(l => l.Health);
            return max > 0 ? Math.Clamp(now / (float)max, 0f, 1f) : 0f;
        }
    }

    /// <inheritdoc />
    public override bool IsVulnerableNow =>
        _cones.Any(c => c.IsHittable && !c.IsShielded) || _launchers.Any(l => l.IsHittable && !l.IsShielded);

    /// <inheritdoc />
    public override string? Objective => $"PARTS LEFT {PartsLeft}";

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override bool AlignsWithRail => true;

    /// <inheritdoc />
    public override float ExplosionSize => 9f;

    /// <inheritdoc />
    public override Vector3 WreckPosition => Position + new Vector3(0f, 2f, 0f);

    /// <inheritdoc />
    public override Vector4? Light => new Vector4(1f, 0.92f, 0.7f, 18f);

    /// <inheritdoc />
    public override Vector3 LightOffset => new(0f, 2.8f, -7f);

    /// <summary>The hull: one armoured box across the tracks (the player bumps off it; shots glance off it).</summary>
    public override IReadOnlyList<Box3> Solids
    {
        get
        {
            _solids[0] = new Box3(
                Position + new Vector3(-HalfWidth, 0f, -HalfLength),
                Position + new Vector3(HalfWidth, DeckHeight, HalfLength));
            return _solids;
        }
    }

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        float ground = context.GroundY(Position.Z, spaceFloor: -9f);
        if (!_built)
        {
            Build(context, ground);
        }

        // Drive along ahead, matching the player's speed and drifting lazily across to follow them.
        float ahead = context.AheadOfPlayer(Position);
        float targetX = (context.PlayerPosition.X * 0.25f) + (5f * MathF.Sin(Age * 0.3f));
        float closing = Math.Clamp((ahead - StationDistance) * 0.9f, -20f, 70f);
        Velocity = new Vector3(
            Math.Clamp((targetX - Position.X) * 0.6f, -4f, 4f),
            Math.Clamp((ground - Position.Y) * 4f, -12f, 12f),
            context.PlayerSpeed - closing);
        Roll = -Velocity.X * 0.004f;

        // The treads roll: three frames, each shifting the belt pattern a third of a link on.
        Frame = (int)(Age * 10f) % 3;

        TrackLosses(context);
        if (PartsLeft == 0)
        {
            Destroy(_cones.Concat<Enemy>(_launchers).Any(p => p.LastHitByPlayer));
            return;
        }

        if (!_arrived)
        {
            if (ahead > StationDistance + 25f)
            {
                return;
            }

            _arrived = true;
            foreach (TankLauncher launcher in _launchers)
            {
                launcher.Armed = true;
            }
        }

        UpdateVolleys(deltaSeconds, context);
    }

    /// <inheritdoc />
    public override void OnDestroyed(EnemyContext context)
    {
        // The hull collapses onto its tracks and sinks while armour plates and track sections fly off.
        context.Play(Sfx.BossExplosion);
        context.Spawn(new Wreckage(EnemyKind.TankPart, Position, new Vector3(0f, 0f, Velocity.Z), 2, Vector3.One,
            sinkRate: 1.2f, lifetime: 3.1f, spin: new Vector3(0f, 0f, 0.06f)));
        for (int i = 0; i < 6; i++)
        {
            float side = (i & 1) == 0 ? -1f : 1f;
            var drift = new Vector3(side * (4f + (i * 1.5f)), 9f + (i % 3 * 2f), Velocity.Z * 0.85f);
            Vector3 from = Position + new Vector3(side * (4f + (i * 2f)), DeckHeight, (i % 3 - 1) * 4f);
            context.Spawn(new Wreckage(EnemyKind.TankPart, from, drift, i % 2, Vector3.One,
                sinkRate: 14f, lifetime: 1.8f + (i * 0.2f), spin: new Vector3(1.3f, 2f, 1.7f) * side));
        }
    }

    private void Build(EnemyContext context, float ground)
    {
        _built = true;
        Position = Position with { Y = ground };
        for (int i = 0; i < 3; i++)
        {
            var launcher = new TankLauncher(i);
            launcher.AttachTo(this, new Vector3((i - 1) * LauncherSpacing, LauncherMountHeight, 0f));
            _launchers.Add(launcher);
            context.Spawn(launcher);
        }

        for (int i = 0; i < 3; i++)
        {
            var cone = new TankCone(i) { SeatHeight = ConeSeatOnLauncher };
            cone.AttachTo(this, new Vector3((i - 1) * LauncherSpacing, ConeSeatOnLauncher, 0f));
            _cones.Add(cone);
            _launchers[i].Cone = cone;
            _coneAlive[i] = true;
            _launcherAlive[i] = true;
            context.Spawn(cone);
        }
    }

    /// <summary>Notices parts destroyed since the last step: banners, and a cone with no launcher settles onto the deck.</summary>
    private void TrackLosses(EnemyContext context)
    {
        for (int i = 0; i < 3; i++)
        {
            bool coneLost = _coneAlive[i] && !_cones[i].IsActive;
            bool launcherLost = _launcherAlive[i] && !_launchers[i].IsActive;
            _coneAlive[i] = _cones[i].IsActive;
            _launcherAlive[i] = _launchers[i].IsActive;

            if (launcherLost)
            {
                _cones[i].SeatHeight = ConeSeatOnDeck;
            }

            if (!coneLost && !launcherLost)
            {
                continue;
            }

            int left = PartsLeft;
            if (left == 0)
            {
                continue;
            }

            if (left == 1)
            {
                Callout("LAST PART - FINISH IT!");
            }
            else if (coneLost && _launchers[i].IsActive)
            {
                context.Play(Sfx.HatchOpen, 1f, 0.8f);
                Callout("LAUNCHER EXPOSED");
            }
            else
            {
                Callout($"{(coneLost ? "CONE" : "LAUNCHER")} DOWN - {left} LEFT");
            }
        }
    }

    /// <summary>Once every cone is back down, waits a moment, then sends up the next one or two.</summary>
    private void UpdateVolleys(float deltaSeconds, EnemyContext context)
    {
        if (_cones.Any(c => c.IsActive && c.State != TankConeState.Resting))
        {
            return;
        }

        _volleyTimer -= deltaSeconds;
        if (_volleyTimer > 0f)
        {
            return;
        }

        int ready = _cones.Count(c => c.IsActive);
        if (ready == 0)
        {
            return;
        }

        // Singles to begin with; after that every other volley sends two up.
        int count = _volleys >= 2 && _volleys % 2 == 0 && ready >= 2 ? 2 : 1;
        int bursts = PartsLeft <= 3 ? 4 : 3;
        int launched = 0;
        for (int tries = 0; tries < LaunchOrder.Length * 2 && launched < count; tries++)
        {
            TankCone cone = _cones[LaunchOrder[_nextPick++ % LaunchOrder.Length]];
            if (cone.IsActive && cone.State == TankConeState.Resting && cone.Launch(context, bursts, launched * SecondConeDelay))
            {
                launched++;
            }
        }

        if (launched == 0)
        {
            return;
        }

        if (launched >= 2)
        {
            Callout("WARNING  CONES RISING", 1);
        }
        else if (_volleys == 0)
        {
            Callout("CONE RISING - HIT ITS CORE!");
        }

        _volleys++;
        _volleyTimer = MathF.Max(MinVolleyGap, VolleyGap - ((PartCount - PartsLeft) * 0.15f));
    }
}

/// <summary>What one of the Ultra Tank's cones is doing.</summary>
public enum TankConeState
{
    /// <summary>Sitting on its launcher (or the deck), armoured.</summary>
    Resting,

    /// <summary>Lifting off and starting to tip toward the player.</summary>
    Rising,

    /// <summary>Pointing at the player and glowing: the warning before it fires. Its mid-band is exposed.</summary>
    Aiming,

    /// <summary>Firing streams of laser bolts at the player. Its mid-band is exposed.</summary>
    Firing,

    /// <summary>Done firing, still up and exposed for a moment.</summary>
    Cooling,

    /// <summary>Dropping back onto its launcher, armoured again.</summary>
    Falling,
}

/// <summary>
/// One of the Ultra Tank's three cone-shaped ships. It rests point-up on its launcher until the tank sends it up:
/// then it rises, tips its point at the player, glows in warning and fires bursts of fast laser bolts, each burst a
/// short stream aimed at where the player was when it began. From the warning until it starts to drop, its glowing
/// mid-band is a weak point. Armoured the rest of the time.
/// </summary>
public sealed class TankCone : VulnerablePart
{
    /// <summary>Hits to destroy a cone.</summary>
    public const int ConeHealth = 16;

    /// <summary>How far above its seat it rises to fire.</summary>
    public const float RiseHeight = 6.5f;

    /// <summary>How far the cone's base sits below its centre (the mid-band weak point).</summary>
    public const float BaseBelowCentre = 2.4f;

    /// <summary>How far the tip sits from its centre.</summary>
    public const float TipReach = 3f;

    /// <summary>Seconds to lift off.</summary>
    public const float RiseSeconds = 1.1f;

    /// <summary>Seconds of warning glow before the first burst.</summary>
    public const float AimSeconds = 0.9f;

    /// <summary>Seconds from one burst to the next.</summary>
    public const float BurstInterval = 0.8f;

    /// <summary>Seconds it stays up (and exposed) after its last burst.</summary>
    public const float CoolSeconds = 0.7f;

    /// <summary>Seconds to drop back down.</summary>
    public const float FallSeconds = 0.9f;

    /// <summary>Bolts in one burst's stream.</summary>
    public const int BoltsPerBurst = 5;

    private const float BoltSpacing = 0.06f;
    private const float BoltSpeedScale = 1.5f;

    private float _stateTime;
    private float _delay;
    private float _seat = float.NaN;
    private int _bursts;
    private int _burstsLeft;
    private int _boltsLeft;
    private float _boltTimer;
    private float _burstTimer;
    private Vector2 _aimPoint;
    private float _muzzleFlash;

    /// <summary>Creates cone <paramref name="index"/> (0 left, 1 middle, 2 right); attach it to the tank.</summary>
    public TankCone(int index)
        : base(EnemyKind.TankCone, ConeHealth, radius: 2.3f)
    {
        Index = index;
    }

    /// <summary>Which cone it is, left to right.</summary>
    public int Index { get; }

    /// <summary>What it's doing now.</summary>
    public TankConeState State { get; private set; } = TankConeState.Resting;

    /// <summary>How far above its seat it is now.</summary>
    public float Lift { get; private set; }

    /// <summary>Height of its centre above the tank's when resting (lower once its launcher is gone). Set by the tank.</summary>
    public float SeatHeight { get; set; }

    /// <summary>Bursts fired so far, over the whole fight.</summary>
    public int BurstsFired { get; private set; }

    /// <summary>Unit rail-space direction its point faces.</summary>
    public Vector3 PointDirection
    {
        get
        {
            // The mesh points up (+Y); drawn lined up with the rail, local +Z faces back toward the player (rail -Z).
            // Pitch tips +Y toward local +Z, then yaw swings it about Y.
            float sinPitch = MathF.Sin(Pitch);
            return new Vector3(sinPitch * MathF.Sin(Yaw), MathF.Cos(Pitch), -sinPitch * MathF.Cos(Yaw));
        }
    }

    /// <inheritdoc />
    public override bool AlignsWithRail => true;

    /// <inheritdoc />
    public override float ExplosionSize => 3.5f;

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => (PickupKind.LargeShield, 1f);

    /// <inheritdoc />
    public override Vector4? Light => State switch
    {
        TankConeState.Aiming or TankConeState.Firing or TankConeState.Cooling =>
            new Vector4(1f, 0.3f, 0.85f, _muzzleFlash > 0f ? 14f : 10f),
        TankConeState.Rising or TankConeState.Falling when Lift > 0.2f => new Vector4(1f, 0.6f, 0.2f, 7f),
        _ => null,
    };

    /// <inheritdoc />
    public override Vector3 LightOffset => IsOpen ? Vector3.Zero : new Vector3(0f, -BaseBelowCentre, 0f);

    /// <summary>
    /// Sends it up to fire <paramref name="bursts"/> bursts, lifting off after <paramref name="delay"/> seconds.
    /// False if it's already up.
    /// </summary>
    public bool Launch(EnemyContext context, int bursts, float delay = 0f)
    {
        if (State != TankConeState.Resting || !IsHittable)
        {
            return false;
        }

        _bursts = Math.Max(1, bursts);
        _delay = MathF.Max(0f, delay);
        Enter(TankConeState.Rising);
        context.Play(Sfx.HatchOpen, 0.8f, 1.3f);
        return true;
    }

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        if (float.IsNaN(_seat))
        {
            _seat = SeatHeight;
        }

        _seat = Approach(_seat, SeatHeight, 5f, deltaSeconds);
        _stateTime += deltaSeconds;
        _muzzleFlash = MathF.Max(0f, _muzzleFlash - deltaSeconds);

        switch (State)
        {
            case TankConeState.Resting:
                Lift = 0f;
                Settle(deltaSeconds);
                break;

            case TankConeState.Rising:
                UpdateRising(deltaSeconds, context);
                break;

            case TankConeState.Aiming:
                TrackPlayer(deltaSeconds, context, rate: 8f);
                if (_stateTime >= AimSeconds)
                {
                    Enter(TankConeState.Firing);
                    _burstsLeft = _bursts;
                    StartBurst(context);
                }

                break;

            case TankConeState.Firing:
                UpdateFiring(deltaSeconds, context);
                break;

            case TankConeState.Cooling:
                TrackPlayer(deltaSeconds, context, rate: 2f);
                if (_stateTime >= CoolSeconds)
                {
                    Close();
                    Enter(TankConeState.Falling);
                }

                break;

            case TankConeState.Falling:
                UpdateFalling(deltaSeconds, context);
                break;
        }

        Mount = new Vector3(Mount.X, _seat + Lift, Mount.Z);

        // Frame 0 dark, 1 thrusters lit, 2/3 mid-band glowing (pulsing; 3 also while a burst fires).
        bool flare = _muzzleFlash > 0f || (State == TankConeState.Aiming && ((int)(Age * 14f) & 1) == 0);
        bool thrusting = State is TankConeState.Rising or TankConeState.Falling && Lift > 0.05f;
        Frame = IsOpen ? (flare ? 3 : 2 + ((int)(Age * 8f) & 1)) : thrusting ? 1 : 0;
    }

    /// <inheritdoc />
    public override void OnDestroyed(EnemyContext context)
    {
        // Blown off the tank, tumbling and smoking.
        float side = Index - 1;
        var drift = new Vector3(side * 5f, 6f, (Parent?.Velocity.Z ?? context.PlayerSpeed) * 0.85f);
        context.Spawn(new Wreckage(EnemyKind.TankCone, Position, drift, 0, Vector3.One, sinkRate: 12f, lifetime: 2.6f,
            spin: new Vector3(0.8f, 2.2f, 1.4f)));
        context.Play(Sfx.BossExplosion, 0.8f, 1.3f);
    }

    private void Enter(TankConeState state)
    {
        State = state;
        _stateTime = 0f;
    }

    private void UpdateRising(float deltaSeconds, EnemyContext context)
    {
        if (_delay > 0f)
        {
            _delay -= deltaSeconds;
            _stateTime = 0f;
            return;
        }

        float t = Math.Clamp(_stateTime / RiseSeconds, 0f, 1f);
        Lift = RiseHeight * Smooth(t);
        if (t > 0.35f)
        {
            TrackPlayer(deltaSeconds, context, rate: 3f);
        }

        Exhaust(context);
        if (t >= 1f)
        {
            Enter(TankConeState.Aiming);
            Open(float.MaxValue);
            context.Play(Sfx.ChargeUp, 1f, 0.7f);
        }
    }

    private void UpdateFiring(float deltaSeconds, EnemyContext context)
    {
        if (_boltsLeft > 0)
        {
            _boltTimer -= deltaSeconds;
            while (_boltsLeft > 0 && _boltTimer <= 0f)
            {
                _boltTimer += BoltSpacing;
                _boltsLeft--;
                FireBolt(context);
            }

            return;
        }

        TrackPlayer(deltaSeconds, context, rate: 5f);
        _burstTimer -= deltaSeconds;
        if (_burstTimer > 0f)
        {
            return;
        }

        if (_burstsLeft > 0)
        {
            StartBurst(context);
        }
        else
        {
            Enter(TankConeState.Cooling);
        }
    }

    private void UpdateFalling(float deltaSeconds, EnemyContext context)
    {
        float t = Math.Clamp(_stateTime / FallSeconds, 0f, 1f);
        Lift = RiseHeight * (1f - Smooth(t));
        Settle(deltaSeconds * 2f);
        Exhaust(context);
        if (t < 1f)
        {
            return;
        }

        Lift = 0f;
        Enter(TankConeState.Resting);
        context.Play(Sfx.Stomp, 0.9f, 0.8f);
        context.Effects.Spark(Position - new Vector3(0f, BaseBelowCentre, 0f), Velocity, 2f);
    }

    /// <summary>Locks the aim on where the player is now, and starts a stream of bolts at it.</summary>
    private void StartBurst(EnemyContext context)
    {
        _burstsLeft--;
        _boltsLeft = BoltsPerBurst;
        _boltTimer = 0f;
        _burstTimer = BurstInterval;
        _aimPoint = new Vector2(context.PlayerPosition.X, context.PlayerPosition.Y);
        BurstsFired++;
        context.Play(Sfx.BeamFire);
    }

    /// <summary>One bolt from the tip toward the locked aim point (kept level with the player as they fly on).</summary>
    private void FireBolt(EnemyContext context)
    {
        Vector3 muzzle = Position + (PointDirection * TipReach);
        Vector3 toTarget = new Vector3(_aimPoint.X, _aimPoint.Y, context.PlayerPosition.Z) - muzzle;
        if (toTarget.LengthSquared() < 1e-4f)
        {
            return;
        }

        float speed = context.Tuning.EnemyShotSpeed * BoltSpeedScale;
        context.FireRelative(muzzle, Vector3.Normalize(toTarget) * speed, playSound: false);
        _muzzleFlash = 0.12f;
    }

    /// <summary>Turns the point toward the player at <paramref name="rate"/>.</summary>
    private void TrackPlayer(float deltaSeconds, EnemyContext context, float rate)
    {
        Vector3 toPlayer = context.PlayerPosition - Position;
        if (toPlayer.LengthSquared() < 1e-4f)
        {
            return;
        }

        // Into the mesh's frame (lined up with the rail, so local Z runs the other way).
        Vector3 local = Vector3.Normalize(new Vector3(toPlayer.X, toPlayer.Y, -toPlayer.Z));
        float pitch = MathF.Acos(Math.Clamp(local.Y, -1f, 1f));
        float yaw = MathF.Atan2(local.X, local.Z);
        Pitch = Approach(Pitch, pitch, rate, deltaSeconds);
        Yaw = Approach(Yaw, yaw, rate, deltaSeconds);
    }

    /// <summary>Back to point-up.</summary>
    private void Settle(float deltaSeconds)
    {
        Pitch = Approach(Pitch, 0f, 4f, deltaSeconds);
        Yaw = Approach(Yaw, 0f, 4f, deltaSeconds);
    }

    private void Exhaust(EnemyContext context)
    {
        if (Lift > 0.3f && ((int)(Age * 60f) % 4) == 0)
        {
            context.Effects.Smoke(Position - new Vector3(0f, BaseBelowCentre + 0.4f, 0f), Velocity * 0.9f, 0.9f);
        }
    }

    private static float Smooth(float t) => t * t * (3f - (2f * t));
}

/// <summary>
/// One of the Ultra Tank's three plasma launchers, under a cone. Armoured while its cone sits on it; uncovered while
/// the cone is up, it launches missiles and can be hurt. Once its cone is destroyed it stays uncovered for good,
/// launching missiles and lobbing plasma.
/// </summary>
public sealed class TankLauncher : VulnerablePart
{
    /// <summary>Hits to destroy a launcher.</summary>
    public const int LauncherHealth = 12;

    /// <summary>Half the launcher's height.</summary>
    public const float HalfHeight = 0.9f;

    /// <summary>How high its cone must lift before the launcher counts as uncovered.</summary>
    public const float RevealLift = 1.2f;

    private const float FirstSalvoDelay = 0.9f;
    private const float SalvoInterval = 3f;
    private const float ExposedMissileInterval = 4.8f;
    private const float ExposedPlasmaInterval = 3.2f;

    private float _missileTimer;
    private float _plasmaTimer;
    private float _flash;
    private bool _wasExposed;
    private int _tube;

    /// <summary>Creates launcher <paramref name="index"/> (0 left, 1 middle, 2 right); attach it to the tank.</summary>
    public TankLauncher(int index)
        : base(EnemyKind.TankLauncher, LauncherHealth, radius: 2.2f)
    {
        Index = index;
    }

    /// <summary>Which launcher it is, left to right.</summary>
    public int Index { get; }

    /// <summary>The cone that rests on it. Set by the tank.</summary>
    public TankCone? Cone { get; set; }

    /// <summary>True once the tank has arrived and the launcher may fire. Set by the tank.</summary>
    public bool Armed { get; set; }

    /// <summary>True while uncovered: its cone is up, or gone.</summary>
    public bool IsRevealed => IsExposedForGood || Cone is { Lift: > RevealLift };

    /// <summary>True once its cone has been destroyed: uncovered (and firing) for the rest of the fight.</summary>
    public bool IsExposedForGood => Cone is null || !Cone.IsActive;

    /// <summary>Missile salvos and plasma volleys launched so far.</summary>
    public int Launches { get; private set; }

    /// <inheritdoc />
    public override bool AlignsWithRail => true;

    /// <inheritdoc />
    public override float ExplosionSize => 3.2f;

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => (PickupKind.SmallShield, 1f);

    /// <inheritdoc />
    public override Vector4? Light => IsOpen ? new Vector4(0.4f, 1f, 0.55f, _flash > 0f ? 12f : 8f) : null;

    /// <inheritdoc />
    public override Vector3 LightOffset => new(0f, HalfHeight + 0.4f, 0f);

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        _flash = MathF.Max(0f, _flash - deltaSeconds);
        bool revealed = IsRevealed;
        if (revealed && !IsOpen)
        {
            Open(float.MaxValue);
            _missileTimer = FirstSalvoDelay;
        }
        else if (!revealed && IsOpen)
        {
            Close();
        }

        bool exposed = IsExposedForGood;
        if (exposed && !_wasExposed)
        {
            // Staggered so the launchers don't all fire at once.
            _missileTimer = 1.2f + (Index * 1.1f);
            _plasmaTimer = 2f + (Index * 0.9f);
        }

        _wasExposed = exposed;

        // Frame 0 covered, 1/2 uncovered (pulsing), 3 launching.
        Frame = !IsOpen ? 0 : _flash > 0f ? 3 : 1 + ((int)(Age * 6f) & 1);
        if (!IsOpen || !Armed)
        {
            return;
        }

        _missileTimer -= deltaSeconds;
        if (_missileTimer <= 0f)
        {
            _missileTimer = exposed ? ExposedMissileInterval : SalvoInterval;
            LaunchMissiles(context, exposed ? 1 : 2);
        }

        if (!exposed)
        {
            return;
        }

        _plasmaTimer -= deltaSeconds;
        if (_plasmaTimer <= 0f)
        {
            _plasmaTimer = ExposedPlasmaInterval;
            Vector3 muzzle = Position + new Vector3(0f, 0f, -3.2f);
            for (int i = -1; i <= 1; i++)
            {
                context.FirePlasmaAtPlayer(muzzle, speedScale: 0.7f, spreadX: i * 4.5f, playSound: i == 0);
            }

            _flash = 0.2f;
            Launches++;
        }
    }

    /// <inheritdoc />
    public override void OnDestroyed(EnemyContext context)
    {
        float side = Index - 1;
        var drift = new Vector3(side * 4f, 5f, (Parent?.Velocity.Z ?? context.PlayerSpeed) * 0.85f);
        context.Spawn(new Wreckage(EnemyKind.TankLauncher, Position, drift, 0, Vector3.One, sinkRate: 14f, lifetime: 2.2f,
            spin: new Vector3(1.1f, 0.7f, 1.6f)));
        context.Play(Sfx.BossExplosion, 0.8f, 1.4f);
    }

    /// <summary>Missiles up out of the pods, curving round toward the player.</summary>
    private void LaunchMissiles(EnemyContext context, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float side = (_tube++ & 1) == 0 ? -1f : 1f;
            Vector3 pod = Position + new Vector3(side * 1.45f, HalfHeight + 0.9f, -1f);
            Vector3 relative = Vector3.Normalize(new Vector3(side * 0.4f, 0.9f, -1f)) * context.Tuning.MissileSpeed;
            context.Spawn(new Missile(pod, relative, context.Tuning));
        }

        context.Play(Sfx.MissileLaunch);
        _flash = 0.25f;
        Launches++;
    }
}
