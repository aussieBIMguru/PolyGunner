using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Data;
using PolyGunner.Game.World;

namespace PolyGunner.Game.Meshes;

/// <summary>
/// Galaxy-map bodies other than planets, flat-shaded and low-poly: asteroid belts, armadas of capital ships and
/// dithered nebula clouds. Each is built around its own origin; the map places and animates it.
/// </summary>
public static class GalaxyMeshes
{
    /// <summary>An asteroid belt's rocks (Ring and Arc around the origin in XZ; Line along X).</summary>
    public static MeshData Belt(AsteroidBeltBody belt)
    {
        Vector3 colour = HexColour.ParseOrMagenta(belt.Colour);
        var b = new MeshBuilder();
        int count = Math.Clamp(belt.RockCount, 1, 400);
        float sizeMin = MathF.Max(0.05f, MathF.Min(belt.RockSizeMin, belt.RockSizeMax));
        float sizeMax = MathF.Max(sizeMin, belt.RockSizeMax);
        for (int i = 0; i < count; i++)
        {
            float u = Noise.Unit(i, 1, 0, belt.Seed), v = Noise.Unit(i, 2, 0, belt.Seed), w = Noise.Unit(i, 3, 0, belt.Seed);
            float across = (v - 0.5f) * belt.Width;
            float up = (w - 0.5f) * belt.Thickness;
            Vector3 centre = belt.Shape switch
            {
                BeltShape.Line => new Vector3((u - 0.5f) * belt.Radius * 2f, up, across),
                BeltShape.Arc => Around((u * 0.55f) - 0.275f, belt.Radius + across, up),
                _ => Around(u, belt.Radius + across, up),
            };

            float size = sizeMin + ((sizeMax - sizeMin) * Noise.Unit(i, 4, 0, belt.Seed));
            float shade = 0.7f + (0.3f * Noise.Unit(i, 5, 0, belt.Seed));
            AddRock(b, centre, size, new Vector4(colour * shade, 1f), i + belt.Seed);
        }

        return b.Build();

        static Vector3 Around(float turns, float radius, float y)
        {
            float a = turns * MathF.Tau;
            return new Vector3(MathF.Cos(a) * radius, y, MathF.Sin(a) * radius);
        }
    }

    /// <summary>A fleet of capital ships in formation, facing -Z.</summary>
    public static MeshData Armada(ArmadaBody armada)
    {
        Vector3 hull = HexColour.ParseOrMagenta(armada.HullColour);
        var b = new MeshBuilder();
        int count = Math.Clamp(armada.ShipCount, 1, 30);
        float spread = MathF.Max(0.5f, armada.Spread);
        for (int i = 0; i < count; i++)
        {
            Vector3 at = armada.Formation switch
            {
                ArmadaFormation.Line => new Vector3((i - ((count - 1) * 0.5f)) * spread, 0f, 0f),
                ArmadaFormation.Cluster => new Vector3(
                    (Noise.Unit(i, 1, 7, 3) - 0.5f) * spread * 2.5f,
                    (Noise.Unit(i, 2, 7, 3) - 0.5f) * spread,
                    (Noise.Unit(i, 3, 7, 3) - 0.5f) * spread * 2.5f),
                _ => Wedge(i, spread),
            };
            float scale = i == 0 ? 1.4f : 1f;
            AddCapitalShip(b, at, scale, hull);
        }

        return b.Build();

        static Vector3 Wedge(int i, float spread)
        {
            if (i == 0)
            {
                return Vector3.Zero;
            }

            int rank = (i + 1) / 2;
            float side = (i % 2 == 1) ? -1f : 1f;
            return new Vector3(side * rank * spread, 0f, rank * spread * 0.9f);
        }
    }

    /// <summary>
    /// A nebula: puffs of three crossed, dithered quads (so it reads from any angle and keeps the retro look),
    /// coloured between A and B. The dither keeps cells by a 4×4 Bayer threshold against density and falloff.
    /// </summary>
    public static MeshData Nebula(NebulaBody nebula)
    {
        Vector3 a = HexColour.ParseOrMagenta(nebula.ColourA);
        Vector3 c = HexColour.ParseOrMagenta(nebula.ColourB);
        Vector3 half = nebula.Size.ToVector3() * 0.5f;
        var b = new MeshBuilder();
        int puffs = Math.Clamp(nebula.PuffCount, 1, 80);
        float density = Math.Clamp(nebula.Density, 0.05f, 1f);
        for (int i = 0; i < puffs; i++)
        {
            var centre = new Vector3(
                (Noise.Unit(i, 1, 0, nebula.Seed) - 0.5f) * 2f * half.X,
                (Noise.Unit(i, 2, 0, nebula.Seed) - 0.5f) * 2f * half.Y,
                (Noise.Unit(i, 3, 0, nebula.Seed) - 0.5f) * 2f * half.Z);
            float radius = MathF.Max(1f, MathF.Min(half.X, MathF.Min(half.Y * 2f, half.Z)) * (0.35f + (0.4f * Noise.Unit(i, 4, 0, nebula.Seed))));
            Vector3 tint = Vector3.Lerp(a, c, Noise.Unit(i, 5, 0, nebula.Seed));

            // Glow (alpha 0 = full-bright) so the cloud reads as light, not a solid.
            var colour = new Vector4(tint, 0f);
            DitheredDisc(b, centre, Vector3.UnitX, Vector3.UnitY, radius, colour, density, i);
            DitheredDisc(b, centre, Vector3.UnitX, Vector3.UnitZ, radius, colour, density, i + 101);
            DitheredDisc(b, centre, Vector3.UnitZ, Vector3.UnitY, radius, colour, density, i + 202);
        }

        return b.Build();
    }

    /// <summary>The approximate size of a body, for fitting the camera and placing node icons.</summary>
    public static float Extent(BodyData body) => body switch
    {
        PlanetBody p => MathF.Max(1f, p.Planet.Radius) * (p.Planet.Rings is { } r ? MathF.Max(1f, r.Outer) : 1f),
        AsteroidBeltBody belt => belt.Shape == BeltShape.Line ? belt.Radius : belt.Radius + (belt.Width * 0.5f),
        ArmadaBody armada => MathF.Max(3f, armada.Spread * MathF.Sqrt(Math.Max(1, armada.ShipCount))),
        NebulaBody nebula => nebula.Size.ToVector3().Length() * 0.5f,
        _ => 3f,
    };

    private static void AddRock(MeshBuilder b, Vector3 centre, float size, Vector4 colour, int seed)
    {
        // A squashed octahedron with jittered tips: chunky and faceted.
        Vector3 J(Vector3 d, int k) => centre + (d * size * (0.7f + (0.6f * Noise.Unit(seed, k, 9, 11))));
        Vector3 px = J(Vector3.UnitX, 1), nx = J(-Vector3.UnitX, 2), py = J(Vector3.UnitY * 0.8f, 3), ny = J(-Vector3.UnitY * 0.8f, 4);
        Vector3 pz = J(Vector3.UnitZ, 5), nz = J(-Vector3.UnitZ, 6);
        void T(Vector3 p, Vector3 q, Vector3 r) => b.AddTriangleFacing(p, q, r, colour, ((p + q + r) / 3f) - centre);
        T(py, px, pz); T(py, pz, nx); T(py, nx, nz); T(py, nz, px);
        T(ny, pz, px); T(ny, nx, pz); T(ny, nz, nx); T(ny, px, nz);
    }

    private static void AddCapitalShip(MeshBuilder b, Vector3 at, float scale, Vector3 hullColour)
    {
        var hull = new Vector4(hullColour, 1f);
        var dark = new Vector4(hullColour * 0.55f, 1f);
        var lights = new Vector4(1f, 0.35f, 0.25f, 0f);
        Vector3 S(float x, float y, float z) => at + (new Vector3(x, y, z) * scale);

        // A long wedge hull: a pointed prow, a flat deck, a bridge tower and an engine block with a glow.
        Vector3 prow = S(0f, 0f, -2.6f);
        Vector3 deckL = S(-0.7f, 0.3f, 0.6f), deckR = S(0.7f, 0.3f, 0.6f);
        Vector3 keelL = S(-0.5f, -0.4f, 0.6f), keelR = S(0.5f, -0.4f, 0.6f);
        Vector3 centre = S(0f, 0f, -0.3f);
        void T(Vector3 p, Vector3 q, Vector3 r, Vector4 colour) => b.AddTriangleFacing(p, q, r, colour, ((p + q + r) / 3f) - centre);
        T(prow, deckL, deckR, hull);
        T(prow, keelL, deckL, dark);
        T(prow, deckR, keelR, dark);
        T(prow, keelR, keelL, dark);
        b.AddQuadFacing(deckL, keelL, keelR, deckR, dark, Vector3.UnitZ);

        b.AddBox(S(-0.6f, -0.35f, 0.6f), S(0.6f, 0.25f, 1.3f), dark, hull);
        b.AddBox(S(-0.45f, -0.25f, 1.3f), S(0.45f, 0.15f, 1.38f), lights);
        b.AddBox(S(-0.18f, 0.25f, -0.1f), S(0.18f, 0.75f, 0.45f), hull, dark);
    }

    private static readonly int[] _bayer = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];

    private static void DitheredDisc(MeshBuilder b, Vector3 centre, Vector3 u, Vector3 v, float radius, Vector4 colour, float density, int seed)
    {
        const int cells = 8;
        float cell = radius * 2f / cells;
        Vector3 normal = Vector3.Cross(u, v);
        for (int y = 0; y < cells; y++)
        {
            for (int x = 0; x < cells; x++)
            {
                float cx = ((x + 0.5f) / cells * 2f) - 1f, cy = ((y + 0.5f) / cells * 2f) - 1f;
                float falloff = 1f - MathF.Sqrt((cx * cx) + (cy * cy));
                if (falloff <= 0f)
                {
                    continue;
                }

                float threshold = (_bayer[((y + seed) & 3) * 4 + ((x + seed) & 3)] + 0.5f) / 16f;
                if (falloff * density * 1.6f < threshold)
                {
                    continue;
                }

                Vector3 p = centre + (u * ((x * cell) - radius)) + (v * ((y * cell) - radius));
                Vector3 q = p + (u * cell), r = q + (v * cell), s = p + (v * cell);
                b.AddQuadFacing(p, q, r, s, colour, normal);
                b.AddQuadFacing(p, s, r, q, colour, -normal);
            }
        }
    }
}
