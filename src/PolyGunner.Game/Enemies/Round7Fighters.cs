using System.Numerics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;

namespace PolyGunner.Game.Enemies;

/// <summary>Where a stealth ship is in its cloak cycle.</summary>
public enum StealthPhase
{
    /// <summary>Invisible and phased out: shots pass straight through. It relocates while cloaked.</summary>
    Cloaked,

    /// <summary>Shimmering into sight: seen, but still phased out.</summary>
    Decloaking,

    /// <summary>Fully solid: firing, and can be shot.</summary>
    Visible,

    /// <summary>Shimmering out of sight: seen, but already phased out.</summary>
    Cloaking,
}

/// <summary>
/// Stealth ship: a sleek dark fighter that keeps pace 40–60 ahead. It darts to a new spot while cloaked (invisible, and
/// shots pass through it), shimmers into sight, then for a couple of seconds is solid, firing a few aimed shots: that's
/// the window to hit it. Then it shimmers out and relocates again. It leaves (cloaked) after about 20 seconds.
/// </summary>
public sealed class StealthShip : Enemy
{
    /// <summary>Seconds it stays solid (and hittable) each time it shows itself.</summary>
    public const float VisibleSeconds = 1.8f;

    /// <summary>Shots it fires each time it shows itself.</summary>
    public const int ShotsPerReveal = 3;

    /// <summary>Minimum seconds spent cloaked between reveals.</summary>
    public const float CloakedSeconds = 1.5f;

    /// <summary>Seconds a shimmer (in or out) lasts.</summary>
    public const float ShimmerSeconds = 0.4f;

    /// <summary>Seconds in play before it slips away.</summary>
    public const float StayTime = 20f;

    private const float StationMin = 40f;
    private const float StationMax = 60f;
    private const float MaxCloakedSeconds = 4f;

    private readonly Random _random;
    private Vector3 _slot;
    private float _phaseTime;
    private int _shotsFired;

    /// <summary>Creates a stealth ship (cloaked) at <paramref name="position"/>; <paramref name="seed"/> picks its moves.</summary>
    public StealthShip(Vector3 position, int seed = 1)
        : base(EnemyKind.StealthShip, position, health: 6, radius: 1.6f)
    {
        _random = new Random(seed);
        PickSlot();
    }

    /// <summary>Where it is in its cloak cycle.</summary>
    public StealthPhase Phase { get; private set; } = StealthPhase.Cloaked;

    /// <summary>True while it's solid and can be shot.</summary>
    public bool IsSolid => Phase == StealthPhase.Visible;

    /// <inheritdoc />
    public override bool IsVisible => Phase != StealthPhase.Cloaked;

    /// <inheritdoc />
    public override bool IsShielded => !IsSolid;

    /// <inheritdoc />
    public override bool StopsShots => IsSolid;

    /// <inheritdoc />
    public override bool TouchesPlayer(Vector3 player, float radius) => IsSolid && base.TouchesPlayer(player, radius);

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => (PickupKind.SmallShield, 0.4f);

    /// <inheritdoc />
    public override Vector4? Light => IsSolid ? new Vector4(0.45f, 0.7f, 1f, 6f) : null;

    /// <inheritdoc />
    public override Vector3 LightOffset => new(0f, 0f, 1.6f);

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        _phaseTime += deltaSeconds;
        float ahead = context.AheadOfPlayer(Position);

        switch (Phase)
        {
            case StealthPhase.Cloaked:
                if (Age > StayTime && _phaseTime > 0.5f)
                {
                    Leave(); // slips away unseen
                    return;
                }

                bool inPlace = MathF.Abs(ahead - _slot.Z) < 8f;
                if ((_phaseTime >= CloakedSeconds && inPlace) || _phaseTime >= MaxCloakedSeconds)
                {
                    Enter(StealthPhase.Decloaking);
                    context.Play(Sfx.Phase, 0.8f, 1.1f);
                }

                break;

            case StealthPhase.Decloaking:
                if (_phaseTime >= ShimmerSeconds)
                {
                    Enter(StealthPhase.Visible);
                    _shotsFired = 0;
                }

                break;

            case StealthPhase.Visible:
                // Shots spaced through the window, the first a moment after it appears.
                float nextShotAt = 0.35f + (_shotsFired * 0.5f);
                if (_shotsFired < ShotsPerReveal && _phaseTime >= nextShotAt && ahead > 15f)
                {
                    _shotsFired++;
                    context.FireAtPlayer(Position + new Vector3(0f, -0.2f, -1.6f), speedScale: 1.1f, lead: 0.5f);
                }

                if (_phaseTime >= VisibleSeconds)
                {
                    Enter(StealthPhase.Cloaking);
                    context.Play(Sfx.Phase, 0.6f, 0.9f);
                }

                break;

            case StealthPhase.Cloaking:
                if (_phaseTime >= ShimmerSeconds)
                {
                    Enter(StealthPhase.Cloaked);
                    PickSlot();
                }

                break;
        }

        // Darts quickly between spots while cloaked; drifts gently while it's on show.
        bool darting = Phase == StealthPhase.Cloaked;
        float gain = darting ? 3.5f : 1.2f;
        float maxSide = darting ? 30f : 6f;
        float targetX = (context.PlayerPosition.X * 0.3f) + _slot.X;
        float targetY = context.PlayerPosition.Y + _slot.Y;
        float closing = Math.Clamp((ahead - _slot.Z) * (darting ? 2f : 1f), -30f, darting ? 60f : 20f);
        Velocity = new Vector3(
            Math.Clamp((targetX - Position.X) * gain, -maxSide, maxSide),
            Math.Clamp((targetY - Position.Y) * gain, -maxSide * 0.7f, maxSide * 0.7f),
            context.PlayerSpeed - closing);
        Roll = -Math.Clamp(Velocity.X / maxSide, -1f, 1f) * 0.7f;

        // Solid, or one of two shimmer frames.
        Frame = Phase == StealthPhase.Visible ? 0 : 1 + ((int)(Age * 24f) & 1);
    }

    private void Enter(StealthPhase phase)
    {
        Phase = phase;
        _phaseTime = 0f;
    }

    private void PickSlot() => _slot = new Vector3(
        (_random.NextSingle() * 24f) - 12f,
        (_random.NextSingle() * 8f) - 2.5f,
        StationMin + (_random.NextSingle() * (StationMax - StationMin)));
}

/// <summary>
/// Butterfly: a fighter with big, brightly patterned flapping wings. It flutters about the screen ahead and every few
/// seconds throws a ring of plasma that spreads as it comes: thread the middle early or stay outside it.
/// </summary>
public sealed class Butterfly : Enemy
{
    /// <summary>Wing frames in the flap cycle.</summary>
    public const int FlapFrames = 4;

    /// <summary>Plasma balls in each ring.</summary>
    public const int RingCount = 8;

    /// <summary>Seconds between rings.</summary>
    public const float RingInterval = 3.2f;

    private const float StationDistance = 50f;
    private const float StayTime = 24f;
    private const float RingSpread = 5f;
    private const float RingClosing = 26f;

    private readonly float _phase;
    private float _cooldown = 2f;

    /// <summary>Creates a butterfly; <paramref name="phase"/> offsets its flutter so a group doesn't move in step.</summary>
    public Butterfly(Vector3 position, float phase = 0f)
        : base(EnemyKind.Butterfly, position, health: 5, radius: 2f)
    {
        _phase = phase;
    }

    /// <summary>Rings thrown so far.</summary>
    public int RingsFired { get; private set; }

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => (PickupKind.SmallShield, 0.4f);

    /// <inheritdoc />
    public override Vector4? Light => new Vector4(1f, 0.45f, 0.9f, 8f);

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        Frame = (int)((Age + _phase) * 6f) % FlapFrames;
        float ahead = context.AheadOfPlayer(Position);

        if (Age > StayTime)
        {
            Velocity = new Vector3(Velocity.X * 0.98f, 10f, context.PlayerSpeed + 40f);
            if (ahead > 240f)
            {
                Leave();
            }

            return;
        }

        UpdateEvasion(deltaSeconds, context, strength: 8f, cooldown: 2f, minAhead: 18f);

        // Flutter: a lazy weave with a bob on every wing beat.
        float t = Age + _phase;
        float targetX = (context.PlayerPosition.X * 0.3f) + (10f * MathF.Sin(t * 0.7f));
        float targetY = 3f + (3f * MathF.Sin(t * 1.3f)) + (0.8f * MathF.Sin(t * 6f * MathF.Tau / FlapFrames));
        float closing = Math.Clamp((ahead - StationDistance) * 1.2f, -20f, 40f);
        Velocity = new Vector3(
            Math.Clamp(((targetX - Position.X) * 1.8f) + EvadeVelocity.X, -14f, 14f),
            Math.Clamp(((targetY - Position.Y) * 2.4f) + EvadeVelocity.Y, -12f, 12f),
            context.PlayerSpeed - closing);
        Roll = -Math.Clamp(Velocity.X / 14f, -1f, 1f) * 0.5f;

        _cooldown -= deltaSeconds;
        if (_cooldown <= 0f && ahead > 25f)
        {
            _cooldown = RingInterval;
            RingsFired++;
            context.FirePlasmaRing(Position + new Vector3(0f, 0f, -1f), RingCount, RingSpread, RingClosing, phase: Age);
        }
    }
}

/// <summary>What a helicopter is doing.</summary>
public enum HeliState
{
    /// <summary>Hovering ahead, tracking the player's height and taking the odd shot.</summary>
    Hover,

    /// <summary>Rotor speeding up and tilting forward: it's about to lunge.</summary>
    WindUp,

    /// <summary>Charging back at the player with its rotor at the height they were at.</summary>
    Lunge,

    /// <summary>Climbing back out ahead after a lunge.</summary>
    Recover,
}

/// <summary>
/// Helicopter: a gunship with a very wide rotor. It hovers ahead tracking the player's height, then winds up (the rotor
/// speeds up and it tilts) and lunges back at them with the rotor level with where they were. The rotor is a wide,
/// thin disc: get above it, or well below the body, before it arrives. Then it climbs back out ahead and does it again.
/// The body is what you shoot.
/// </summary>
public sealed class Helicopter : Enemy
{
    /// <summary>Height of the rotor disc above the body's centre.</summary>
    public const float RotorHeight = 3f;

    /// <summary>Radius of the rotor disc.</summary>
    public const float RotorRadius = 6.5f;

    /// <summary>Half the rotor disc's thickness (the hazard is this thin).</summary>
    public const float RotorHalfThickness = 0.6f;

    /// <summary>Seconds it hovers between lunges.</summary>
    public const float HoverSeconds = 3.5f;

    /// <summary>Seconds of warning before a lunge.</summary>
    public const float WindUpSeconds = 1.2f;

    /// <summary>Rotor animation frames.</summary>
    public const int RotorFrames = 4;

    private const float StationDistance = 55f;
    private const float LungeSpeed = 38f;
    private const float LungePast = 12f;
    private const float StayTime = 30f;
    private const float FireInterval = 2.4f;
    private const float StrikeCooldown = 1.5f;

    private float _stateTime;
    private float _hoverFor;
    private float _cooldown = 1.5f;
    private Vector2 _lungeTarget;
    private float _rotorAngle;
    private float _strikeCooldown;

    /// <summary>Creates a helicopter; it first lunges after <paramref name="firstLungeDelay"/> seconds of hovering.</summary>
    public Helicopter(Vector3 position, float firstLungeDelay = HoverSeconds)
        : base(EnemyKind.Helicopter, position, health: 10, radius: 1.8f)
    {
        _hoverFor = firstLungeDelay;
    }

    /// <summary>What it's doing now.</summary>
    public HeliState State { get; private set; } = HeliState.Hover;

    /// <summary>Lunges started so far.</summary>
    public int Lunges { get; private set; }

    /// <summary>Times its rotor (or body) has struck the player.</summary>
    public int Strikes { get; private set; }

    /// <summary>Centre of the rotor disc, in rail space.</summary>
    public Vector3 RotorCentre => Position + new Vector3(0f, RotorHeight, 0f);

    /// <inheritdoc />
    public override float ContactDamage => 18f;

    /// <inheritdoc />
    public override float ExplosionSize => 3f;

    /// <inheritdoc />
    public override float DespawnDistance => LungePast + 30f;

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => (PickupKind.SmallShield, 0.6f);

    /// <inheritdoc />
    public override Vector4? Light => new Vector4(1f, 0.9f, 0.7f, 8f);

    /// <inheritdoc />
    public override Vector3 LightOffset => new(0f, -1f, -1.5f);

    /// <summary>
    /// True if a player sphere at <paramref name="player"/> is within reach: the body is a sphere, the rotor a wide,
    /// thin disc above it.
    /// </summary>
    public bool Reaches(Vector3 player, float radius)
    {
        if (base.TouchesPlayer(player, radius))
        {
            return true;
        }

        Vector3 d = player - RotorCentre;
        float across = MathF.Sqrt((d.X * d.X) + (d.Z * d.Z));
        return across <= RotorRadius + radius && MathF.Abs(d.Y) <= RotorHalfThickness + radius;
    }

    /// <summary>
    /// <see cref="Reaches"/>, but a strike counts once: the rotor sweeps through the player over many steps, and each
    /// touch would otherwise ram it again. After a strike it can't touch the player for a moment.
    /// </summary>
    public override bool TouchesPlayer(Vector3 player, float radius)
    {
        if (_strikeCooldown > 0f || !Reaches(player, radius))
        {
            return false;
        }

        _strikeCooldown = StrikeCooldown;
        Strikes++;
        return true;
    }

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        _stateTime += deltaSeconds;
        _strikeCooldown = MathF.Max(0f, _strikeCooldown - deltaSeconds);
        float ahead = context.AheadOfPlayer(Position);
        float rotorSpeed = State == HeliState.WindUp ? 6f + (_stateTime * 12f) : State == HeliState.Lunge ? 20f : 6f;
        _rotorAngle += rotorSpeed * deltaSeconds;
        Frame = (int)(_rotorAngle / (MathF.PI * 0.5f / RotorFrames)) % RotorFrames;

        if (Age > StayTime && State is HeliState.Hover or HeliState.Recover)
        {
            Velocity = new Vector3(Velocity.X * 0.97f, 8f, context.PlayerSpeed + 40f);
            Pitch = Approach(Pitch, -0.3f, 3f, deltaSeconds);
            if (ahead > 240f)
            {
                Leave();
            }

            return;
        }

        switch (State)
        {
            case HeliState.Hover:
                Hold(context, ahead, StationDistance);
                Pitch = Approach(Pitch, 0f, 4f, deltaSeconds);
                _cooldown -= deltaSeconds;
                if (_cooldown <= 0f && ahead > 25f)
                {
                    _cooldown = FireInterval;
                    context.FireAtPlayer(Position + new Vector3(0f, -0.8f, -1.8f), lead: 0.3f);
                }

                if (_stateTime >= _hoverFor)
                {
                    Enter(HeliState.WindUp);
                    context.Play(Sfx.Rotor, 1f, 1.2f);
                }

                break;

            case HeliState.WindUp:
                Hold(context, ahead, StationDistance);
                Pitch = Approach(Pitch, -0.35f, 5f, deltaSeconds); // tips its rotor toward the player
                if (_stateTime >= WindUpSeconds)
                {
                    // Commits to where the player is now: the rotor comes in at their height.
                    _lungeTarget = new Vector2(context.PlayerPosition.X, context.PlayerPosition.Y - RotorHeight);
                    Lunges++;
                    Enter(HeliState.Lunge);
                }

                break;

            case HeliState.Lunge:
                Velocity = new Vector3(
                    Math.Clamp((_lungeTarget.X - Position.X) * 3f, -14f, 14f),
                    Math.Clamp((_lungeTarget.Y - Position.Y) * 3f, -10f, 10f),
                    context.PlayerSpeed - LungeSpeed);
                if (ahead < -LungePast)
                {
                    Enter(HeliState.Recover);
                }

                break;

            case HeliState.Recover:
                Pitch = Approach(Pitch, 0.2f, 3f, deltaSeconds);
                Velocity = new Vector3(Velocity.X * 0.95f, Math.Clamp((context.PlayerPosition.Y + 4f - Position.Y) * 1.5f, -8f, 8f),
                    context.PlayerSpeed + 30f);
                if (ahead > StationDistance - 5f)
                {
                    _hoverFor = HoverSeconds;
                    Enter(HeliState.Hover);
                }

                break;
        }

        Roll = -Math.Clamp(Velocity.X / 12f, -1f, 1f) * 0.35f;
    }

    /// <summary>Hovers <paramref name="station"/> ahead with its rotor level with the player.</summary>
    private void Hold(EnemyContext context, float ahead, float station)
    {
        float closing = Math.Clamp((ahead - station) * 1.2f, -20f, 40f);
        Velocity = new Vector3(
            Math.Clamp((context.PlayerPosition.X - Position.X) * 1.2f, -10f, 10f),
            Math.Clamp((context.PlayerPosition.Y - RotorHeight - Position.Y) * 1.5f, -8f, 8f),
            context.PlayerSpeed - closing);
    }

    private void Enter(HeliState state)
    {
        State = state;
        _stateTime = 0f;
    }
}
