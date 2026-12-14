using System.Numerics;
using PolyGunner.Engine.Physics;
using PolyGunner.Game.Flight;
using PolyGunner.Game.Meshes;

namespace PolyGunner.Game.World;

/// <summary>Kinds of static scenery prop.</summary>
public enum PropKind
{
    /// <summary>Tall tower - go around it.</summary>
    Pillar,

    /// <summary>Low block on the flight path - fly over it.</summary>
    Block,

    /// <summary>Arch straddling the rail - fly through the opening.</summary>
    Arch,

    /// <summary>Thin tall pillar.</summary>
    Post,

    /// <summary>Free-standing frame sized to the screen box - fly through it.</summary>
    Gate,

    /// <summary>A tower that shoots up out of the ground and sinks back on a cycle - time your way past.</summary>
    RiseTower,

    /// <summary>A bar centred on its position, sliding back and forth along <see cref="Prop.Travel"/> - weave round it.</summary>
    CrossBar,

    /// <summary>A tumbling rock centred on its position.</summary>
    Asteroid,

    /// <summary>A big rock on the ground - fly round it.</summary>
    Boulder,

    /// <summary>A wide mound - round it or over it.</summary>
    Hill,

    /// <summary>A wide tower block with windows (lit at night).</summary>
    Skyscraper,

    /// <summary>A tunnel straddling the rail - fly through it.</summary>
    Hangar,

    /// <summary>A jungle treetop: the canopy floor under the flight box.</summary>
    Canopy,

    /// <summary>A tall tree rising through the flight box - go round its trunk, over or under its crown.</summary>
    TallTree,

    /// <summary>An enclosed station tunnel section centred on the rail: walls, roof and floor.</summary>
    Station,

    /// <summary>A station section in meltdown (red lights): the escape run.</summary>
    StationAlarm,
}

/// <summary>
/// A placed prop. Scale is applied before yaw rotation, then translation. Some props move on a fixed cycle
/// (<see cref="Period"/> &gt; 0): <see cref="At"/> gives the prop as it stands at a moment, for drawing and collision.
/// </summary>
public readonly record struct Prop(PropKind Kind, float RailDistance, Vector3 Position, float Yaw, Vector3 Scale)
{
    /// <summary>Rise towers: share of the cycle spent fully up, rising, sunk and falling.</summary>
    private const float RiseStart = 0.35f, RiseEnd = 0.45f, FallStart = 0.8f, FallEnd = 0.9f;

    /// <summary>How tall a sunk rise tower still stands, as a share of its full height.</summary>
    public const float SunkHeight = 0.04f;

    /// <summary>Cross bars: world-space offset at the far end of the slide (it swings ± this).</summary>
    public Vector3 Travel { get; init; }

    /// <summary>Seconds per cycle (rise and fall, slide, or one turn of an asteroid); 0 for a still prop.</summary>
    public float Period { get; init; }

    /// <summary>Where in its cycle it starts, 0..1.</summary>
    public float Phase { get; init; }

    /// <summary>True for a prop that moves.</summary>
    public bool IsAnimated => Period > 0f;

    /// <summary>Collision boxes in unscaled local space.</summary>
    public IReadOnlyList<Box3> Boxes => Kind switch
    {
        PropKind.Arch => TerrainMeshes.ArchBoxes,
        PropKind.Gate => TerrainMeshes.GateBoxes,
        PropKind.CrossBar => TerrainMeshes.CentredBoxes,
        PropKind.Asteroid => TerrainMeshes.AsteroidBoxes,
        PropKind.Boulder => LandmarkMeshes.BoulderBoxes,
        PropKind.Hill => LandmarkMeshes.HillBoxes,
        PropKind.Hangar => LandmarkMeshes.HangarBoxes,
        PropKind.Canopy => Round8PropMeshes.CanopyBoxes,
        PropKind.TallTree => Round8PropMeshes.TallTreeBoxes,
        PropKind.Station or PropKind.StationAlarm => Round8PropMeshes.StationBoxes,
        _ => TerrainMeshes.PillarBoxes,
    };

    /// <summary>How far along the rail the prop reaches either side of <see cref="RailDistance"/> (a rough bound).</summary>
    public float Reach => Kind switch
    {
        PropKind.Hangar or PropKind.Station or PropKind.StationAlarm => (Scale.Z * 0.5f) + 2f,
        PropKind.Canopy or PropKind.TallTree => (MathF.Max(Scale.X, Scale.Z) * 0.5f) + 2f,
        PropKind.Hill or PropKind.Boulder or PropKind.Skyscraper => (MathF.Max(Scale.X, Scale.Z) * 0.75f) + 2f,
        _ => 0f,
    };

    /// <summary>Model matrix for rendering (still props, or a moving one at time 0).</summary>
    public Matrix4x4 Model =>
        Matrix4x4.CreateScale(Scale) * Matrix4x4.CreateRotationY(Yaw) * Matrix4x4.CreateTranslation(Position);

    /// <summary>The prop as it stands at <paramref name="time"/> seconds into the level (itself if it doesn't move).</summary>
    public Prop At(float time)
    {
        if (!IsAnimated)
        {
            return this;
        }

        float cycle = Cycle(time);
        return Kind switch
        {
            PropKind.RiseTower => this with { Scale = Scale with { Y = Scale.Y * RiseHeight(cycle) } },
            PropKind.CrossBar => this with { Position = Position + (Travel * MathF.Sin(cycle * MathF.Tau)) },
            _ => this,
        };
    }

    /// <summary>Model matrix at <paramref name="time"/>: moved, risen, and (asteroids) tumbled.</summary>
    public Matrix4x4 ModelAt(float time)
    {
        Prop posed = At(time);
        if (Kind != PropKind.Asteroid || !IsAnimated)
        {
            return posed.Model;
        }

        float turn = Cycle(time) * MathF.Tau;
        Matrix4x4 tumble = Matrix4x4.CreateFromYawPitchRoll(turn, turn * (0.5f + Phase), turn * (1f - Phase));
        return Matrix4x4.CreateScale(Scale) * tumble * Matrix4x4.CreateTranslation(Position);
    }

    /// <summary>A rise tower's height as a share of its full height at a point in its cycle (0..1).</summary>
    public static float RiseHeight(float cycle)
    {
        float up = cycle switch
        {
            < RiseStart => 0f,
            < RiseEnd => Smooth((cycle - RiseStart) / (RiseEnd - RiseStart)),
            < FallStart => 1f,
            < FallEnd => 1f - Smooth((cycle - FallStart) / (FallEnd - FallStart)),
            _ => 0f,
        };
        return SunkHeight + ((1f - SunkHeight) * up);
    }

    private float Cycle(float time)
    {
        float cycle = (time / Period) + Phase;
        return cycle - MathF.Floor(cycle);
    }

    private static float Smooth(float t) => t * t * (3f - (2f * t));
}

/// <summary>
/// Static scenery laid along a rail, sorted by rail distance so visible-range and collision
/// queries are a binary search plus a short scan.
/// </summary>
public sealed class PropField
{
    private readonly Prop[] _props;

    /// <summary>Wraps an already-built prop list (sorted on construction).</summary>
    public PropField(IEnumerable<Prop> props)
    {
        _props = [.. props.OrderBy(p => p.RailDistance)];
        MaxReach = _props.Length == 0 ? 0f : _props.Max(p => p.Reach);
    }

    /// <summary>All props in rail order.</summary>
    public IReadOnlyList<Prop> Props => _props;

    /// <summary>
    /// The furthest any prop reaches along the rail from where it's filed (a long hangar), so draw and collision ranges
    /// can widen to catch it.
    /// </summary>
    public float MaxReach { get; }

    /// <summary>
    /// Props whose rail distance lies in [<paramref name="from"/>, <paramref name="to"/>].
    /// This is both the draw range (pop-in at the far end) and the collision broad phase.
    /// </summary>
    public ReadOnlySpan<Prop> Range(float from, float to)
    {
        int start = LowerBound(from);
        int end = LowerBound(to);
        while (end < _props.Length && _props[end].RailDistance <= to)
        {
            end++;
        }

        return _props.AsSpan(start, end - start);
    }

    /// <summary>
    /// Finds the deepest overlap between a sphere and props near <paramref name="railDistance"/>, with moving props
    /// where they are at <paramref name="time"/>. <paramref name="prop"/> is the prop as posed at that moment.
    /// </summary>
    public bool TryCollide(Vector3 centre, float radius, float railDistance, out CollisionHit deepest, out Prop prop, float time = 0f)
    {
        // Props can be wide (arches are ~25 units across) but are only a few units deep along the rail.
        float broadPhase = MathF.Max(20f, MaxReach);

        deepest = default;
        prop = default;
        bool found = false;

        foreach (Prop unposed in Range(railDistance - broadPhase, railDistance + broadPhase))
        {
            Prop candidate = unposed.At(time);
            foreach (Box3 box in candidate.Boxes)
            {
                if (Collision.SphereVsYawedBox(centre, radius, box, candidate.Scale, candidate.Yaw, candidate.Position, out CollisionHit hit) &&
                    (!found || hit.Penetration > deepest.Penetration))
                {
                    deepest = hit;
                    prop = candidate;
                    found = true;
                }
            }
        }

        return found;
    }

    /// <summary>
    /// Deterministically lays out the M1 test course: towers either side, the odd tower or low block
    /// near the flight line to dodge, and arches to thread every so often.
    /// </summary>
    /// <param name="rail">Rail to decorate.</param>
    /// <param name="seed">Layout seed.</param>
    public static PropField GenerateTestCourse(RailPath rail, int seed = 1) => new(Scatter(rail, seed));

    /// <summary>
    /// Procedural scenery along a rail: a row every 14 units (divided by <paramref name="density"/>) with towers well off
    /// to the sides, every fifth row something on the flight line (a tall tower or a low block), and every
    /// seventeenth row an arch to thread. <paramref name="kinds"/> limits which of Pillar, Block and Arch are used;
    /// the rhythm stays the same when a kind is left out. With the defaults this is exactly the M1 test course.
    /// </summary>
    public static List<Prop> Scatter(RailPath rail, int seed = 1, float density = 1f, IReadOnlyCollection<PropKind>? kinds = null,
        float from = 0f, float to = float.MaxValue)
    {
        const float startDistance = 160f;
        const float baseSpacing = 14f;
        const int archEvery = 17;
        const int obstacleEvery = 5;

        bool pillars = kinds?.Contains(PropKind.Pillar) ?? true;
        bool blocks = kinds?.Contains(PropKind.Block) ?? true;
        bool arches = kinds?.Contains(PropKind.Arch) ?? true;
        float spacing = baseSpacing / Math.Clamp(density, 0.1f, 10f);
        float end = MathF.Min(to, rail.Length - 100f);

        var props = new List<Prop>();
        int step = 0;

        for (float d = MathF.Max(startDistance, from); d < end; d += spacing, step++)
        {
            RailFrame frame = rail.Evaluate(d);
            float yaw = YawFacing(frame);
            Vector3 ground = new(frame.Position.X, 0f, frame.Position.Z);
            float railHeight = frame.Position.Y;

            if (step % archEvery == 0)
            {
                if (arches)
                {
                    // Opening sits a few units above the rail so cruising height threads it.
                    float scale = (railHeight + 3.5f) / TerrainMeshes.ArchOpeningHeight;
                    props.Add(new Prop(PropKind.Arch, d, ground, yaw, new Vector3(scale)));
                }

                continue;
            }

            // Scenery towers well off to the sides.
            int towers = 1 + (int)(Hash.Unit(step, seed, 0) * 2f);
            for (int i = 0; i < towers && pillars; i++)
            {
                float side = Hash.Unit(step, seed, 10 + i) < 0.5f ? -1f : 1f;
                float lateral = side * (13f + (Hash.Unit(step, seed, 20 + i) * 35f));
                float width = 2.5f + (Hash.Unit(step, seed, 30 + i) * 4f);
                float height = 8f + (Hash.Unit(step, seed, 40 + i) * 26f);
                props.Add(new Prop(PropKind.Pillar, d, ground + (frame.Right * lateral), yaw, new Vector3(width, height, width)));
            }

            // Every so often, something in the way.
            if (step % obstacleEvery == obstacleEvery - 1)
            {
                float lateral = (Hash.Unit(step, seed, 50) - 0.5f) * 14f;
                Vector3 position = ground + (frame.Right * lateral);

                if (Hash.Unit(step, seed, 51) < 0.6f)
                {
                    // Tall tower: sidestep it.
                    if (pillars)
                    {
                        props.Add(new Prop(PropKind.Pillar, d, position, yaw, new Vector3(3.5f, 34f, 3.5f)));
                    }
                }
                else if (blocks)
                {
                    // Low wide block: its top sits below cruising height, so diving hits it.
                    float height = railHeight - 2.2f;
                    props.Add(new Prop(PropKind.Block, d, position, yaw, new Vector3(9f, height, 6f)));
                }
            }
        }

        return props;
    }

    /// <summary>Yaw that turns local +X to the frame's right (so props square up to the rail).</summary>
    public static float YawFacing(RailFrame frame) => MathF.Atan2(-frame.Right.Z, frame.Right.X);

    private int LowerBound(float distance)
    {
        int low = 0, high = _props.Length;
        while (low < high)
        {
            int mid = (low + high) >> 1;
            if (_props[mid].RailDistance < distance)
            {
                low = mid + 1;
            }
            else
            {
                high = mid;
            }
        }

        return low;
    }
}

/// <summary>Cheap deterministic hashing for procedural layout.</summary>
internal static class Hash
{
    /// <summary>Mixes integers into a well-distributed 32-bit value.</summary>
    public static uint Mix(int a, int b, int c)
    {
        uint h = unchecked(((uint)a * 0x9E3779B1u) ^ ((uint)b * 0x85EBCA77u) ^ ((uint)c * 0xC2B2AE3Du));
        h ^= h >> 15;
        h = unchecked(h * 0x2C1B3C6Du);
        h ^= h >> 12;
        h = unchecked(h * 0x297A2D39u);
        h ^= h >> 15;
        return h;
    }

    /// <summary>Deterministic value in [0, 1).</summary>
    public static float Unit(int a, int b, int c) => (Mix(a, b, c) >> 8) / 16777216f;
}
