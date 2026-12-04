using System.Numerics;

namespace PolyGunner.Game.World;

/// <summary>Small deterministic hashes and value noise for procedural scenery. Same inputs, same output, on every machine.</summary>
public static class Noise
{
    /// <summary>A well-mixed 32-bit hash of up to three integers and a seed.</summary>
    public static uint Hash(int a, int b = 0, int c = 0, int seed = 0)
    {
        unchecked
        {
            uint h = (uint)seed * 0x9E3779B1u;
            h ^= (uint)a * 0x85EBCA77u;
            h = (h << 13) | (h >> 19);
            h ^= (uint)b * 0xC2B2AE3Du;
            h = (h << 17) | (h >> 15);
            h ^= (uint)c * 0x27D4EB2Fu;
            h ^= h >> 15;
            h *= 0x2C1B3C6Du;
            h ^= h >> 12;
            h *= 0x297A2D39u;
            h ^= h >> 15;
            return h;
        }
    }

    /// <summary>A hash mapped to 0..1.</summary>
    public static float Unit(int a, int b = 0, int c = 0, int seed = 0) => (Hash(a, b, c, seed) & 0xFFFFFF) / (float)0x1000000;

    /// <summary>Smooth 3D value noise in 0..1 (trilinear between hashed lattice points, smoothstep-eased).</summary>
    public static float Value(Vector3 p, int seed = 0)
    {
        int x0 = (int)MathF.Floor(p.X), y0 = (int)MathF.Floor(p.Y), z0 = (int)MathF.Floor(p.Z);
        float fx = Ease(p.X - x0), fy = Ease(p.Y - y0), fz = Ease(p.Z - z0);

        float Corner(int dx, int dy, int dz) => Unit(x0 + dx, y0 + dy, z0 + dz, seed);

        float x00 = Lerp(Corner(0, 0, 0), Corner(1, 0, 0), fx);
        float x10 = Lerp(Corner(0, 1, 0), Corner(1, 1, 0), fx);
        float x01 = Lerp(Corner(0, 0, 1), Corner(1, 0, 1), fx);
        float x11 = Lerp(Corner(0, 1, 1), Corner(1, 1, 1), fx);
        return Lerp(Lerp(x00, x10, fy), Lerp(x01, x11, fy), fz);
    }

    /// <summary>Two octaves of <see cref="Value"/>, still 0..1.</summary>
    public static float Fractal(Vector3 p, int seed = 0) => (Value(p, seed) * 0.65f) + (Value(p * 2.3f, seed + 17) * 0.35f);

    private static float Ease(float t) => t * t * (3f - (2f * t));

    private static float Lerp(float a, float b, float t) => a + ((b - a) * t);
}
