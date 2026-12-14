using System.Numerics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;

namespace PolyGunner.Game.Enemies;

/// <summary>The shape of a <see cref="Telegraph"/> strike, across the screen box.</summary>
public enum TelegraphShape
{
    /// <summary>A long, thin band at an angle (a thrown tree's path, an eye beam).</summary>
    Line,

    /// <summary>The left, right, bottom or top half of the screen.</summary>
    Half,

    /// <summary>One quarter of the screen.</summary>
    Quadrant,

    /// <summary>A round patch (a nova laser, a fist slam).</summary>
    Disc,
}

/// <summary>How a <see cref="Telegraph"/> shows itself.</summary>
public enum TelegraphStyle
{
    /// <summary>
    /// A quiet warning (a thin dashed line, corner marks, a thin ring) and nothing when it strikes: whatever the boss
    /// throws along it (a tree, a claw, a nautiloid) is the strike.
    /// </summary>
    Marker,

    /// <summary>A quiet warning, then a burning beam or blast across the shape as it strikes (an eye beam, a warp beam).</summary>
    Beam,

    /// <summary>Not drawn at all: the thing coming at you (a wall of ice, a whipping vine) is warning enough.</summary>
    Hidden,
}

/// <summary>
/// A telegraphed strike, shared by the Round 8 bosses and hazards. It appears as a blinking glow outline well ahead of
/// the player and slides in to meet them, blinking faster, while it <i>warns</i>; then it fills solid and <i>strikes</i>:
/// for a moment, anyone inside the shape is hurt. Shots pass through it. Whatever flies along the strike (a tree, a
/// missile, a beam) is drawn by the boss with <see cref="FlyingProp"/>s; this only decides who gets hit, and shows where.
/// </summary>
public sealed class Telegraph : Enemy
{
    /// <summary>The screen box as telegraphs see it (a little bigger than the ship's own box, so the edges are covered).</summary>
    public const float Left = -11.5f, Right = 11.5f, Bottom = -7.5f, Top = 9f;

    /// <summary>
    /// Mesh frames: rectangle corner marks dim, bright, and a burning blast; disc ring dim, bright, and a burning blast;
    /// line dashes dim, bright, and a beam.
    /// </summary>
    public const int RectDim = 0, RectBright = 1, RectFilled = 2, DiscDim = 3, DiscBright = 4, DiscFilled = 5,
        LineDim = 6, LineBright = 7, LineBeam = 8;

    private readonly Vector2 _half;
    private readonly float _lead;

    /// <summary>Creates a strike. Prefer the factory methods.</summary>
    public Telegraph(TelegraphShape shape, Vector2 centre, Vector2 halfSize, float angle, float warnSeconds, float strikeSeconds,
        float damage, float lead = 30f)
        : base(EnemyKind.Telegraph, new Vector3(centre, 0f), health: 999, radius: 1f)
    {
        Shape = shape;
        _half = halfSize;
        Angle = angle;
        WarnSeconds = MathF.Max(0.05f, warnSeconds);
        StrikeSeconds = MathF.Max(0.05f, strikeSeconds);
        Damage = damage;
        _lead = lead;
        Roll = -angle; // drawn facing the player, which mirrors X
        VisualScale = shape == TelegraphShape.Disc ? new Vector3(halfSize.X, halfSize.X, 1f) : new Vector3(halfSize.X * 2f, halfSize.Y * 2f, 1f);
        Frame = shape == TelegraphShape.Disc ? DiscDim : RectDim;
    }

    /// <summary>A band <paramref name="halfThickness"/> thick through <paramref name="through"/> at <paramref name="angle"/> radians.</summary>
    public static Telegraph Line(Vector2 through, float angle, float halfThickness, float warnSeconds, float strikeSeconds = 0.5f, float damage = 22f, float lead = 30f) =>
        new(TelegraphShape.Line, through, new Vector2(40f, halfThickness), angle, warnSeconds, strikeSeconds, damage, lead);

    /// <summary>Half the screen: <paramref name="side"/> 0 left, 1 right, 2 bottom, 3 top.</summary>
    public static Telegraph Half(int side, float warnSeconds, float strikeSeconds = 0.6f, float damage = 24f, float lead = 30f)
    {
        float midX = (Left + Right) * 0.5f, midY = (Bottom + Top) * 0.5f;
        (Vector2 centre, Vector2 half) = (side & 3) switch
        {
            0 => (new Vector2((Left + midX) * 0.5f, midY), new Vector2((midX - Left) * 0.5f, (Top - Bottom) * 0.5f)),
            1 => (new Vector2((Right + midX) * 0.5f, midY), new Vector2((Right - midX) * 0.5f, (Top - Bottom) * 0.5f)),
            2 => (new Vector2(midX, (Bottom + midY) * 0.5f), new Vector2((Right - Left) * 0.5f, (midY - Bottom) * 0.5f)),
            _ => (new Vector2(midX, (Top + midY) * 0.5f), new Vector2((Right - Left) * 0.5f, (Top - midY) * 0.5f)),
        };
        return new Telegraph(TelegraphShape.Half, centre, half, 0f, warnSeconds, strikeSeconds, damage, lead);
    }

    /// <summary>A quarter of the screen: <paramref name="quadrant"/> 0 top-left, 1 top-right, 2 bottom-left, 3 bottom-right.</summary>
    public static Telegraph Quadrant(int quadrant, float warnSeconds, float strikeSeconds = 0.5f, float damage = 22f, float lead = 30f)
    {
        float midX = (Left + Right) * 0.5f, midY = (Bottom + Top) * 0.5f;
        bool right = (quadrant & 1) == 1, bottom = (quadrant & 2) == 2;
        var half = new Vector2((Right - Left) * 0.25f, (Top - Bottom) * 0.25f);
        var centre = new Vector2(right ? midX + half.X : midX - half.X, bottom ? midY - half.Y : midY + half.Y);
        return new Telegraph(TelegraphShape.Quadrant, centre, half, 0f, warnSeconds, strikeSeconds, damage, lead);
    }

    /// <summary>A round patch of <paramref name="radius"/> around <paramref name="centre"/>.</summary>
    public static Telegraph Disc(Vector2 centre, float radius, float warnSeconds, float strikeSeconds = 0.6f, float damage = 26f, float lead = 30f) =>
        new(TelegraphShape.Disc, centre, new Vector2(radius, radius), 0f, warnSeconds, strikeSeconds, damage, lead);

    public TelegraphShape Shape { get; }

    /// <summary>How it shows itself: a quiet marker (the default), a marker then a beam, or nothing at all.</summary>
    public TelegraphStyle Style { get; private set; } = TelegraphStyle.Marker;

    /// <summary>Sets how it shows itself (for chaining onto the factory methods).</summary>
    public Telegraph As(TelegraphStyle style)
    {
        Style = style;
        return this;
    }

    /// <inheritdoc />
    public override bool IsVisible => Style switch
    {
        TelegraphStyle.Hidden => false,
        TelegraphStyle.Marker => !IsStriking && Age < WarnSeconds,
        _ => true,
    };

    /// <summary>Radians from horizontal (lines only).</summary>
    public float Angle { get; }

    public float WarnSeconds { get; }

    public float StrikeSeconds { get; }

    public float Damage { get; }

    /// <summary>The box-space centre of the shape.</summary>
    public Vector2 Centre => new(Position.X, Position.Y);

    /// <summary>Half the shape's size (a disc's radius in X).</summary>
    public Vector2 HalfSize => _half;

    /// <summary>True while it can hurt.</summary>
    public bool IsStriking => Age >= WarnSeconds && Age < WarnSeconds + StrikeSeconds;

    /// <summary>True the step it first strikes (for the boss's sound and effects).</summary>
    public bool StruckNow { get; private set; }

    /// <summary>0..1 through the warning.</summary>
    public float WarnProgress => Math.Clamp(Age / WarnSeconds, 0f, 1f);

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override bool StopsShots => false;

    /// <inheritdoc />
    public override bool CountsAsHit => false;

    /// <inheritdoc />
    public override float ContactDamage => Damage;

    /// <inheritdoc />
    public override float DespawnDistance => 1000f;

    /// <inheritdoc />
    public override Vector4? Light => !IsVisible ? null : IsStriking ? new Vector4(1f, 0.45f, 0.2f, 14f) : null;

    /// <summary>True if box point <paramref name="point"/> (with a margin of <paramref name="radius"/>) lies inside the shape.</summary>
    public bool Contains(Vector2 point, float radius)
    {
        Vector2 offset = point - Centre;
        if (Shape == TelegraphShape.Disc)
        {
            return offset.Length() <= _half.X + radius;
        }

        float c = MathF.Cos(Angle), s = MathF.Sin(Angle);
        var local = new Vector2((offset.X * c) + (offset.Y * s), (-offset.X * s) + (offset.Y * c));
        return MathF.Abs(local.X) <= _half.X + radius && MathF.Abs(local.Y) <= _half.Y + radius;
    }

    /// <inheritdoc />
    public override bool TouchesPlayer(Vector3 player, float radius) =>
        Damage > 0f && IsStriking && MathF.Abs(player.Z - Position.Z) < 4f && Contains(new Vector2(player.X, player.Y), radius * 0.5f);

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        bool wasStriking = Age - deltaSeconds >= WarnSeconds;
        float lead = _lead * (1f - WarnProgress);
        Position = new Vector3(Position.X, Position.Y, context.PlayerPosition.Z + lead + 0.5f);
        Velocity = new Vector3(0f, 0f, context.PlayerSpeed);

        (int dim, int bright, int strike) = Shape switch
        {
            TelegraphShape.Disc => (DiscDim, DiscBright, DiscFilled),
            TelegraphShape.Line => (LineDim, LineBright, LineBeam),
            _ => (RectDim, RectBright, RectFilled),
        };
        if (IsStriking)
        {
            Frame = strike;
            StruckNow = !wasStriking;
        }
        else
        {
            StruckNow = false;

            // Mostly dim, with a short bright blink that comes faster as it closes in.
            float blinkRate = 2.5f + (7f * WarnProgress);
            Frame = (Age * blinkRate) % 1f < 0.25f ? bright : dim;
        }

        if (Age >= WarnSeconds + StrikeSeconds)
        {
            Leave();
        }
    }
}

/// <summary>What a <see cref="FlyingProp"/> looks like (its mesh frame).</summary>
public enum PropLook
{
    /// <summary>An uprooted tree, roots and all.</summary>
    Tree,

    /// <summary>A coiled nautiloid shell missile.</summary>
    Nautiloid,

    /// <summary>A burning comet rock.</summary>
    CometRock,

    /// <summary>A ring on the ground marking where something will land.</summary>
    GroundMarker,

    /// <summary>A thin glowing beam, one unit long along +Z (stretched with the scale).</summary>
    Beam,

    /// <summary>A rush of leaves and splinters (a lurker bursting out of the canopy).</summary>
    LeafBurst,

    /// <summary>A splash of lava.</summary>
    LavaSplash,

    /// <summary>Fat chain links (a fist's cable), along +Z.</summary>
    Chain,

    /// <summary>A wide wall of water (a tidal wave), one unit wide.</summary>
    WaterWall,

    /// <summary>A whipping green vine, along +Z.</summary>
    Vine,

    /// <summary>A shard of ice.</summary>
    IceShard,

    /// <summary>A wall of ice spikes, one unit wide.</summary>
    IceWall,
}

/// <summary>
/// Scenery that flies: a thrown tree, a nautiloid on its way to its quadrant, a comet's marker. It moves from one
/// point to another (relative to the player, or anchored to the rail) and never collides; whatever hurts is a
/// <see cref="Telegraph"/> or an enemy of its own.
/// </summary>
public sealed class FlyingProp : Enemy
{
    private readonly Vector3 _from;
    private readonly Vector3 _to;
    private readonly float _seconds;
    private readonly bool _relative;
    private readonly Vector3 _spin;
    private readonly float _arc;

    /// <summary>
    /// Creates a prop that flies from <paramref name="from"/> to <paramref name="to"/> in <paramref name="seconds"/>. With
    /// <paramref name="relativeToPlayer"/> the points' Z are distances ahead of the player; otherwise rail distances.
    /// </summary>
    public FlyingProp(PropLook look, Vector3 from, Vector3 to, float seconds, bool relativeToPlayer = true, Vector3? scale = null,
        Vector3? spin = null, float arc = 0f, bool explodes = false)
        : base(EnemyKind.Prop8, from, health: 999, radius: 0f)
    {
        Look = look;
        _from = from;
        _to = to;
        _seconds = MathF.Max(0.05f, seconds);
        _relative = relativeToPlayer;
        _spin = spin ?? Vector3.Zero;
        _arc = arc;
        ExplodesAtEnd = explodes;
        Frame = (int)look;
        VisualScale = scale ?? Vector3.One;
    }

    public PropLook Look { get; }

    /// <summary>True to go off in an explosion when it arrives.</summary>
    public bool ExplodesAtEnd { get; }

    /// <summary>0..1 along its flight.</summary>
    public float Progress => Math.Clamp(Age / _seconds, 0f, 1f);

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override bool StopsShots => false;

    /// <inheritdoc />
    public override bool CountsAsHit => false;

    /// <inheritdoc />
    public override bool ExplodesWhenLeaving => ExplodesAtEnd;

    /// <inheritdoc />
    public override float ExplosionSize => Look == PropLook.CometRock ? 3.5f : 2f;

    /// <inheritdoc />
    public override float DespawnDistance => 1000f;

    /// <inheritdoc />
    public override Vector4? Light => Look switch
    {
        PropLook.CometRock => new Vector4(1f, 0.6f, 0.25f, 16f),
        PropLook.Nautiloid => new Vector4(0.4f, 1f, 0.7f, 8f),
        PropLook.LavaSplash => new Vector4(1f, 0.45f, 0.1f, 10f),
        PropLook.GroundMarker => new Vector4(1f, 0.3f, 0.2f, 8f),
        _ => null,
    };

    /// <summary>Sets a fixed attitude (for beams and markers that don't spin).</summary>
    public void SetAttitude(float yaw, float pitch, float roll)
    {
        Yaw = yaw;
        Pitch = pitch;
        Roll = roll;
    }

    /// <summary>
    /// The yaw and pitch that point a mesh's local +Z along rail-space direction <paramref name="direction"/>, for an
    /// enemy drawn facing the player (which mirrors X).
    /// </summary>
    public static (float Yaw, float Pitch) AimAlong(Vector3 direction)
    {
        if (direction.LengthSquared() < 1e-8f)
        {
            return (0f, 0f);
        }

        Vector3 local = Vector3.Normalize(new Vector3(-direction.X, direction.Y, direction.Z));
        return (MathF.Atan2(local.X, local.Z), -MathF.Asin(Math.Clamp(local.Y, -1f, 1f)));
    }

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        float t = Progress;
        Vector3 at = Vector3.Lerp(_from, _to, t) + new Vector3(0f, _arc * 4f * t * (1f - t), 0f);
        if (_relative)
        {
            at.Z += context.PlayerPosition.Z;
        }

        Velocity = (at - Position) / MathF.Max(deltaSeconds, 1e-4f);
        Position = at - (Velocity * deltaSeconds); // the base adds the velocity back
        Yaw += _spin.Y * deltaSeconds;
        Pitch += _spin.X * deltaSeconds;
        Roll += _spin.Z * deltaSeconds;

        if (Age >= _seconds)
        {
            if (ExplodesAtEnd)
            {
                Detonate();
            }
            else
            {
                Leave();
            }
        }
    }
}

/// <summary>
/// A black hole: a spinning knot of darkness with a purple accretion ring, hanging in the path. Inside
/// <see cref="PullRange"/> it drags the ship toward it (harder the closer it gets); touching the horizon hurts and
/// spits the ship back out. It can't be destroyed: boost past, or fly wide.
/// </summary>
public sealed class BlackHole : Enemy
{
    /// <summary>How far (box distance) its pull reaches.</summary>
    public const float PullRange = 22f;

    /// <summary>Strongest pull, in box units per second, at the horizon.</summary>
    public const float PullStrength = 14f;

    /// <summary>Radius of the event horizon.</summary>
    public const float HorizonRadius = 2.4f;

    /// <summary>How far along the rail (either way) its pull reaches.</summary>
    public const float DepthReach = 26f;

    private readonly float _lifetime;
    private readonly bool _keepsPace;

    /// <summary>Creates a black hole at <paramref name="position"/>; one that <paramref name="keepsPace"/> rides with the player.</summary>
    public BlackHole(Vector3 position, bool keepsPace = false, float lifetime = 0f)
        : base(EnemyKind.BlackHole, position, health: 999, radius: HorizonRadius)
    {
        _keepsPace = keepsPace;
        _lifetime = lifetime;
    }

    /// <summary>How hard it's pulling the player right now (0..1), for effects.</summary>
    public float PullNow { get; private set; }

    /// <summary>
    /// True for a hole that comes for you (the Phantom's): it closes in along the rail and drifts across the screen
    /// toward where you were when it was dropped (bending a little after you), until it's past. Keep moving.
    /// </summary>
    public bool Seeks { get; init; }

    private Vector2? _aim;

    /// <summary>How fast a seeking hole closes along the rail, relative to the player.</summary>
    public const float SeekClosing = 11f;

    /// <summary>How fast a seeking hole drifts across the screen toward the player.</summary>
    public const float SeekDrift = 2.6f;

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override bool StopsShots => false;

    /// <inheritdoc />
    public override bool CountsAsHit => false;

    /// <inheritdoc />
    public override float ContactDamage => 20f;

    /// <inheritdoc />
    public override float ExplosionSize => 2f;

    /// <inheritdoc />
    public override bool ExplodesWhenLeaving => _keepsPace;

    /// <inheritdoc />
    public override Vector4? Light => new Vector4(0.7f, 0.3f, 1f, 12f);

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        Roll += deltaSeconds * 2.2f;
        Frame = (int)(Age * 8f) % 2;
        Velocity = _keepsPace ? new Vector3(0f, 0f, context.PlayerSpeed) : Vector3.Zero;
        if (Seeks)
        {
            var ship = new Vector2(context.PlayerPosition.X, context.PlayerPosition.Y);
            _aim ??= ship;
            _aim = Vector2.Lerp(_aim.Value, ship, 1f - MathF.Exp(-0.35f * deltaSeconds));
            Vector2 across = _aim.Value - new Vector2(Position.X, Position.Y);
            Vector2 drift = across.LengthSquared() > 0.01f ? Vector2.Normalize(across) * MathF.Min(SeekDrift, across.Length() * 2f) : Vector2.Zero;
            Velocity = new Vector3(drift, context.PlayerSpeed - SeekClosing);
            if (Position.Z < context.PlayerPosition.Z - 20f)
            {
                Leave();
                return;
            }
        }

        if (_lifetime > 0f && Age > _lifetime)
        {
            Leave();
            return;
        }

        // The pull: toward the hole, through the box, while it's near along the rail.
        Vector3 player = context.PlayerPosition;
        float depth = MathF.Abs(Position.Z - player.Z);
        var toHole = new Vector2(Position.X - player.X, Position.Y - player.Y);
        float distance = toHole.Length();
        PullNow = 0f;
        if (depth < DepthReach && distance < PullRange && distance > 0.05f)
        {
            float closeness = 1f - (distance / PullRange);
            float along = 1f - (depth / DepthReach);
            PullNow = closeness * along;
            context.PullPlayer(Vector2.Normalize(toHole) * (PullStrength * PullNow * (0.4f + (0.6f * closeness))));
        }
    }
}

/// <summary>A derelict hulk drifting in the dark: solid, armoured, slowly tumbling. Fly round it.</summary>
public sealed class Derelict : Enemy
{
    private readonly Engine.Physics.Box3[] _solids = new Engine.Physics.Box3[1];
    private readonly Vector3 _half;
    private readonly float _drift;

    /// <summary>Creates a hulk at <paramref name="position"/>; <paramref name="seed"/> picks its size and look.</summary>
    public Derelict(Vector3 position, int seed)
        : base(EnemyKind.Derelict, position, health: 999, radius: 6f)
    {
        var random = new Random(seed);
        float scale = 0.8f + (random.NextSingle() * 0.5f);
        _half = new Vector3(5f, 2.6f, 9f) * scale;
        VisualScale = new Vector3(scale);
        Frame = random.Next(2);
        _drift = (random.NextSingle() - 0.5f) * 2f;
        Yaw = (random.NextSingle() - 0.5f) * 0.6f;
    }

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override bool CountsAsHit => false;

    /// <inheritdoc />
    public override bool AlignsWithRail => true;

    /// <inheritdoc />
    public override float DespawnDistance => 40f;

    /// <inheritdoc />
    public override IReadOnlyList<Engine.Physics.Box3> Solids => _solids;

    /// <inheritdoc />
    public override Vector4? Light => new Vector4(0.9f, 0.25f, 0.2f, 6f);

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        Velocity = new Vector3(_drift, 0f, 0f);
        Roll = 0.12f * MathF.Sin(Age * 0.4f);
        Vector3 next = Position + (Velocity * deltaSeconds);
        _solids[0] = new Engine.Physics.Box3(next - _half, next + _half);
    }
}

/// <summary>
/// A comet: it streaks down out of the sky along a glowing trail to a spot on the ground ahead, marked by a blinking
/// ring, and blasts a crater there. The blast column hurts if you're flying through it as it lands.
/// </summary>
public sealed class Comet : Enemy
{
    /// <summary>Seconds from appearing to landing.</summary>
    public const float FallSeconds = 2.4f;

    /// <summary>How long the blast column burns.</summary>
    public const float BlastSeconds = 0.9f;

    /// <summary>Radius of the blast.</summary>
    public const float BlastRadius = 6.5f;

    /// <summary>Height of the blast column above the ground.</summary>
    public const float BlastHeight = 12f;

    private readonly Vector3 _impact;
    private readonly Vector3 _start;
    private bool _markerPlaced;
    private bool _landed;

    /// <summary>Creates a comet that will land at <paramref name="impact"/> (rail space, on the ground).</summary>
    public Comet(Vector3 impact, float fromSide)
        : base(EnemyKind.Comet, impact + new Vector3(fromSide * 40f, 70f, 90f), health: 999, radius: 1.5f)
    {
        _impact = impact;
        _start = Position;
    }

    /// <summary>True once it has hit the ground.</summary>
    public bool HasLanded => _landed;

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override bool StopsShots => false;

    /// <inheritdoc />
    public override bool CountsAsHit => false;

    /// <inheritdoc />
    public override float ContactDamage => 24f;

    /// <inheritdoc />
    public override bool IsVisible => !_landed;

    /// <inheritdoc />
    public override float ExplosionSize => 4f;

    /// <inheritdoc />
    public override Vector4? Light => new Vector4(1f, 0.6f, 0.25f, _landed ? 22f : 14f);

    /// <inheritdoc />
    public override bool TouchesPlayer(Vector3 player, float radius)
    {
        if (!_landed)
        {
            return false;
        }

        var flat = new Vector2(player.X - _impact.X, player.Z - _impact.Z);
        return flat.Length() < BlastRadius + radius && player.Y < _impact.Y + BlastHeight;
    }

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        if (!_markerPlaced)
        {
            _markerPlaced = true;
            var marker = new FlyingProp(PropLook.GroundMarker, _impact + new Vector3(0f, 0.3f, 0f), _impact + new Vector3(0f, 0.3f, 0f), FallSeconds,
                relativeToPlayer: false, scale: new Vector3(BlastRadius, 1f, BlastRadius));
            context.Spawn(marker);

            // The projected trail: a beam from the comet's start to its landing spot.
            Vector3 path = _impact - _start;
            var trail = new FlyingProp(PropLook.Beam, _start, _start, FallSeconds, relativeToPlayer: false,
                scale: new Vector3(0.35f, 0.35f, path.Length()));
            (float yaw, float pitch) = FlyingProp.AimAlong(path);
            trail.SetAttitude(yaw, pitch, 0f);
            context.Spawn(trail);
            context.Play(Sfx.MissileLaunch, 0.7f, 0.6f);
        }

        if (!_landed)
        {
            float t = Math.Clamp(Age / FallSeconds, 0f, 1f);
            Vector3 at = Vector3.Lerp(_start, _impact, t * t);
            Velocity = (at - Position) / MathF.Max(deltaSeconds, 1e-4f);
            Roll += deltaSeconds * 5f;
            if (t >= 1f)
            {
                _landed = true;
                Velocity = Vector3.Zero;
                Position = _impact;
                context.Effects.Explode(_impact + new Vector3(0f, 2f, 0f), Vector3.Zero, 5f);
                context.Effects.Explode(_impact + new Vector3(2f, 5f, 0f), Vector3.Zero, 3f);
                context.Play(Sfx.ExplosionLarge, 1f, 0.7f);
            }

            return;
        }

        Velocity = Vector3.Zero;
        if (Age > FallSeconds + BlastSeconds)
        {
            Leave();
        }
    }
}

/// <summary>A ring of fire hanging across the path: fly through the hole; the burning rim hurts.</summary>
public sealed class FireRing : Enemy
{
    /// <summary>Radius to the middle of the rim.</summary>
    public const float RingRadius = 5.5f;

    /// <summary>Half the rim's thickness.</summary>
    public const float RimHalf = 1.1f;

    /// <summary>Creates a ring at <paramref name="position"/>.</summary>
    public FireRing(Vector3 position)
        : base(EnemyKind.FireRing, position, health: 999, radius: RingRadius + RimHalf)
    {
    }

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override bool StopsShots => false;

    /// <inheritdoc />
    public override bool CountsAsHit => false;

    /// <inheritdoc />
    public override float ContactDamage => 14f;

    /// <inheritdoc />
    public override Vector4? Light => new Vector4(1f, 0.5f, 0.15f, 14f);

    /// <inheritdoc />
    public override bool TouchesPlayer(Vector3 player, float radius)
    {
        if (MathF.Abs(player.Z - Position.Z) > radius + 0.8f)
        {
            return false;
        }

        float fromCentre = new Vector2(player.X - Position.X, player.Y - Position.Y).Length();
        return MathF.Abs(fromCentre - RingRadius) < RimHalf + radius;
    }

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        Velocity = Vector3.Zero;
        Roll += deltaSeconds * 1.4f;
        Frame = (int)(Age * 10f) % 2;
    }
}

/// <summary>
/// A wall of lava rolling along the ground toward the player over half the screen (left or right). It rises out of the
/// lava well ahead, spitting sparks; go over it, or switch to the other half.
/// </summary>
public sealed class LavaWave : Enemy
{
    /// <summary>Height of the wave above the ground.</summary>
    public const float Height = 7.5f;

    /// <summary>Closing speed, relative to the player.</summary>
    public const float ClosingSpeed = 26f;

    private readonly int _side;
    private bool _warned;

    /// <summary>Creates a wave on <paramref name="side"/> (-1 left, 1 right) at <paramref name="position"/> (Y on the ground).</summary>
    public LavaWave(Vector3 position, int side)
        : base(EnemyKind.LavaWave, position with { X = side * 6f }, health: 999, radius: 1f)
    {
        _side = side < 0 ? -1 : 1;
    }

    /// <summary>-1 for the left half, 1 for the right.</summary>
    public int Side => _side;

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override bool StopsShots => false;

    /// <inheritdoc />
    public override bool CountsAsHit => false;

    /// <inheritdoc />
    public override float ContactDamage => 20f;

    /// <inheritdoc />
    public override float DespawnDistance => 15f;

    /// <inheritdoc />
    public override Vector4? Light => new Vector4(1f, 0.45f, 0.1f, 18f);

    /// <inheritdoc />
    public override bool TouchesPlayer(Vector3 player, float radius)
    {
        if (MathF.Abs(player.Z - Position.Z) > 1.5f + radius)
        {
            return false;
        }

        bool onSide = _side < 0 ? player.X < 0.5f + radius : player.X > -0.5f - radius;
        float rise = Math.Clamp(Age / 0.8f, 0f, 1f);
        return onSide && player.Y < Position.Y + (Height * rise) + radius;
    }

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        if (!_warned)
        {
            _warned = true;
            context.Play(Sfx.LavaSpit, 1f, 0.6f);
        }

        float rise = Math.Clamp(Age / 0.8f, 0f, 1f);
        VisualScale = new Vector3(1f, 0.2f + (0.8f * rise), 1f);
        Frame = (int)(Age * 8f) % 2;
        Velocity = new Vector3(0f, 0f, context.PlayerSpeed - ClosingSpeed);
        if (((int)(Age * 20f) % 3) == 0)
        {
            context.Effects.Spark(Position + new Vector3(_side * (2f + (Age * 13f % 7f)) * 0.5f, Height * rise, 0f), Velocity, 0.8f);
        }

        if (Age > 9f)
        {
            Leave();
        }
    }
}
