using System.Numerics;
using PolyGunner.Engine.Physics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;
using PolyGunner.Game.World;

namespace PolyGunner.Game.Enemies;

/// <summary>
/// A capital ship hanging in space beside the flight path, built from a seed: a hull of some length, width and
/// colour scheme with blinking running lights, and on the side facing the player a row of lit windows, gun turrets
/// and a missile launcher. The hull itself is armoured (shots bounce off and the player bumps off it like scenery);
/// the turrets and launcher can be shot off one by one, and shooting out every window takes the ship down: it
/// sinks away trailing smoke, its guns dead.
/// </summary>
public sealed class CapitalShip : Enemy
{
    /// <summary>Hull mesh variants.</summary>
    public const int Variants = 3;

    private readonly Box3[] _solids = new Box3[1];
    private readonly List<Enemy> _parts = [];
    private readonly List<Window> _windows = [];
    private readonly int _seed;
    private readonly float _blinkPhase;
    private bool _built;

    /// <summary>Creates a capital ship centred at <paramref name="position"/>, its build chosen by <paramref name="seed"/>.</summary>
    public CapitalShip(Vector3 position, int seed)
        : base(EnemyKind.CapitalShip, position, health: 99, radius: 0f)
    {
        _seed = seed;
        Variant = (int)(Hash.Unit(seed, 1, 0) * Variants) % Variants;
        Size = new Vector3(
            10f + (Hash.Unit(seed, 2, 0) * 6f),
            6f + (Hash.Unit(seed, 3, 0) * 4f),
            50f + (Hash.Unit(seed, 4, 0) * 30f));
        VisualScale = Size;
        _blinkPhase = Hash.Unit(seed, 5, 0);
    }

    /// <summary>Which hull shape it uses.</summary>
    public int Variant { get; }

    /// <summary>Hull size in rail space (width, height, length).</summary>
    public Vector3 Size { get; }

    /// <summary>The guns and windows bolted to it.</summary>
    public IReadOnlyList<Enemy> Parts => _parts;

    /// <summary>Windows still lit.</summary>
    public int WindowsLeft => _windows.Count(w => w.IsActive);

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override bool AlignsWithRail => true;

    /// <inheritdoc />
    public override float ExplosionSize => 4f;

    /// <inheritdoc />
    public override float DespawnDistance => (Size.Z * 0.5f) + 30f;

    /// <inheritdoc />
    public override IReadOnlyList<Box3> Solids
    {
        get
        {
            Vector3 half = Size * 0.5f;
            _solids[0] = new Box3(Position - half, Position + half);
            return _solids;
        }
    }

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        if (!_built)
        {
            Build(context);
        }

        Velocity = new Vector3(0f, MathF.Sin(Age * 0.4f) * 0.25f, 0f);
        bool blink = ((Age * 1.3f) + _blinkPhase) % 1f < 0.18f;
        Frame = (Variant * 2) + (blink ? 1 : 0);

        // Every window shot out: the ship is finished.
        if (_windows.Count > 0 && _windows.All(w => !w.IsActive) && _windows.Any(w => w.IsDestroyed))
        {
            Sink(context);
        }
    }

    /// <inheritdoc />
    public override void OnDestroyed(EnemyContext context) => context.Play(Sfx.BossExplosion, 0.7f, 1.2f);

    /// <summary>
    /// The hull lives on as a sinking, smoking wreck and the guns ride it down, switched off. They're moved over
    /// before the hull goes, so they never see their mount vanish (which would take them out of play).
    /// </summary>
    private void Sink(EnemyContext context)
    {
        var wreck = new Wreckage(EnemyKind.CapitalShip, Position, new Vector3(0f, -1f, 0f), Variant * 2, Size,
            sinkRate: 2.5f, lifetime: 7f, spin: new Vector3(0f, 0.03f, (Position.X >= 0f ? 1f : -1f) * 0.08f));
        context.Spawn(wreck);
        foreach (Enemy part in _parts.Where(p => p.IsActive))
        {
            part.Disable();
            part.AttachTo(wreck, part.Mount);
        }

        Destroy(_windows.Where(w => w.IsDestroyed).Any(w => w.LastHitByPlayer));
    }

    /// <summary>Bolts on the windows and guns, on the face that looks at the flight path.</summary>
    private void Build(EnemyContext context)
    {
        _built = true;
        Vector3 half = Size * 0.5f;

        // Beside the path, the parts go on the side facing it; above or below, on the bottom or top.
        bool sideways = MathF.Abs(Position.X) >= MathF.Abs(Position.Y - context.PlayerPosition.Y);
        Vector3 faceNormal = sideways
            ? new Vector3(Position.X > 0f ? -1f : 1f, 0f, 0f)
            : new Vector3(0f, Position.Y > context.PlayerPosition.Y ? -1f : 1f, 0f);

        Vector3 Surface(float along, float across, float standOff)
        {
            Vector3 onFace = faceNormal * ((sideways ? half.X : half.Y) + standOff);
            Vector3 acrossAxis = sideways ? Vector3.UnitY * across * half.Y : Vector3.UnitX * across * half.X;
            return onFace + acrossAxis + new Vector3(0f, 0f, along * half.Z);
        }

        int windows = 3 + (int)(Hash.Unit(_seed, 10, 0) * 3f);
        int turrets = 2 + (int)(Hash.Unit(_seed, 11, 0) * 2f);
        bool launcher = Size.Z > 60f || Hash.Unit(_seed, 12, 0) < 0.5f;

        int slots = windows + turrets + (launcher ? 1 : 0);
        var order = new List<int>();
        for (int i = 0; i < slots; i++)
        {
            order.Add(i);
        }

        // Shuffle which slot gets which part, from the seed.
        order = [.. order.OrderBy(i => Hash.Unit(_seed, 20 + i, 0))];
        for (int i = 0; i < slots; i++)
        {
            int slot = order[i];
            float along = -0.8f + (1.6f * (slot + 0.5f) / slots);
            Enemy part;
            if (i < windows)
            {
                var window = new Window(Vector3.Zero, Hash.Unit(_seed, 30 + i, 0));
                part = window;
                _windows.Add(window);
                part.AttachTo(this, Surface(along, -0.1f + (Hash.Unit(_seed, 40 + i, 0) * 0.3f), 0.1f));
            }
            else if (i < windows + turrets)
            {
                part = Turret.Mounted(Vector3.Zero, firstShotDelay: 1f + (i * 0.5f));
                part.AttachTo(this, Surface(along, 0.55f, 1f));
            }
            else
            {
                part = MissileLauncher.Mounted(Vector3.Zero, firstLaunchDelay: 2.5f);
                part.AttachTo(this, Surface(along, 0.5f, 1.1f));
            }

            _parts.Add(part);
            context.Spawn(part);
        }
    }
}

/// <summary>A capital ship's lit window. Two hits put it out; put them all out and the ship goes down.</summary>
public sealed class Window : Enemy
{
    private readonly float _phase;

    /// <summary>Creates a window that blinks with its own <paramref name="phase"/>.</summary>
    public Window(Vector3 position, float phase)
        : base(EnemyKind.Window, position, health: 2, radius: 1.1f)
    {
        _phase = phase;
    }

    /// <inheritdoc />
    public override float ExplosionSize => 1.2f;

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => (PickupKind.SmallShield, 0.3f);

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context) =>
        Frame = ((Age * 1.7f) + _phase) % 1f < 0.75f ? 0 : 1;

    /// <inheritdoc />
    protected override void OnDisabled() => Frame = 2;
}
