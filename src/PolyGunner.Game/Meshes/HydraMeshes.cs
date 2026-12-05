using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Enemies;

namespace PolyGunner.Game.Meshes;

/// <summary>STUB meshes for the Hydra boss (replaced by the real ones).</summary>
public static partial class EnemyMeshes
{
    /// <summary>Frames for the Hydra's kinds, or null for any other kind.</summary>
    internal static MeshData[]? HydraKindFrames(EnemyKind kind) => kind is EnemyKind.Hydra or EnemyKind.HydraHead or EnemyKind.HydraTail or EnemyKind.HydraPart
        ? [EffectMeshes.Octahedron(Palette.Hex(0x9098A8), Palette.Hex(0x505868))]
        : null;
}
