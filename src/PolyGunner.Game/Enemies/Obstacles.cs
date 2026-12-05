using System.Numerics;
using PolyGunner.Engine.Physics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Flight;

namespace PolyGunner.Game.Enemies;

/// <summary>Which way a shutter's arrow points (and so which way it slides open).</summary>
public enum ShutterArrow
{
    Up,
    Down,
    Left,
    Right,
}

/// <summary>Builds the interactive obstacles (gates, shutters, lava plumes) from their waves.</summary>
public static class Obstacles
{
    /// <summary>How far ahead of the player an obstacle is put in (beyond any pop-in distance), so it's there when seen.</summary>
    public const float SpawnAhead = 260f;

    /// <summary>The obstacle for <paramref name="wave"/> at <paramref name="position"/>, or null if it isn't one.</summary>
    public static Enemy? Create(Wave wave, Vector3 position, RailPath rail)
    {
        float ground = RailSpace.GroundY(rail, position.Z);
        return wave.Kind switch
        {
            EnemyKind.ShootGate => new ShootGate(position, new Vector2(wave.Size.X, wave.Size.Y), cycles: false),
            EnemyKind.CycleGate => new ShootGate(position, new Vector2(wave.Size.X, wave.Size.Y), cycles: true),
            EnemyKind.HangarDoor => new HangarDoor(position, new Vector2(wave.Size.X, wave.Size.Y), ground),
            EnemyKind.Shutter => new Shutter(position, new Vector2(wave.Size.X, wave.Size.Y), (ShutterArrow)Math.Clamp(wave.Variant, 0, 3)),
            EnemyKind.LavaPlume => new LavaPlume(position with { Y = ground }, wave.Size.X, wave.Size.Y, wave.Variant),
            _ => null,
        };
    }
}

/// <summary>
/// Base for obstacles that sit still in rail space and are drawn lined up with the rail: nothing to shoot down for
/// points; the player flies through, round or into them. Most block with <see cref="Enemy.Solids"/>.
/// </summary>
public abstract class Obstacle : Enemy
{
    /// <summary>How thick (along the rail) a gate's frame and doors are.</summary>
    protected const float Thickness = 1.2f;

    /// <summary>
    /// How far past the opening a wall reaches, as a multiple of the opening's half-size (so the mesh, drawn scaled to the
    /// opening, matches the collision exactly). With the smallest opening allowed it still reaches past the screen box.
    /// </summary>
    public const float WallReach = 3.6f;

    /// <summary>The smallest half-size an opening can have.</summary>
    public const float MinHalf = 4f;

    private readonly List<Box3> _solids = [];

    /// <summary>Creates an obstacle.</summary>
    protected Obstacle(EnemyKind kind, Vector3 position, float radius = 0f)
        : base(kind, position, health: 9999, radius)
    {
    }

    /// <inheritdoc />
    public override bool AlignsWithRail => true;

    /// <inheritdoc />
    public override bool CountsAsHit => false;

    /// <inheritdoc />
    public override bool IsTough => true;

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override float DespawnDistance => 40f;

    /// <inheritdoc />
    public override IReadOnlyList<Box3>? Solids => _solids.Count == 0 ? null : _solids;

    /// <summary>The solid boxes this step (rebuilt by <see cref="SetSolids"/>).</summary>
    protected List<Box3> SolidList => _solids;

    /// <summary>Replaces the solid boxes.</summary>
    protected void SetSolids(IEnumerable<Box3> boxes)
    {
        _solids.Clear();
        _solids.AddRange(boxes);
    }

    /// <summary>A rail-space box spanning x and y (relative to <see cref="Enemy.Position"/>) and the obstacle's thickness.</summary>
    protected Box3 Slab(float x0, float x1, float y0, float y1, float depth = Thickness) =>
        new(new Vector3(Position.X + x0, Position.Y + y0, Position.Z - (depth * 0.5f)),
            new Vector3(Position.X + x1, Position.Y + y1, Position.Z + (depth * 0.5f)));

    /// <summary>
    /// The frame round an opening of half-size <paramref name="half"/> centred on the position, with walls reaching out
    /// past the screen box on every side.
    /// </summary>
    protected IEnumerable<Box3> FrameAround(Vector2 half)
    {
        float outX = half.X * (1f + WallReach), outY = half.Y * (1f + WallReach);
        yield return Slab(-outX, -half.X, -outY, outY);
        yield return Slab(half.X, outX, -outY, outY);
        yield return Slab(-half.X, half.X, half.Y, outY);
        yield return Slab(-half.X, half.X, -outY, -half.Y);
    }

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context) => Velocity = Vector3.Zero;
}

/// <summary>
/// A target on a gate or door: a glowing lock the player shoots. It records hits for its obstacle (which decides what
/// they do) and is never destroyed by them unless it's a breakable lock.
/// </summary>
public sealed class ObstacleLock : Enemy
{
    private readonly bool _breakable;

    /// <summary>Creates a lock (attach it to its obstacle).</summary>
    /// <param name="health">Hits to break it (breakable) or effectively endless.</param>
    /// <param name="breakable">True if it breaks when its health runs out (the obstacle then opens).</param>
    /// <param name="radius">Size of the target.</param>
    public ObstacleLock(int health, bool breakable, float radius = 1.8f)
        : base(EnemyKind.ObstacleLock, Vector3.Zero, breakable ? health : 9999, radius)
    {
        _breakable = breakable;
    }

    /// <summary>Hits taken so far.</summary>
    public int Hits => MaxHealth - Health;

    /// <summary>True when switched off: it stops glowing and shots pass it by.</summary>
    public bool Spent { get; set; }

    /// <summary>True for a target with no look of its own (a shutter's arrow is painted on the panel).</summary>
    public bool Hidden { get; init; }

    /// <inheritdoc />
    public override bool IsVisible => !Hidden;

    /// <inheritdoc />
    public override bool AlignsWithRail => true;

    /// <inheritdoc />
    public override bool CountsAsHit => false;

    /// <inheritdoc />
    public override bool StopsShots => !Spent;

    /// <inheritdoc />
    public override bool IsTough => !_breakable;

    /// <inheritdoc />
    public override float ExplosionSize => 1.5f;

    /// <inheritdoc />
    public override Vector4? Light => Spent ? null : new Vector4(1f, 0.3f, 0.2f, 9f);

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        // Frames: 0 glowing (pulse), 1 bright, 2 dark (spent).
        Frame = Spent ? 2 : ((int)(Age * 4f) & 1);
    }
}

/// <summary>
/// A gate across the whole path: a frame with walls out past the screen box and two doors closed across the opening.
/// Shoot the lock in the middle: a plain gate's doors slide apart and stay open (four hits); a cycling gate starts
/// opening and closing on a rhythm at the first hit, so you time your way through.
/// </summary>
public sealed class ShootGate : Obstacle
{
    /// <summary>Door frames drawn, from shut (0) to fully open.</summary>
    public const int DoorFrames = 6;

    /// <summary>Hits to blow a plain gate's lock.</summary>
    public const int LockHits = 4;

    /// <summary>Seconds a cycling gate stays open, then shut.</summary>
    public const float CycleOpenSeconds = 2.2f, CycleShutSeconds = 1.5f;

    private const float SlideSeconds = 0.55f;

    private readonly bool _cycles;
    private ObstacleLock? _lock;
    private bool _triggered;
    private float _cycleTime;

    /// <summary>Creates a gate whose opening has half-size <paramref name="half"/>, centred on <paramref name="position"/>.</summary>
    public ShootGate(Vector3 position, Vector2 half, bool cycles)
        : base(cycles ? EnemyKind.CycleGate : EnemyKind.ShootGate, position)
    {
        _cycles = cycles;
        Half = new Vector2(MathF.Max(MinHalf, half.X), MathF.Max(MinHalf, half.Y));
        VisualScale = new Vector3(Half.X, Half.Y, 1f);
        UpdateSolids();
    }

    /// <summary>Half-size of the opening.</summary>
    public Vector2 Half { get; }

    /// <summary>How open the doors are, 0 (shut) to 1.</summary>
    public float Openness { get; private set; }

    /// <summary>True once the lock has been shot (a plain gate: broken; a cycling gate: running).</summary>
    public bool Triggered => _triggered;

    /// <summary>The lock, once built.</summary>
    public ObstacleLock? Lock => _lock;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        base.Think(deltaSeconds, context);
        if (_lock is null)
        {
            // A plain gate's lock sits on the doors (and goes with them); a cycling gate's stays, so it's on the lintel.
            _lock = new ObstacleLock(LockHits, breakable: !_cycles);
            _lock.AttachTo(this, new Vector3(0f, _cycles ? Half.Y + 2.2f : 0f, -Thickness));
            context.Spawn(_lock);
        }

        if (!_triggered && (_cycles ? _lock.Hits > 0 : !_lock.IsActive))
        {
            _triggered = true;
            _cycleTime = 0f;
            context.Play(Sfx.DoorOpen);
        }

        float target = 0f;
        if (_triggered && !_cycles)
        {
            target = 1f;
        }
        else if (_triggered)
        {
            // Open, then shut, round and round; a hiss each time it starts to open.
            float before = _cycleTime;
            _cycleTime += deltaSeconds;
            float period = CycleOpenSeconds + CycleShutSeconds;
            if ((int)(before / period) != (int)(_cycleTime / period) && context.AheadOfPlayer(Position) < 200f)
            {
                context.Play(Sfx.DoorOpen, 0.7f);
            }

            target = (_cycleTime % period) < CycleOpenSeconds ? 1f : 0f;
        }

        float step = deltaSeconds / SlideSeconds;
        Openness = Math.Clamp(Openness + Math.Clamp(target - Openness, -step, step), 0f, 1f);
        Frame = (int)MathF.Round(Openness * (DoorFrames - 1));
        UpdateSolids();
    }

    private void UpdateSolids()
    {
        SolidList.Clear();
        SolidList.AddRange(FrameAround(Half));

        // Each door covers half the opening when shut and slides into the wall as it opens.
        float cover = Half.X * (1f - Openness);
        if (cover > 0.05f)
        {
            SolidList.Add(Slab(-Half.X, -Half.X + cover, -Half.Y, Half.Y));
            SolidList.Add(Slab(Half.X - cover, Half.X, -Half.Y, Half.Y));
        }
    }
}

/// <summary>
/// The door across a hangar tunnel's mouth: a heavy shutter, shot open through its lock (six hits), that rolls up into
/// the roof and stays up. The tunnel itself is scenery (a Hangar prop).
/// </summary>
public sealed class HangarDoor : Obstacle
{
    /// <summary>Frames from shut (0) to fully up.</summary>
    public const int DoorFrames = 6;

    /// <summary>Hits to blow the lock.</summary>
    public const int LockHits = 6;

    private const float RiseSeconds = 1.1f;

    private readonly float _ground;
    private ObstacleLock? _lock;

    /// <summary>Creates a door for an opening of half-size <paramref name="half"/> centred on <paramref name="position"/>.</summary>
    public HangarDoor(Vector3 position, Vector2 half, float groundY)
        : base(EnemyKind.HangarDoor, position)
    {
        Half = new Vector2(MathF.Max(MinHalf, half.X), MathF.Max(MinHalf, half.Y));
        _ground = groundY;
        VisualScale = new Vector3(Half.X, Half.Y, 1f);
        UpdateSolids();
    }

    /// <summary>Half-size of the opening.</summary>
    public Vector2 Half { get; }

    /// <summary>0 shut, 1 fully up.</summary>
    public float Openness { get; private set; }

    /// <summary>True once the lock is blown.</summary>
    public bool IsOpening => _lock is { IsActive: false };

    /// <summary>The lock, once built.</summary>
    public ObstacleLock? Lock => _lock;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        base.Think(deltaSeconds, context);
        if (_lock is null)
        {
            _lock = new ObstacleLock(LockHits, breakable: true, radius: 2.2f);
            _lock.AttachTo(this, new Vector3(0f, -Half.Y * 0.35f, -Thickness));
            context.Spawn(_lock);
        }

        if (IsOpening && Openness < 1f)
        {
            if (Openness == 0f)
            {
                context.Play(Sfx.DoorOpen, 1f, 0.8f);
            }

            Openness = MathF.Min(1f, Openness + (deltaSeconds / RiseSeconds));
        }

        Frame = (int)MathF.Round(Openness * (DoorFrames - 1));
        UpdateSolids();
    }

    private void UpdateSolids()
    {
        SolidList.Clear();
        SolidList.AddRange(FrameAround(Half));
        float bottom = -Half.Y + (2f * Half.Y * Openness);
        if (bottom < Half.Y - 0.05f)
        {
            SolidList.Add(Slab(-Half.X, Half.X, bottom, Half.Y));
        }

        // Below a ground-level opening the frame wall goes down into the ground; nothing more to do for _ground.
        _ = _ground;
    }
}

/// <summary>
/// A shutter wall across the path with a big arrow on it. As the player closes in, the shutter slides about 75% of the
/// way in the arrow's direction, leaving the rest of it standing on the other side: dip under, climb over or swing
/// round what's left. Shoot it (before it starts to move) to flip the arrow the other way.
/// </summary>
public sealed class Shutter : Obstacle
{
    /// <summary>Open steps drawn per arrow direction (0 shut .. last fully slid).</summary>
    public const int OpenSteps = 5;

    /// <summary>How far it slides: the share of the opening it clears.</summary>
    public const float SlideShare = 0.75f;

    /// <summary>It starts sliding when the player is this close.</summary>
    public const float TriggerDistance = 55f;

    private const float SlideSeconds = 0.6f;
    private const float FlipCooldown = 0.3f;

    private ObstacleLock? _target;
    private int _hitsSeen;
    private float _flipCooldown;
    private bool _sliding;

    /// <summary>Creates a shutter for an opening of half-size <paramref name="half"/>.</summary>
    public Shutter(Vector3 position, Vector2 half, ShutterArrow arrow)
        : base(EnemyKind.Shutter, position)
    {
        Half = new Vector2(MathF.Max(MinHalf, half.X), MathF.Max(MinHalf, half.Y));
        Arrow = arrow;
        VisualScale = new Vector3(Half.X, Half.Y, 1f);
        UpdateSolids();
    }

    /// <summary>Half-size of the opening.</summary>
    public Vector2 Half { get; }

    /// <summary>Which way it will slide.</summary>
    public ShutterArrow Arrow { get; private set; }

    /// <summary>0 shut, 1 slid as far as it goes.</summary>
    public float Openness { get; private set; }

    /// <summary>True once it has started sliding (the arrow is locked in).</summary>
    public bool IsSliding => _sliding;

    /// <summary>The shootable arrow, once built.</summary>
    public ObstacleLock? Target => _target;

    /// <summary>Mesh frame for an arrow and an open amount.</summary>
    public static int FrameFor(ShutterArrow arrow, float openness) => ((int)arrow * OpenSteps) + (int)MathF.Round(openness * (OpenSteps - 1));

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        base.Think(deltaSeconds, context);
        if (_target is null)
        {
            _target = new ObstacleLock(1, breakable: false, radius: MathF.Min(Half.X, Half.Y) * 0.45f) { Hidden = true };
            _target.AttachTo(this, new Vector3(0f, 0f, -Thickness));
            context.Spawn(_target);
        }

        _flipCooldown -= deltaSeconds;
        if (!_sliding && _target.Hits > _hitsSeen)
        {
            _hitsSeen = _target.Hits;
            if (_flipCooldown <= 0f)
            {
                Arrow = Arrow switch
                {
                    ShutterArrow.Up => ShutterArrow.Down,
                    ShutterArrow.Down => ShutterArrow.Up,
                    ShutterArrow.Left => ShutterArrow.Right,
                    _ => ShutterArrow.Left,
                };
                _flipCooldown = FlipCooldown;
                context.Play(Sfx.HatchOpen, 0.7f, 1.4f);
            }
        }

        if (!_sliding && context.AheadOfPlayer(Position) < TriggerDistance)
        {
            _sliding = true;
            _target.Spent = true;
            _target.Leave(); // the arrow rides off with the panel; nothing left to fly into
            context.Play(Sfx.DoorOpen, 1f, 1.2f);
        }

        if (_sliding)
        {
            Openness = MathF.Min(1f, Openness + (deltaSeconds / SlideSeconds));
        }

        Frame = FrameFor(Arrow, Openness);
        UpdateSolids();
    }

    private void UpdateSolids()
    {
        SolidList.Clear();
        SolidList.AddRange(FrameAround(Half));

        // The panel, moved along the arrow by its share of the opening.
        float shift = SlideShare * Openness;
        float x0 = -Half.X, x1 = Half.X, y0 = -Half.Y, y1 = Half.Y;
        switch (Arrow)
        {
            case ShutterArrow.Up:
                y0 += 2f * Half.Y * shift;
                break;
            case ShutterArrow.Down:
                y1 -= 2f * Half.Y * shift;
                break;
            case ShutterArrow.Left:
                x1 -= 2f * Half.X * shift;
                break;
            default:
                x0 += 2f * Half.X * shift;
                break;
        }

        SolidList.Add(Slab(x0, x1, y0, y1));
    }
}

/// <summary>
/// A lava vent in the ground. On a cycle it bubbles, spurts a warning, then blasts a column of lava up through the
/// flight path for a moment before it dies back. Touching the column burns; shots go straight through it.
/// </summary>
public sealed class LavaPlume : Obstacle
{
    /// <summary>Seconds per cycle.</summary>
    public const float Period = 4.2f;

    /// <summary>Share of the cycle: quiet until warning, then rising, full, falling.</summary>
    public const float WarnAt = 0.45f, RiseAt = 0.62f, FullAt = 0.68f, FallAt = 0.9f;

    /// <summary>Column flicker frames.</summary>
    public const int Frames = 3;

    private readonly float _offset;
    private float _lastCycle;

    /// <summary>Creates a vent at <paramref name="position"/> (on the ground).</summary>
    /// <param name="position">Rail-space foot of the column.</param>
    /// <param name="radius">Column radius.</param>
    /// <param name="height">Column height at full blast.</param>
    /// <param name="variant">Shifts its place in the cycle, so a row of vents doesn't erupt together.</param>
    public LavaPlume(Vector3 position, float radius, float height, int variant)
        : base(EnemyKind.LavaPlume, position, MathF.Max(1f, radius))
    {
        ColumnRadius = MathF.Max(1f, radius);
        MaxHeight = MathF.Max(4f, height);
        _offset = (variant % 7) / 7f;
    }

    /// <summary>The column's radius.</summary>
    public float ColumnRadius { get; }

    /// <summary>How high it blasts.</summary>
    public float MaxHeight { get; }

    /// <summary>The column's height right now (0 when quiet).</summary>
    public float Height { get; private set; }

    /// <summary>True during the warning spurts.</summary>
    public bool IsWarning { get; private set; }

    /// <inheritdoc />
    public override bool StopsShots => false;

    /// <inheritdoc />
    public override float ContactDamage => 18f;

    /// <inheritdoc />
    public override Vector4? Light => new(1f, 0.45f, 0.1f, 10f + Height);

    /// <inheritdoc />
    public override Vector3 LightOffset => new(0f, MathF.Max(1f, Height * 0.5f), 0f);

    /// <inheritdoc />
    public override bool TouchesPlayer(Vector3 player, float radius)
    {
        if (Height < 0.5f || player.Y < Position.Y - radius || player.Y > Position.Y + Height + radius)
        {
            return false;
        }

        return new Vector2(player.X - Position.X, player.Z - Position.Z).Length() <= ColumnRadius + radius;
    }

    /// <summary>The share of its cycle it's at, at a moment of the level.</summary>
    public float CycleAt(float time)
    {
        float cycle = (time / Period) + _offset;
        return cycle - MathF.Floor(cycle);
    }

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        base.Think(deltaSeconds, context);
        float cycle = CycleAt(context.Time);
        bool near = MathF.Abs(context.AheadOfPlayer(Position)) < 220f;

        float up = cycle switch
        {
            < RiseAt => 0f,
            < FullAt => (cycle - RiseAt) / (FullAt - RiseAt),
            < FallAt => 1f,
            _ => 1f - ((cycle - FallAt) / (1f - FallAt)),
        };
        Height = MaxHeight * Math.Clamp(up, 0f, 1f);
        IsWarning = cycle is >= WarnAt and < RiseAt;

        if (near && _lastCycle < RiseAt && cycle >= RiseAt)
        {
            context.Play(Sfx.LavaEruption, 0.9f);
        }

        _lastCycle = cycle;

        // Spatter: bubbles while quiet, spurts in the warning, a spray off the top in full flow.
        if (near && ((int)(Age * 60f) % 4) == 0)
        {
            Vector3 at = Height > 1f ? Position + new Vector3(0f, Height, 0f) : Position + new Vector3(0f, 0.5f, 0f);
            float size = IsWarning ? 1.2f : Height > 1f ? 1.4f : 0.5f;
            context.Effects.Spark(at, new Vector3(0f, Height > 1f ? 6f : 2f, 0f), size);
        }

        // Frames 0–2: the column, flickering; 3: the quiet vent; 4: the vent glowing before it blows.
        if (Height > 0.5f)
        {
            Frame = (int)(Age * 12f) % Frames;
            VisualScale = new Vector3(ColumnRadius, Height, ColumnRadius);
        }
        else
        {
            Frame = IsWarning && ((int)(Age * 10f) & 1) == 0 ? Frames + 1 : Frames;
            VisualScale = new Vector3(ColumnRadius);
        }
    }
}
