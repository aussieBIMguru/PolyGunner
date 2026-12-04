using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Crew;

namespace PolyGunner.Game.Meshes;

/// <summary>Meshes for dogfight levels: each rival ace flies the Bandit airframe in their own trim.</summary>
public static class DogfightMeshes
{
    /// <summary>
    /// An ace's fighter: the Bandit airframe with wings and fin in the ace's accent colour and a canopy that glows a
    /// lighter shade of it, so each one can be told apart at a glance.
    /// </summary>
    public static MeshData AceFighter(PilotId ace)
    {
        Vector4 trim = Roster.Profile(ace).Livery.Accent;
        Vector4 glow = Palette.Glow(
            MathF.Min(1f, (trim.X * 0.6f) + 0.4f),
            MathF.Min(1f, (trim.Y * 0.6f) + 0.4f),
            MathF.Min(1f, (trim.Z * 0.6f) + 0.4f));
        return EnemyMeshes.Bandit(trim, glow);
    }
}
