using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Data;
using PolyGunner.Game.World;

namespace PolyGunner.Game.Meshes;

/// <summary>
/// The sky dome and the distant things fixed to it (suns, moons, nebulae). All full-bright. Gradients step in
/// hard bands, one colour per band, the way a 16-bit machine would draw them.
/// </summary>
public static class SkyMeshes
{
    /// <summary>Dome radius. Inside the camera's far plane, outside everything in the level.</summary>
    public const float DomeRadius = 450f;

    private const int Segments = 16;

    // Band edges in degrees of elevation; the first band runs down below the horizon.
    private static readonly float[] _bandEdges = [-60f, -4f, 0f, 3f, 7f, 12f, 20f, 30f, 45f, 62f, 90f];

    /// <summary>The colour of the sky at <paramref name="elevation"/> degrees (before haze).</summary>
    public static Vector3 SkyColourAt(SkyData sky, float elevation)
    {
        Vector3 top = HexColour.ParseOrMagenta(sky.Top);
        if (sky.Mode == SkyMode.Off)
        {
            return Vector3.Zero;
        }

        if (sky.Mode == SkyMode.Solid)
        {
            return top;
        }

        Vector3 bottom = HexColour.ParseOrMagenta(sky.Bottom);
        float t = Math.Clamp(elevation / 70f, 0f, 1f);
        return Vector3.Lerp(bottom, top, MathF.Sqrt(t));
    }

    /// <summary>A unit-radius dome (scale by <see cref="DomeRadius"/>), facing inward, banded from bottom to top colour with an optional horizon haze.</summary>
    public static MeshData Dome(SkyData sky)
    {
        var b = new MeshBuilder();
        bool hasHaze = HexColour.TryParse(sky.HorizonHaze, out Vector3 haze);

        for (int band = 0; band < _bandEdges.Length - 1; band++)
        {
            float e0 = _bandEdges[band], e1 = _bandEdges[band + 1];
            float middle = (e0 + e1) * 0.5f;
            Vector3 colour = SkyColourAt(sky, middle);
            if (hasHaze)
            {
                // Strong at the horizon, stepping off over the first few bands.
                float strength = middle < 0f ? 0.7f : middle < 3f ? 1f : middle < 7f ? 0.6f : middle < 12f ? 0.3f : 0f;
                colour = Vector3.Lerp(colour, haze, strength);
            }

            var glow = new Vector4(colour, 0f);
            for (int s = 0; s < Segments; s++)
            {
                float a0 = s * MathF.Tau / Segments, a1 = (s + 1) * MathF.Tau / Segments;
                Vector3 p00 = Direction(a0, e0), p10 = Direction(a1, e0), p11 = Direction(a1, e1), p01 = Direction(a0, e1);
                Vector3 inward = -Vector3.Normalize(p00 + p10 + p11 + p01);
                if (e1 >= 90f)
                {
                    b.AddTriangleFacing(p00, p10, p11, glow, inward);
                }
                else
                {
                    b.AddQuadFacing(p00, p10, p11, p01, glow, inward);
                }
            }
        }

        return b.Build();
    }

    /// <summary>
    /// A sun: a flat disc of radius 1 facing +Z, with a halo stepped out to <paramref name="glowSize"/> in three rings,
    /// each nearer the sky colour behind it.
    /// </summary>
    public static MeshData Sun(Vector3 colour, Vector3 glow, float glowSize, Vector3 skyBehind)
    {
        var b = new MeshBuilder();
        Disc(b, 0f, 1f, 0f, new Vector4(colour, 0f), 20);

        const int rings = 3;
        float outer = MathF.Max(1.05f, glowSize);
        for (int r = 0; r < rings; r++)
        {
            float inner = 1f + ((outer - 1f) * r / rings);
            float next = 1f + ((outer - 1f) * (r + 1) / rings);
            Vector3 c = Vector3.Lerp(glow, skyBehind, (r + 0.5f) / rings);
            Disc(b, inner, next, -0.01f * (r + 1), new Vector4(c, 0f), 20);
        }

        return b.Build();
    }

    /// <summary>
    /// A moon of radius 1 facing +Z: drawn in horizontal strips, lit on one side of a terminator set by
    /// <paramref name="phase"/> (0 new, 0.5 full, 1 new), with a few darker craters.
    /// </summary>
    public static MeshData Moon(Vector3 colour, float phase, int craterSeed, Vector3 skyBehind)
    {
        var b = new MeshBuilder();
        var lit = new Vector4(colour, 0f);
        var dark = new Vector4(Vector3.Lerp(skyBehind, colour, 0.18f), 0f);
        float k = MathF.Cos(phase * MathF.Tau);
        bool waxing = (phase % 1f) < 0.5f;

        const int rows = 12;
        for (int r = 0; r < rows; r++)
        {
            float y0 = -1f + (2f * r / rows), y1 = -1f + (2f * (r + 1) / rows);
            float ym = (y0 + y1) * 0.5f;
            float w = MathF.Sqrt(MathF.Max(0f, 1f - (ym * ym)));
            float edge = waxing ? k * w : -k * w;

            if (waxing)
            {
                Strip(b, -w, edge, y0, y1, dark);
                Strip(b, edge, w, y0, y1, lit);
            }
            else
            {
                Strip(b, -w, edge, y0, y1, lit);
                Strip(b, edge, w, y0, y1, dark);
            }
        }

        var crater = new Vector4(colour * 0.78f, 0f);
        int craters = 3 + (int)(Noise.Hash(craterSeed, 0, 0, 7) % 3);
        for (int i = 0; i < craters; i++)
        {
            float angle = Noise.Unit(i, 1, 0, craterSeed) * MathF.Tau;
            float distance = Noise.Unit(i, 2, 0, craterSeed) * 0.6f;
            float size = 0.1f + (0.12f * Noise.Unit(i, 3, 0, craterSeed));
            var centre = new Vector2(MathF.Cos(angle) * distance, MathF.Sin(angle) * distance);
            Disc(b, 0f, size, 0.01f, crater, 8, centre);
        }

        return b.Build();
    }

    /// <summary>
    /// A nebula of radius about 1 facing +Z: layered clouds of square cells, thinned by an ordered dither toward the
    /// edges so the sky shows through in a checker pattern, coloured from A at the heart to B at the fringe.
    /// </summary>
    public static MeshData Nebula(Vector3 colourA, Vector3 colourB, int seed, Vector3 skyBehind)
    {
        var b = new MeshBuilder();
        int[,] bayer = { { 0, 8, 2, 10 }, { 12, 4, 14, 6 }, { 3, 11, 1, 9 }, { 15, 7, 13, 5 } };
        const int cells = 28;
        const float cell = 2f / cells;

        for (int layer = 0; layer < 3; layer++)
        {
            float offsetX = (Noise.Unit(layer, 0, 0, seed) - 0.5f) * 0.5f;
            float offsetY = (Noise.Unit(layer, 1, 0, seed) - 0.5f) * 0.3f;
            float z = -0.02f * layer;
            for (int y = 0; y < cells; y++)
            {
                for (int x = 0; x < cells; x++)
                {
                    float px = -1f + ((x + 0.5f) * cell), py = -1f + ((y + 0.5f) * cell);
                    float dx = (px - offsetX) / 1f, dy = (py - offsetY) / 0.6f;
                    float falloff = 1f - MathF.Sqrt((dx * dx) + (dy * dy));
                    float cloud = falloff + ((Noise.Value(new Vector3(px * 3f, py * 3f, layer * 5f), seed) - 0.5f) * 0.9f);
                    float threshold = (bayer[y & 3, x & 3] + 0.5f) / 16f;
                    if (cloud * 1.6f < threshold)
                    {
                        continue;
                    }

                    Vector3 c = Vector3.Lerp(colourB, colourA, Math.Clamp(cloud * 1.4f, 0f, 1f));
                    c = Vector3.Lerp(skyBehind, c, 0.55f + (0.15f * layer));
                    float x0 = -1f + (x * cell), y0 = -1f + (y * cell);
                    Strip(b, x0, x0 + cell, y0, y0 + cell, new Vector4(c, 0f), z);
                }
            }
        }

        return b.Build();
    }

    /// <summary>A unit direction from an azimuth (radians, around Y) and elevation (degrees).</summary>
    private static Vector3 Direction(float azimuth, float elevationDegrees)
    {
        float e = elevationDegrees * MathF.PI / 180f;
        return new Vector3(MathF.Cos(e) * MathF.Sin(azimuth), MathF.Sin(e), -MathF.Cos(e) * MathF.Cos(azimuth));
    }

    private static void Disc(MeshBuilder b, float inner, float outer, float z, Vector4 colour, int segments, Vector2 centre = default)
    {
        for (int s = 0; s < segments; s++)
        {
            float a0 = s * MathF.Tau / segments, a1 = (s + 1) * MathF.Tau / segments;
            var d0 = new Vector3(MathF.Cos(a0), MathF.Sin(a0), 0f);
            var d1 = new Vector3(MathF.Cos(a1), MathF.Sin(a1), 0f);
            var c = new Vector3(centre, z);
            if (inner <= 0f)
            {
                b.AddTriangleFacing(c, c + (d0 * outer), c + (d1 * outer), colour, Vector3.UnitZ);
            }
            else
            {
                b.AddQuadFacing(c + (d0 * inner), c + (d0 * outer), c + (d1 * outer), c + (d1 * inner), colour, Vector3.UnitZ);
            }
        }
    }

    private static void Strip(MeshBuilder b, float x0, float x1, float y0, float y1, Vector4 colour, float z = 0f)
    {
        if (x1 - x0 < 1e-4f)
        {
            return;
        }

        b.AddQuadFacing(new Vector3(x0, y0, z), new Vector3(x1, y0, z), new Vector3(x1, y1, z), new Vector3(x0, y1, z), colour, Vector3.UnitZ);
    }
}
