using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Enemies;

namespace PolyGunner.Game.Meshes;

/// <summary>
/// Meshes for the Hydra: a steel, four-legged, three-headed beast with a molten furnace glowing through its seams.
/// Like the other enemies they face -Z (toward the player). The body rides <see cref="Hydra.StandHeight"/> above its
/// feet; the tail is a unit-length bar stretched to length when drawn, and neck segments are stretched to fit.
/// </summary>
public static partial class EnemyMeshes
{
    private static readonly Vector4 HydraSteel = Palette.Hex(0x7C8696);
    private static readonly Vector4 HydraSteelTop = Palette.Hex(0xA4AEBE);
    private static readonly Vector4 HydraGunmetal = Palette.Hex(0x454C5A);
    private static readonly Vector4 HydraDark = Palette.Hex(0x262A33);
    private static readonly Vector4 HydraClaw = Palette.Hex(0xCBD0D8);
    private static readonly Vector4 HydraMolten = Palette.Glow(1f, 0.45f, 0.1f);
    private static readonly Vector4 HydraHot = Palette.Glow(1f, 0.8f, 0.35f);

    /// <summary>Frames for the Hydra's kinds, or null for any other kind.</summary>
    internal static MeshData[]? HydraKindFrames(EnemyKind kind) => kind switch
    {
        EnemyKind.Hydra => [.. Enumerable.Range(0, Hydra.BodyFrames).Select(HydraBody)],
        EnemyKind.HydraHead => [HydraHeadMesh(0), HydraHeadMesh(1), HydraHeadMesh(2), HydraNeckSegment()],
        EnemyKind.HydraTail => [HydraTailMesh(blade: false), HydraTailMesh(blade: true)],
        EnemyKind.HydraPart => [HydraWeakPointMesh(0), HydraWeakPointMesh(1), HydraWeakPointMesh(2)],
        _ => null,
    };

    /// <summary>
    /// The body in one pose (frames 0–3 a trot, then crouched, then leaping), about 21 units long and 14 tall to its
    /// back: an armoured torso of three octagonal sections, a spined back with a gap for the weak point's hatch, a
    /// glowing furnace grille in its chest, molten seams along its belly and flanks, neck collars and a tail collar.
    /// </summary>
    public static MeshData HydraBody(int frame)
    {
        var b = new MeshBuilder();
        float r8 = MathF.PI / 8f;

        // ---- Torso ------------------------------------------------------------------------------------
        AddPrism(b, new Vector3(0f, 1f, -1.5f), 4.9f, 4f, 8, HydraSteel, HydraGunmetal, HydraGunmetal, HydraGunmetal, r8);
        AddPrism(b, new Vector3(0f, 1.2f, 6f), 4.3f, 3.7f, 8, HydraGunmetal, HydraSteel, HydraDark, HydraDark, r8);
        AddPrism(b, new Vector3(0f, 1.4f, 12.3f), 4.7f, 3.1f, 8, HydraSteel, HydraGunmetal, HydraGunmetal, HydraGunmetal, r8);

        // Chest furnace: a molten grille behind dark bars.
        b.AddBox(new Vector3(-2.4f, -1.6f, -5.75f), new Vector3(2.4f, 1.8f, -5.45f), HydraMolten);
        for (int i = 0; i < 5; i++)
        {
            float x = -2.2f + (i * 1.1f);
            b.AddBox(new Vector3(x - 0.18f, -1.8f, -5.95f), new Vector3(x + 0.18f, 2f, -5.7f), HydraDark);
        }

        // Molten seams along the belly and flanks.
        b.AddBox(new Vector3(-0.3f, -3.8f, -4.5f), new Vector3(0.3f, -3.45f, 14.5f), HydraMolten);
        foreach (float side in new[] { -1f, 1f })
        {
            b.AddBox(new Vector3((side * 4.45f) - 0.12f, 0.6f, -4.5f), new Vector3((side * 4.45f) + 0.12f, 0.95f, 14.5f), HydraMolten);

            // Shoulder and haunch plates.
            AddOrientedBox(b, new Vector3(side * 4.9f, 2.6f, -2f), new Vector3(side * 0.5f, 0f, 0f), new Vector3(0f, 1.6f, 0f), new Vector3(0f, 0f, 2.4f), HydraSteelTop, HydraSteelTop);
            AddOrientedBox(b, new Vector3(side * 4.8f, 2.8f, 12f), new Vector3(side * 0.5f, 0f, 0f), new Vector3(0f, 1.5f, 0f), new Vector3(0f, 0f, 2.2f), HydraSteelTop, HydraSteelTop);

            // Hatch rim either side of the weak point.
            AddOrientedBox(b, new Vector3(side * 2.6f, 5.3f, 9f), new Vector3(side * 0.4f, 0.25f, 0f), new Vector3(0f, 0.35f, 0f), new Vector3(0f, 0f, 3f), HydraDark, HydraGunmetal);
        }

        // Spines down the back, leaving room for the weak point.
        foreach ((float z, float y) in new[] { (-4.5f, 5.5f), (-2.5f, 5.6f), (-0.5f, 5.6f), (1.5f, 5.5f), (3.6f, 5.2f), (13.6f, 5.8f), (15.2f, 5.6f) })
        {
            AddSpike(b, new Vector3(0f, y - 0.3f, z), new Vector3(0f, y + 2.2f, z + 1.6f), 0.8f, HydraSteelTop, HydraGunmetal);
        }

        // Neck and tail collars.
        foreach (Vector3 neck in Hydra.NeckBases)
        {
            AddOctahedron(b, neck, new Vector3(1.9f, 1.7f, 1.9f), HydraGunmetal, HydraSteel);
        }

        AddOctahedron(b, Hydra.TailRoot, new Vector3(2.1f, 2.1f, 1.7f), HydraGunmetal, HydraSteel);

        // ---- Legs ---------------------------------------------------------------------------------------
        Vector3[] hips = [new(-4.4f, 0f, -2.5f), new(4.4f, 0f, -2.5f), new(-4.4f, 0.5f, 12f), new(4.4f, 0.5f, 12f)];
        for (int leg = 0; leg < 4; leg++)
        {
            Vector3 hip = hips[leg];
            bool front = leg < 2;
            float side = MathF.Sign(hip.X);
            float ground = -Hydra.StandHeight;
            Vector3 foot;
            if (frame < Hydra.WalkFrames)
            {
                // A trot: diagonal pairs move together.
                float phase = (frame * MathF.PI * 0.5f) + (leg is 0 or 3 ? 0f : MathF.PI);
                float lift = MathF.Max(0f, MathF.Cos(phase)) * 1.4f;
                foot = new Vector3(hip.X * 1.08f, ground + lift, hip.Z - (2.2f * MathF.Sin(phase)));
            }
            else if (frame == Hydra.CrouchFrame)
            {
                foot = new Vector3(hip.X * 1.2f, ground + 1.2f, hip.Z - 0.5f);
            }
            else
            {
                // Leaping: front legs reach forward, back legs trail.
                foot = new Vector3(hip.X * 1.05f, ground + 0.8f, hip.Z + (front ? -3.5f : 3.5f));
            }

            Vector3 ankle = foot + new Vector3(0f, 1.2f, 0f);
            Vector3 knee = ((hip + ankle) * 0.5f) + new Vector3(side * 1.7f, 0.6f, front ? 1.4f : -1.4f);
            AddOctahedron(b, hip, new Vector3(1.7f), HydraGunmetal, HydraDark);
            AddBar(b, hip, knee, 1.3f, 1.3f, HydraGunmetal);
            AddBar(b, knee, ankle, 0.9f, 0.9f, HydraSteel);
            AddOctahedron(b, knee, new Vector3(1.15f), HydraSteelTop, HydraSteel);
            b.AddBox(foot + new Vector3(-1.2f, -0.4f, -1.6f), foot + new Vector3(1.2f, 0.7f, 1f), HydraDark, HydraGunmetal);
            for (int c = -1; c <= 1; c++)
            {
                Vector3 root = foot + new Vector3(c * 0.75f, 0f, -1.5f);
                AddSpike(b, root, root + new Vector3(c * 0.4f, -0.4f, -1.6f), 0.35f, HydraClaw, HydraSteel);
            }
        }

        return b.Build();
    }

    /// <summary>
    /// A head about 9 units long: a wedge snout over a hinged jaw with steel teeth, swept-back horns and a crest, and
    /// glowing eyes. Frame 0 jaws shut, 1 eyes flashing bright, 2 jaws open with the molten throat showing.
    /// </summary>
    public static MeshData HydraHeadMesh(int frame)
    {
        var b = new MeshBuilder();
        Vector4 eye = frame == 0 ? Palette.Glow(1f, 0.35f, 0.1f) : Palette.Glow(1f, 0.95f, 0.65f);
        float jawAngle = frame == 2 ? 0.6f : 0f;
        float c = MathF.Cos(jawAngle), s = MathF.Sin(jawAngle);
        var hinge = new Vector3(0f, -0.6f, -0.8f);
        Vector3 Jaw(Vector3 local) => hinge + new Vector3(local.X, (local.Y * c) + (local.Z * s), (-local.Y * s) + (local.Z * c));
        Vector3 Turn(Vector3 v) => new(v.X, (v.Y * c) + (v.Z * s), (-v.Y * s) + (v.Z * c));

        // Cranium and snout.
        AddOrientedBox(b, new Vector3(0f, 0.6f, 0.6f), new Vector3(1.9f, 0f, 0f), new Vector3(0f, 1.3f, 0f), new Vector3(0f, 0f, 2f), HydraSteel, HydraSteelTop);
        AddOrientedBox(b, new Vector3(0f, 0.5f, -3.4f), new Vector3(1.35f, 0f, 0f), new Vector3(0f, 0.7f, 0f), new Vector3(0f, 0.3f, 2.3f), HydraSteel, HydraSteelTop);
        AddSpike(b, new Vector3(0f, 0.9f, -4.6f), new Vector3(0f, 2f, -5.6f), 0.35f, HydraClaw, HydraSteel);

        // Brows and eyes.
        foreach (float side in new[] { -1f, 1f })
        {
            b.AddBox(new Vector3(side < 0 ? -1.95f : 0.9f, 1.5f, -1.8f), new Vector3(side < 0 ? -0.9f : 1.95f, 1.9f, -1f), HydraDark);
            b.AddBox(new Vector3(side < 0 ? -1.7f : 1f, 0.9f, -1.65f), new Vector3(side < 0 ? -1f : 1.7f, 1.45f, -1.3f), eye);

            // Horns sweeping back.
            AddSpike(b, new Vector3(side * 1.3f, 1.7f, 1.6f), new Vector3(side * 2.6f, 3.6f, 4.6f), 0.5f, HydraGunmetal, HydraDark);

            // Upper teeth.
            for (int t = 0; t < 4; t++)
            {
                float z = -5.1f + (t * 1.1f);
                AddSpike(b, new Vector3(side * 1.05f, -0.15f, z), new Vector3(side * 1.05f, -0.85f, z), 0.22f, HydraClaw, HydraClaw);
            }
        }

        // Crest.
        foreach (float z in new[] { -0.6f, 0.8f, 2.2f })
        {
            AddSpike(b, new Vector3(0f, 1.8f, z), new Vector3(0f, 3f, z + 1.2f), 0.4f, HydraSteelTop, HydraGunmetal);
        }

        // Neck socket.
        AddPrism(b, new Vector3(0f, 0.3f, 2.9f), 1.3f, 0.5f, 6, HydraGunmetal, HydraDark, HydraGunmetal, HydraGunmetal);

        // Lower jaw, hinged open in frame 2, with its own teeth.
        AddOrientedBox(b, Jaw(new Vector3(0f, -0.35f, -2.3f)), Turn(new Vector3(1.1f, 0f, 0f)), Turn(new Vector3(0f, 0.4f, 0f)), Turn(new Vector3(0f, 0f, 2.3f)), HydraGunmetal, HydraSteel);
        foreach (float side in new[] { -1f, 1f })
        {
            for (int t = 0; t < 3; t++)
            {
                float z = -4.2f + (t * 1.2f);
                AddSpike(b, Jaw(new Vector3(side * 0.85f, 0.05f, z)), Jaw(new Vector3(side * 0.85f, 0.6f, z)), 0.2f, HydraClaw, HydraClaw);
            }
        }

        if (frame == 2)
        {
            // The molten throat.
            b.AddBox(new Vector3(-0.8f, -1f, -3.6f), new Vector3(0.8f, -0.25f, -0.8f), HydraMolten);
            b.AddBox(new Vector3(-0.45f, -0.8f, -1.2f), new Vector3(0.45f, -0.35f, -0.7f), HydraHot);
        }

        return b.Build();
    }

    /// <summary>A neck segment <see cref="HydraNeck.SegmentLength"/> long: a hexagonal steel tube with a dorsal fin and a belly plate.</summary>
    public static MeshData HydraNeckSegment()
    {
        var b = new MeshBuilder();
        float half = HydraNeck.SegmentLength * 0.5f;
        AddPrism(b, Vector3.Zero, 1.2f, half, 6, HydraSteel, HydraGunmetal, HydraGunmetal, HydraGunmetal, MathF.PI / 6f);
        b.AddBox(new Vector3(-0.6f, -1.25f, -half), new Vector3(0.6f, -0.85f, half), HydraDark);
        AddSpike(b, new Vector3(0f, 0.9f, 0.5f), new Vector3(0f, 1.9f, 1.1f), 0.3f, HydraSteelTop, HydraGunmetal);
        return b.Build();
    }

    /// <summary>
    /// The tail, one unit long down -Z (stretched to length when drawn): tapering steel segments with fins along the
    /// top and a spiked tip; with <paramref name="blade"/> its edges glow molten for a sweep.
    /// </summary>
    public static MeshData HydraTailMesh(bool blade)
    {
        var b = new MeshBuilder();
        const int Segments = 10;
        for (int i = 0; i < Segments; i++)
        {
            float z0 = -i / (float)Segments, z1 = -(i + 1) / (float)Segments;
            float half = float.Lerp(1.25f, 0.8f, i / (float)(Segments - 1));
            float tall = half * 0.85f;
            b.AddBox(new Vector3(-half, -tall, z1 - 0.004f), new Vector3(half, tall, z0), (i & 1) == 0 ? HydraSteel : HydraGunmetal, HydraSteelTop);
            AddSpike(b, new Vector3(0f, tall - 0.1f, z0 - 0.015f), new Vector3(0f, tall + 1.1f, z0 - 0.07f), 0.35f, HydraSteelTop, HydraGunmetal);

            Vector4 edge = blade ? HydraMolten : HydraDark;
            b.AddBox(new Vector3(half, -0.15f, z1), new Vector3(half + (blade ? 0.4f : 0.2f), 0.15f, z0), edge);
            b.AddBox(new Vector3(-half - (blade ? 0.4f : 0.2f), -0.15f, z1), new Vector3(-half, 0.15f, z0), edge);
        }

        AddSpike(b, new Vector3(0f, 0f, -1f), new Vector3(0f, 0f, -1.06f), 0.7f, HydraClaw, blade ? HydraHot : HydraSteel);
        return b.Build();
    }

    /// <summary>
    /// The weak point on the Hydra's back. Frame 0: an armoured hatch, molten light leaking through its seams. Frames 1
    /// and 2: the hatch plates splayed open round a blazing core (2 brighter, for a pulse).
    /// </summary>
    public static MeshData HydraWeakPointMesh(int frame)
    {
        var b = new MeshBuilder();
        bool open = frame > 0;
        if (open)
        {
            Vector4 core = frame == 1 ? HydraMolten : HydraHot;
            Vector4 coreB = frame == 1 ? HydraHot : Palette.Glow(1f, 1f, 0.8f);
            AddOctahedron(b, new Vector3(0f, 0.3f, 0f), new Vector3(2.1f, 2.2f, 2.1f), core, coreB);
        }
        else
        {
            AddOctahedron(b, Vector3.Zero, new Vector3(2.5f, 1.3f, 2.5f), HydraGunmetal, HydraDark);
            foreach (float angle in new[] { 0f, MathF.PI * 0.5f })
            {
                var dir = new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle));
                AddBar(b, (dir * -2.3f) + new Vector3(0f, 0.6f, 0f), (dir * 2.3f) + new Vector3(0f, 0.6f, 0f), 0.12f, 0.12f, Palette.Glow(0.75f, 0.28f, 0.06f), Vector3.UnitY);
            }
        }

        // Four armour plates: shut over the core, or splayed out round it.
        for (int k = 0; k < 4; k++)
        {
            float angle = (k * MathF.PI * 0.5f) + (MathF.PI * 0.25f);
            var dir = new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle));
            var side = new Vector3(-dir.Z, 0f, dir.X);
            float tilt = open ? 1.1f : 0.25f;
            Vector3 centre = (dir * (open ? 2.7f : 1.4f)) + new Vector3(0f, open ? 0.8f : 0.9f, 0f);
            Vector3 outward = (dir * MathF.Cos(tilt)) + new Vector3(0f, MathF.Sin(tilt), 0f);
            Vector3 normal = Vector3.Normalize(Vector3.Cross(side, outward));
            if (normal.Y < 0f)
            {
                normal = -normal;
            }

            AddOrientedBox(b, centre, outward * 1.3f, normal * 0.22f, side * 1.3f, HydraSteel, HydraSteelTop);
        }

        return b.Build();
    }
}
