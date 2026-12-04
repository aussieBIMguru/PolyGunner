using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Data;
using PolyGunner.Game.World;

namespace PolyGunner.Game.Meshes;

/// <summary>
/// Low-poly planets from <see cref="PlanetParams"/>: an icosphere with one colour per face picked by the surface
/// pattern, plus rings, an atmosphere rim and moons. Used by level backdrops and the galaxy map.
/// </summary>
public static class PlanetMeshes
{
    /// <summary>The planet body, radius 1 (scale by <see cref="PlanetParams.Radius"/> or the backdrop size).</summary>
    public static MeshData Body(PlanetParams planet)
    {
        Vector3 primary = HexColour.ParseOrMagenta(planet.Primary);
        Vector3 secondary = HexColour.ParseOrMagenta(planet.Secondary);
        Vector3 tertiary = HexColour.ParseOrMagenta(planet.Tertiary);
        int seed = planet.PatternSeed;

        var b = new MeshBuilder();
        foreach ((Vector3 a, Vector3 c, Vector3 d) in Icosphere(Math.Clamp(planet.Detail, 1, 3)))
        {
            Vector3 n = Vector3.Normalize(a + c + d);
            Vector4 colour = FaceColour(planet.Pattern, n, primary, secondary, tertiary, seed);
            b.AddTriangleFacing(a, c, d, colour, n);
        }

        return b.Build();
    }

    /// <summary>The ring system in the XZ plane, radius in planet radii, banded. Null if the planet has none.</summary>
    public static MeshData? Rings(PlanetParams planet)
    {
        if (planet.Rings is not { } rings)
        {
            return null;
        }

        Vector3 colour = HexColour.ParseOrMagenta(rings.Colour);
        var b = new MeshBuilder();
        int bands = Math.Clamp(rings.Bands, 1, 8);
        const int segments = 28;
        for (int band = 0; band < bands; band++)
        {
            float r0 = rings.Inner + ((rings.Outer - rings.Inner) * band / bands);
            float r1 = rings.Inner + ((rings.Outer - rings.Inner) * (band + 1) / bands) - ((rings.Outer - rings.Inner) * 0.03f);
            float shade = 0.75f + (0.25f * Noise.Unit(band, 0, 0, planet.PatternSeed));
            var c = new Vector4(colour * shade, 1f);
            for (int s = 0; s < segments; s++)
            {
                float a0 = s * MathF.Tau / segments, a1 = (s + 1) * MathF.Tau / segments;
                var d0 = new Vector3(MathF.Cos(a0), 0f, MathF.Sin(a0));
                var d1 = new Vector3(MathF.Cos(a1), 0f, MathF.Sin(a1));

                // Both faces, so the rings show from above and below.
                b.AddQuadFacing(d0 * r0, d0 * r1, d1 * r1, d1 * r0, c, Vector3.UnitY);
                b.AddQuadFacing(d0 * r0, d1 * r0, d1 * r1, d0 * r1, c, -Vector3.UnitY);
            }
        }

        return b.Build();
    }

    /// <summary>A glowing rim just outside the body, facing +Z (turn it to face the camera). Null with no atmosphere.</summary>
    public static MeshData? Atmosphere(PlanetParams planet)
    {
        if (!HexColour.TryParse(planet.Atmosphere, out Vector3 glow))
        {
            return null;
        }

        var b = new MeshBuilder();
        const int segments = 24;
        for (int s = 0; s < segments; s++)
        {
            float a0 = s * MathF.Tau / segments, a1 = (s + 1) * MathF.Tau / segments;
            var d0 = new Vector3(MathF.Cos(a0), MathF.Sin(a0), 0f);
            var d1 = new Vector3(MathF.Cos(a1), MathF.Sin(a1), 0f);
            b.AddQuadFacing(d0 * 0.98f, d0 * 1.1f, d1 * 1.1f, d1 * 0.98f, new Vector4(glow, 0f), Vector3.UnitZ);
        }

        return b.Build();
    }

    /// <summary>A small moon: a detail-1 icosphere in one colour, radius 1.</summary>
    public static MeshData Moon(MoonData moon)
    {
        Vector4 colour = HexColour.Lit(moon.Colour);
        var b = new MeshBuilder();
        foreach ((Vector3 a, Vector3 c, Vector3 d) in Icosphere(1))
        {
            b.AddTriangleFacing(a, c, d, colour, Vector3.Normalize(a + c + d));
        }

        return b.Build();
    }

    /// <summary>The planet's orientation at <paramref name="time"/>: axial tilt, then spin.</summary>
    public static Matrix4x4 Spin(PlanetParams planet, float time) =>
        Matrix4x4.CreateRotationY(planet.SpinSpeed * time * MathF.PI / 180f) *
        Matrix4x4.CreateRotationZ(planet.AxialTilt * MathF.PI / 180f);

    /// <summary>The tilt applied to the rings (relative to the planet's tilt).</summary>
    public static Matrix4x4 RingTilt(PlanetParams planet) =>
        Matrix4x4.CreateRotationX((planet.Rings?.Tilt ?? 0f) * MathF.PI / 180f) *
        Matrix4x4.CreateRotationZ(planet.AxialTilt * MathF.PI / 180f);

    private static Vector4 FaceColour(PlanetPattern pattern, Vector3 n, Vector3 primary, Vector3 secondary, Vector3 tertiary, int seed)
    {
        float noise = Noise.Fractal((n * 2.2f) + new Vector3(seed * 3.1f, 0f, 0f), seed);
        Vector3 colour;
        bool glow = false;

        switch (pattern)
        {
            case PlanetPattern.Bands:
            case PlanetPattern.Gas:
            {
                float turbulence = pattern == PlanetPattern.Gas ? 0.35f : 0.12f;
                float lat = n.Y + ((noise - 0.5f) * turbulence);
                int band = (int)MathF.Floor((lat + 1f) * 4f);
                colour = (band % 3) switch { 0 => primary, 1 => secondary, _ => tertiary };
                break;
            }

            case PlanetPattern.Continents:
                colour = MathF.Abs(n.Y) > 0.85f ? tertiary : noise > 0.52f ? secondary : primary;
                break;

            case PlanetPattern.Craters:
            {
                colour = primary;
                for (int i = 0; i < 7; i++)
                {
                    Vector3 centre = Vector3.Normalize(new Vector3(
                        Noise.Unit(i, 0, 0, seed) - 0.5f, Noise.Unit(i, 1, 0, seed) - 0.5f, Noise.Unit(i, 2, 0, seed) - 0.5f));
                    float size = 0.25f + (0.25f * Noise.Unit(i, 3, 0, seed));
                    float d = Vector3.Distance(n, centre);
                    if (d < size * 0.65f)
                    {
                        colour = secondary;
                    }
                    else if (d < size)
                    {
                        colour = tertiary;
                    }
                }

                break;
            }

            case PlanetPattern.Ice:
                colour = MathF.Abs(n.Y) > 0.6f || noise > 0.6f ? tertiary : noise > 0.45f ? secondary : primary;
                break;

            case PlanetPattern.Lava:
                glow = MathF.Abs(noise - 0.5f) < 0.05f;
                colour = glow ? secondary : noise > 0.62f ? tertiary : primary;
                break;

            default:
                colour = primary;
                break;
        }

        return new Vector4(colour, glow ? 0f : 1f);
    }

    /// <summary>Triangles of a unit icosphere, subdivided <paramref name="detail"/> times.</summary>
    private static List<(Vector3, Vector3, Vector3)> Icosphere(int detail)
    {
        float t = (1f + MathF.Sqrt(5f)) / 2f;
        Vector3[] v =
        [
            new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0),
            new(0, -1, t), new(0, 1, t), new(0, -1, -t), new(0, 1, -t),
            new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1),
        ];
        int[] f =
        [
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
            1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
            4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        ];

        var triangles = new List<(Vector3, Vector3, Vector3)>();
        for (int i = 0; i < f.Length; i += 3)
        {
            triangles.Add((Vector3.Normalize(v[f[i]]), Vector3.Normalize(v[f[i + 1]]), Vector3.Normalize(v[f[i + 2]])));
        }

        for (int level = 0; level < detail; level++)
        {
            var next = new List<(Vector3, Vector3, Vector3)>(triangles.Count * 4);
            foreach ((Vector3 a, Vector3 b, Vector3 c) in triangles)
            {
                Vector3 ab = Vector3.Normalize(a + b), bc = Vector3.Normalize(b + c), ca = Vector3.Normalize(c + a);
                next.Add((a, ab, ca));
                next.Add((b, bc, ab));
                next.Add((c, ca, bc));
                next.Add((ab, bc, ca));
            }

            triangles = next;
        }

        return triangles;
    }
}
