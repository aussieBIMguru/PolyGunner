using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Data;
using PolyGunner.Game.World;

namespace PolyGunner.Game.Meshes;

/// <summary>A ground patch ready to draw: the mesh, an optional second frame (water shimmer), and its snap step.</summary>
/// <param name="Mesh">The patch, centred on the origin, on y = 0.</param>
/// <param name="Shimmer">A second frame to swap with <paramref name="Mesh"/> for animated patterns, or null.</param>
/// <param name="Snap">Draw the patch at a position snapped to this many world units, so the pattern stays fixed to the world.</param>
/// <param name="HalfExtent">How far the patch reaches from its centre.</param>
public sealed record GroundPatch(MeshData Mesh, MeshData? Shimmer, float Snap, float HalfExtent)
{
    /// <summary>Ground guaranteed ahead of the camera wherever it is within a snap step.</summary>
    public float Reach => HalfExtent - Snap;
}

/// <summary>
/// Ground patterns for planet levels. Every pattern repeats every few tiles; the patch is drawn under the camera
/// snapped to that repeat, so the ground stays put in the world while the patch follows along.
/// </summary>
public static class GroundMeshes
{
    /// <summary>Smallest tile size allowed (smaller would need far too many tiles to reach the horizon).</summary>
    public const float MinTileSize = 8f;

    /// <summary>Default ground reach beyond the camera, past the default pop-in distance.</summary>
    public const float DefaultReach = 200f;

    /// <summary>Builds the patch for <paramref name="ground"/>, reaching at least <paramref name="reach"/> from the camera.</summary>
    public static GroundPatch Build(GroundData ground, float reach = DefaultReach)
    {
        float tile = Math.Clamp(ground.PatternScale, MinTileSize, 200f);
        Vector4[] colours = Colours(ground.Colours);
        int period = Period(ground.Pattern);
        int seed = ground.Seed;

        // Half the patch: the reach plus one snap step, rounded up to whole tiles.
        int half = (int)MathF.Ceiling((reach + (period * tile)) / tile);

        MeshData mesh = BuildFrame(ground.Pattern, colours, tile, seed, half, frame: 0);
        MeshData? shimmer = ground.Pattern == GroundPattern.Water ? BuildFrame(ground.Pattern, colours, tile, seed, half, frame: 1) : null;
        return new GroundPatch(mesh, shimmer, period * tile, half * tile);
    }

    /// <summary>How many tiles before a pattern repeats.</summary>
    public static int Period(GroundPattern pattern) => pattern switch
    {
        GroundPattern.Flat => 1,
        GroundPattern.Grid => 1,
        GroundPattern.Checker => 2,
        GroundPattern.Stripes => 2,
        GroundPattern.Rows => 4,
        GroundPattern.Water => 4,
        _ => 8,
    };

    /// <summary>The 2–4 lit colours of a scheme (magenta for anything unreadable, so mistakes show).</summary>
    public static Vector4[] Colours(IReadOnlyList<string> hexes)
    {
        if (hexes.Count == 0)
        {
            return [HexColour.Lit(null), HexColour.Lit(null)];
        }

        Vector4[] colours = [.. hexes.Take(4).Select(h => HexColour.Lit(h))];
        return colours.Length == 1 ? [colours[0], colours[0]] : colours;
    }

    private static MeshData BuildFrame(GroundPattern pattern, Vector4[] colours, float tile, int seed, int half, int frame)
    {
        var b = new MeshBuilder();
        int period = Period(pattern);

        for (int j = -half; j < half; j++)
        {
            for (int i = -half; i < half; i++)
            {
                // Pattern indices wrap at the period, so the patch can be drawn at any multiple of it.
                int pi = Mod(i, period), pj = Mod(j, period);
                float x0 = i * tile, z0 = j * tile;
                Vector4 colour = TileColour(pattern, colours, pi, pj, seed, frame);
                Quad(b, x0, z0, x0 + tile, z0 + tile, 0f, colour);
                AddDetail(b, pattern, colours, pi, pj, x0, z0, tile, seed);
            }
        }

        return b.Build();
    }

    private static Vector4 TileColour(GroundPattern pattern, Vector4[] c, int i, int j, int seed, int frame)
    {
        switch (pattern)
        {
            case GroundPattern.Checker:
                return ((i + j) & 1) == 0 ? c[0] : c[1];

            case GroundPattern.Stripes:
                return (j & 1) == 0 ? c[0] : c[1];

            case GroundPattern.Rows:
            {
                int[] sequence = [0, 1, 2, 1];
                return c[sequence[j % 4] % c.Length];
            }

            case GroundPattern.Water:
            {
                int[] sequence = [0, 1, 0, 2];
                return c[sequence[(j + frame) % 4] % c.Length];
            }

            case GroundPattern.Patchwork:
            {
                // Field squares: a colour from the scheme, nudged lighter or darker.
                Vector4 baseColour = c[(int)(Noise.Hash(i, j, 0, seed) % (uint)c.Length)];
                float shade = 0.88f + (0.24f * Noise.Unit(i, j, 1, seed));
                return new Vector4(baseColour.X * shade, baseColour.Y * shade, baseColour.Z * shade, 1f);
            }

            case GroundPattern.Plates:
                return c[(int)(Noise.Hash(i, j, 2, seed) % (uint)Math.Min(2, c.Length))];

            case GroundPattern.Cracks:
            case GroundPattern.Grid:
            case GroundPattern.Flat:
            default:
                return c[0];
        }
    }

    /// <summary>Lines and veins drawn just above the tiles.</summary>
    private static void AddDetail(MeshBuilder b, GroundPattern pattern, Vector4[] c, int i, int j, float x0, float z0, float tile, int seed)
    {
        const float lift = 0.04f;
        switch (pattern)
        {
            case GroundPattern.Grid:
            {
                float w = tile * 0.06f;
                Vector4 line = c[1];
                Quad(b, x0, z0, x0 + tile, z0 + w, lift, line);
                Quad(b, x0, z0 + w, x0 + w, z0 + tile, lift, line);
                break;
            }

            case GroundPattern.Plates:
            {
                // Seams between the panels, darker than either plate colour (or the scheme's third colour).
                float w = tile * 0.04f;
                Vector4 seam = c.Length >= 3 ? c[2] : new Vector4(c[0].X * 0.6f, c[0].Y * 0.6f, c[0].Z * 0.6f, 1f);
                Quad(b, x0, z0, x0 + tile, z0 + w, lift, seam);
                Quad(b, x0, z0 + w, x0 + w, z0 + tile, lift, seam);
                if (Noise.Unit(i, j, 3, seed) < 0.3f)
                {
                    // A rivet plate in the corner.
                    float r = tile * 0.12f;
                    Quad(b, x0 + (tile * 0.75f), z0 + (tile * 0.75f), x0 + (tile * 0.75f) + r, z0 + (tile * 0.75f) + r, lift, seam);
                }

                break;
            }

            case GroundPattern.Cracks:
            {
                if (Noise.Unit(i, j, 4, seed) > 0.55f)
                {
                    break;
                }

                // A glowing vein zig-zagging across the tile.
                Vector4 lit = c[^1];
                var vein = new Vector4(lit.X, lit.Y, lit.Z, 0f);
                float w = tile * 0.05f;
                float z = z0 + (tile * (0.2f + (0.6f * Noise.Unit(i, j, 5, seed))));
                const int steps = 4;
                for (int s = 0; s < steps; s++)
                {
                    float xa = x0 + (tile * s / steps);
                    float xb = x0 + (tile * (s + 1) / steps);
                    float zNext = Math.Clamp(z + ((Noise.Unit(i, j, 10 + s, seed) - 0.5f) * tile * 0.4f), z0 + w, z0 + tile - w);
                    Quad(b, xa, MathF.Min(z, zNext) - w, xb, MathF.Max(z, zNext) + w, lift, vein);
                    z = zNext;
                }

                break;
            }
        }
    }

    private static void Quad(MeshBuilder b, float x0, float z0, float x1, float z1, float y, Vector4 colour) =>
        b.AddQuadFacing(
            new Vector3(x0, y, z0),
            new Vector3(x1, y, z0),
            new Vector3(x1, y, z1),
            new Vector3(x0, y, z1),
            colour,
            Vector3.UnitY);

    private static int Mod(int value, int period) => ((value % period) + period) % period;
}
