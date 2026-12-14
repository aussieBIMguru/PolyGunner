using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Dogfight;

namespace PolyGunner.Game.Meshes;

/// <summary>The Fangship station for the dogfight: hub, ring and spokes, its guns, its drones and the tractor beam.</summary>
public static partial class EnemyMeshes
{
    /// <summary>
    /// The station at world scale, centred on the origin: an armoured hub with docking bays, a ring of hull on four
    /// spokes, running lights and Fang-red trim. The vents are separate (<see cref="FangshipVent"/>).
    /// </summary>
    public static MeshData FangshipStation()
    {
        var b = new MeshBuilder();
        Vector4 hull = Palette.Hex(0x4A4E58), hullDark = Palette.Hex(0x2C2F36), red = Palette.Hex(0x8A1E22), redDark = Palette.Hex(0x4E1014);
        Vector4 lamp = Palette.Glow(1f, 0.3f, 0.25f), bay = Palette.Glow(1f, 0.7f, 0.3f);
        float hub = FangStation.HubRadius, ring = FangStation.RingRadius, tube = FangStation.TubeRadius;

        // The hub: a banded ball with a red belt, plating, and a spire top and bottom.
        AddBall(b, Vector3.Zero, new Vector3(hub), hull, hullDark, 6, 12);
        for (int i = 0; i < 12; i++)
        {
            float a0 = i * MathF.Tau / 12f, a1 = (i + 1) * MathF.Tau / 12f;
            Vector3 p0 = new Vector3(MathF.Sin(a0), 0f, MathF.Cos(a0)) * (hub + 1.2f);
            Vector3 p1 = new Vector3(MathF.Sin(a1), 0f, MathF.Cos(a1)) * (hub + 1.2f);
            AddBar(b, p0, p1, 2.4f, 1.2f, i % 2 == 0 ? red : redDark, Vector3.UnitY);
        }

        AddBar(b, new Vector3(0f, hub - 2f, 0f), new Vector3(0f, hub + 14f, 0f), 1.4f, 1.4f, hullDark);
        AddBar(b, new Vector3(0f, -hub + 2f, 0f), new Vector3(0f, -hub - 12f, 0f), 1.8f, 1.8f, hullDark);
        b.AddBox(new Vector3(-1.2f, hub + 14f, -1.2f), new Vector3(1.2f, hub + 16f, 1.2f), lamp);

        // The ring: a tube of hull segments with a red stripe and running lights.
        const int segments = 32;
        for (int i = 0; i < segments; i++)
        {
            float a0 = i * MathF.Tau / segments, a1 = (i + 1) * MathF.Tau / segments;
            Vector3 p0 = new Vector3(MathF.Sin(a0), 0f, MathF.Cos(a0)) * ring;
            Vector3 p1 = new Vector3(MathF.Sin(a1), 0f, MathF.Cos(a1)) * ring;
            AddBar(b, p0, p1, tube, tube, i % 4 == 0 ? hullDark : hull, Vector3.UnitY);
            Vector3 outward = Vector3.Normalize((p0 + p1) * 0.5f);
            AddBar(b, p0 + (outward * tube), p1 + (outward * tube), 0.9f, 0.3f, red, Vector3.UnitY);
            if (i % 4 == 2)
            {
                Vector3 light = ((p0 + p1) * 0.5f) + new Vector3(0f, tube + 0.3f, 0f);
                b.AddBox(light - new Vector3(0.7f), light + new Vector3(0.7f), lamp);
            }
        }

        // Four spokes, with the docking bays (glowing mouths) where they meet the hub.
        for (int i = 0; i < 4; i++)
        {
            float angle = (i * MathF.Tau / 4f) + (MathF.PI / 4f);
            var direction = new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle));
            AddBar(b, direction * (hub - 2f), direction * (ring - tube + 1f), 3.2f, 2.4f, hull, Vector3.UnitY);
            AddBar(b, direction * (hub - 2f), direction * (ring - tube + 1f), 1f, 2.6f, red, Vector3.UnitY);
            Vector3 mouth = direction * (hub + 1.5f);
            AddOrientedBox(b, mouth, Vector3.Cross(Vector3.UnitY, direction) * 4f, Vector3.UnitY * 3f, direction * 0.6f, bay);
        }

        return b.Build();
    }

    /// <summary>
    /// One of the station's reactor vents, facing along +Y: an armoured collar round a grille of glowing slats over a hot
    /// core, with gas fins. Look 0 is normal (pulsing hot), 1 is the hit flash, 2 is the burnt-out wreck.
    /// </summary>
    public static MeshData FangshipVent(int look)
    {
        var b = new MeshBuilder();
        bool wreck = look == 2;
        Vector4 collar = wreck ? Palette.Hex(0x24221F) : look == 1 ? Palette.Glow(1f, 1f, 1f) : Palette.Hex(0x6A2026);
        Vector4 collarDark = wreck ? Palette.Hex(0x161412) : look == 1 ? Palette.Glow(1f, 0.85f, 0.8f) : Palette.Hex(0x3A1216);
        Vector4 slat = wreck ? Palette.Hex(0x1A1A1A) : Palette.Hex(0x2A2C32);
        Vector4 heat = wreck ? Palette.Hex(0x301010) : look == 1 ? Palette.Glow(1f, 1f, 0.9f) : Palette.Glow(1f, 0.55f, 0.15f);
        Vector4 core = wreck ? Palette.Hex(0x200A08) : Palette.Glow(1f, 0.9f, 0.5f);

        // The collar: four armoured walls round the opening, sloped plates at the corners.
        b.AddBox(new Vector3(-3.6f, -0.6f, -3.6f), new Vector3(3.6f, 0.4f, 3.6f), collarDark);
        b.AddBox(new Vector3(-3.6f, 0.4f, -3.6f), new Vector3(3.6f, 1.6f, -2.6f), collar);
        b.AddBox(new Vector3(-3.6f, 0.4f, 2.6f), new Vector3(3.6f, 1.6f, 3.6f), collar);
        b.AddBox(new Vector3(-3.6f, 0.4f, -2.6f), new Vector3(-2.6f, 1.6f, 2.6f), collar);
        b.AddBox(new Vector3(2.6f, 0.4f, -2.6f), new Vector3(3.6f, 1.6f, 2.6f), collar);

        // The glowing heart down in the opening, and the slats across it.
        b.AddBox(new Vector3(-2.6f, 0.3f, -2.6f), new Vector3(2.6f, 0.6f, 2.6f), wreck ? core : heat);
        if (!wreck)
        {
            b.AddBox(new Vector3(-1.2f, 0.5f, -1.2f), new Vector3(1.2f, 0.8f, 1.2f), core);
        }

        for (int i = 0; i < 4; i++)
        {
            float z = -2f + (i * 1.33f);
            if (wreck && i % 2 == 1)
            {
                continue; // blown out
            }

            b.AddBox(new Vector3(-2.6f, 1f, z - 0.25f), new Vector3(2.6f, 1.3f, z + 0.25f), slat);
        }

        // Gas fins either side.
        if (!wreck)
        {
            AddBar(b, new Vector3(-3.1f, 1.6f, 0f), new Vector3(-3.1f, 3.4f, 0f), 0.25f, 2.4f, collarDark, Vector3.UnitZ);
            AddBar(b, new Vector3(3.1f, 1.6f, 0f), new Vector3(3.1f, 3.4f, 0f), 0.25f, 2.4f, collarDark, Vector3.UnitZ);
        }

        return b.Build();
    }

    /// <summary>A station drone, as a dogfight ship.</summary>
    public static MeshData FangDrone() => Drone(false);

    /// <summary>
    /// The tractor beam: a unit-length shaft along −Z (scale X/Y for width and Z for length), glowing green, with
    /// bright rings along it.
    /// </summary>
    public static MeshData TractorBeam(bool bright)
    {
        var b = new MeshBuilder();
        Vector4 core = bright ? Palette.Glow(0.75f, 1f, 0.8f) : Palette.Glow(0.3f, 0.95f, 0.5f);
        Vector4 edge = bright ? Palette.Glow(0.4f, 1f, 0.6f) : Palette.Glow(0.15f, 0.6f, 0.35f);
        AddBar(b, Vector3.Zero, new Vector3(0f, 0f, -1f), 0.5f, 0.5f, core, Vector3.UnitY);
        for (int i = 1; i < 8; i++)
        {
            float z = -i / 8f;
            AddOctahedron(b, new Vector3(0f, 0f, z), new Vector3(1f, 1f, 0.012f), edge, core);
        }

        return b.Build();
    }
}
