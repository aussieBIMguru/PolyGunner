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
}

/// <summary>A placed prop. Scale is applied before yaw rotation, then translation.</summary>
public readonly record struct Prop(PropKind Kind, float RailDistance, Vector3 Position, float Yaw, Vector3 Scale)
{
    /// <summary>Collision boxes in unscaled local space.</summary>
    public IReadOnlyList<Box3> Boxes => Kind switch
    {
        PropKind.Arch => TerrainMeshes.ArchBoxes,
        PropKind.Gate => TerrainMeshes.GateBoxes,
        _ => TerrainMeshes.PillarBoxes,
    };

    /// <summary>Model matrix for rendering.</summary>
    public Matrix4x4 Model =>
        Matrix4x4.CreateScale(Scale) * Matrix4x4.CreateRotationY(Yaw) * Matrix4x4.CreateTranslation(Position);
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
    }

    /// <summary>All props in rail order.</summary>
    public IReadOnlyList<Prop> Props => _props;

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
    /// Finds the deepest overlap between a sphere and props near <paramref name="railDistance"/>.
    /// </summary>
    public bool TryCollide(Vector3 centre, float radius, float railDistance, out CollisionHit deepest, out Prop prop)
    {
        // Props can be wide (arches are ~25 units across) but are only a few units deep along the rail.
        const float BroadPhase = 20f;

        deepest = default;
        prop = default;
        bool found = false;

        foreach (Prop candidate in Range(railDistance - BroadPhase, railDistance + BroadPhase))
        {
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
    public static List<Prop> Scatter(RailPath rail, int seed = 1, float density = 1f, IReadOnlyCollection<PropKind>? kinds = null)
    {
        const float startDistance = 160f;
        const float baseSpacing = 14f;
        const int archEvery = 17;
        const int obstacleEvery = 5;

        bool pillars = kinds?.Contains(PropKind.Pillar) ?? true;
        bool blocks = kinds?.Contains(PropKind.Block) ?? true;
        bool arches = kinds?.Contains(PropKind.Arch) ?? true;
        float spacing = baseSpacing / Math.Clamp(density, 0.1f, 10f);

        var props = new List<Prop>();
        int step = 0;

        for (float d = startDistance; d < rail.Length - 100f; d += spacing, step++)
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
