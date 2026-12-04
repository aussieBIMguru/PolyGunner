using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.World;

namespace PolyGunner.Game.Meshes;

/// <summary>Meshes for the title screen's backdrop: the spiral arms of the vortex the stars stream out of.</summary>
public static class TitleMeshes
{
    /// <summary>
    /// Spiral arms of glowing shards in the XY plane, facing +Z (towards a camera looking down -Z), winding out from the
    /// origin. Colour runs from <paramref name="inner"/> at the core to <paramref name="outer"/> at the rim, dimming as it goes.
    /// </summary>
    /// <param name="arms">How many arms.</param>
    /// <param name="pieces">Shards per arm.</param>
    /// <param name="innerRadius">Where the arms start.</param>
    /// <param name="outerRadius">Where they end.</param>
    /// <param name="turns">How far round each arm winds, in turns.</param>
    /// <param name="inner">Colour at the core.</param>
    /// <param name="outer">Colour at the rim.</param>
    /// <param name="seed">Jitter seed.</param>
    public static MeshData VortexArms(int arms, int pieces, float innerRadius, float outerRadius, float turns,
        Vector3 inner, Vector3 outer, int seed)
    {
        var b = new MeshBuilder();
        arms = Math.Max(1, arms);
        pieces = Math.Max(1, pieces);
        for (int arm = 0; arm < arms; arm++)
        {
            for (int i = 0; i < pieces; i++)
            {
                float f = (i + Noise.Unit(i, arm, 1, seed)) / pieces;
                float radius = innerRadius + ((outerRadius - innerRadius) * MathF.Pow(f, 1.4f));
                float spread = (Noise.Unit(i, arm, 2, seed) - 0.5f) * 0.5f * (0.3f + f);
                float angle = (arm * MathF.Tau / arms) + (f * turns * MathF.Tau) + spread;
                var centre = new Vector3(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius, 0f);

                // Dimmer and redder towards the rim; a few hot sparks along the way.
                float brightness = (1f - (0.65f * f)) * (0.7f + (0.3f * Noise.Unit(i, arm, 3, seed)));
                Vector3 tint = Vector3.Lerp(inner, outer, f) * brightness;
                if (Noise.Unit(i, arm, 4, seed) > 0.92f)
                {
                    tint = Vector3.Lerp(tint, Vector3.One, 0.5f);
                }

                float size = radius * (0.08f + (0.07f * Noise.Unit(i, arm, 5, seed)));
                AddShard(b, centre, size, angle + (Noise.Unit(i, arm, 6, seed) * MathF.PI), new Vector4(tint, 0f));
            }
        }

        return b.Build();
    }

    /// <summary>A sharp triangle facing +Z, stretched along the arm's direction of travel.</summary>
    private static void AddShard(MeshBuilder b, Vector3 centre, float size, float angle, Vector4 colour)
    {
        var along = new Vector3(-MathF.Sin(angle), MathF.Cos(angle), 0f);
        var across = new Vector3(along.Y, -along.X, 0f);
        Vector3 tip = centre + (along * size * 1.6f);
        Vector3 left = centre - (along * size * 0.8f) - (across * size * 0.5f);
        Vector3 right = centre - (along * size * 0.8f) + (across * size * 0.5f);
        b.AddTriangleFacing(tip, left, right, colour, Vector3.UnitZ);
    }
}
