using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Enemies;

namespace PolyGunner.Game.Meshes;

/// <summary>
/// Meshes for the Astro Spider: a blue robot spider with a black carapace. The body faces -Z (head toward the player);
/// each leg is drawn on its own, built round its knee and reaching out along +X (the spider yaws it into place); the
/// core is a hatch on the carapace.
/// </summary>
public static partial class EnemyMeshes
{
    private static readonly Vector4 SpiderBlue = Palette.Hex(0x2A62D8);
    private static readonly Vector4 SpiderBlueLight = Palette.Hex(0x4C86F0);
    private static readonly Vector4 SpiderBlueDark = Palette.Hex(0x163C8C);
    private static readonly Vector4 SpiderBlack = Palette.Hex(0x14161C);
    private static readonly Vector4 SpiderBlackSheen = Palette.Hex(0x2A2E3A);
    private static readonly Vector4 SpiderJoint = Palette.Hex(0x50586A);

    /// <summary>Frames for the Astro Spider's kinds, or null for any other kind.</summary>
    internal static MeshData[]? AstroSpiderKindFrames(EnemyKind kind) => kind switch
    {
        EnemyKind.AstroSpider => [.. Enumerable.Range(0, 5).Select(AstroSpiderBody)],
        EnemyKind.SpiderLeg => [.. Enumerable.Range(0, 5).Select(SpiderLegMesh)],
        EnemyKind.SpiderCore => [SpiderCoreMesh(0), SpiderCoreMesh(1), SpiderCoreMesh(2)],
        EnemyKind.SpiderPart => [SpiderArmourChunk()],
        _ => null,
    };

    /// <summary>
    /// The body: a broad faceted thorax and a bulbous abdomen behind it, both blue with black tops, a small head with a
    /// cluster of red eyes and fangs, and missile pods on the abdomen. Frame 0 plain, 1 eyes flashing, 2 pods glowing
    /// (missiles coming), 3 mouth glowing (lava coming), 4 down (eyes dim).
    /// </summary>
    public static MeshData AstroSpiderBody(int frame)
    {
        var b = new MeshBuilder();
        Vector4 eye = frame switch
        {
            1 => Palette.Glow(1f, 0.85f, 0.75f),
            4 => Palette.Hex(0x601818),
            _ => Palette.Glow(1f, 0.15f, 0.12f),
        };
        Vector4 pod = frame == 2 ? Palette.Glow(1f, 0.7f, 0.15f) : Palette.Hex(0x30343E);
        Vector4 mouth = frame == 3 ? Palette.Glow(1f, 0.45f, 0.05f) : Palette.Hex(0x281410);

        // Thorax and abdomen.
        AddCarapace(b, new Vector3(0f, 0f, -0.8f), new Vector3(4.2f, 2.4f, 4.4f));
        AddCarapace(b, new Vector3(0f, 0.9f, 5.4f), new Vector3(3.6f, 2.9f, 4.1f));
        AddCarapace(b, new Vector3(0f, -0.1f, -5.2f), new Vector3(2.4f, 1.6f, 1.8f));

        // A blue stripe down the black abdomen top, and a waist ring between the halves.
        AddBar(b, new Vector3(0f, 3.75f, 2.6f), new Vector3(0f, 3.75f, 8.2f), 0.35f, 0.12f, SpiderBlueLight, Vector3.UnitY);
        AddPrism(b, new Vector3(0f, 0.4f, 2.4f), 2.2f, 0.7f, 8, SpiderJoint, SpiderBlueDark, SpiderJoint, SpiderJoint, MathF.PI / 8f);

        // Eyes: two big ones and two small ones above, on the front of the head.
        foreach (float side in new[] { -1f, 1f })
        {
            EnemyMeshes.AddOctahedron(b, new Vector3(side * 0.9f, 0.6f, -6.75f), new Vector3(0.5f, 0.5f, 0.3f), eye, eye);
            EnemyMeshes.AddOctahedron(b, new Vector3(side * 1.55f, 1.05f, -6.35f), new Vector3(0.3f, 0.3f, 0.2f), eye, eye);

            // Fangs either side of the mouth.
            AddSpike(b, new Vector3(side * 0.75f, -0.9f, -6.5f), new Vector3(side * 0.45f, -2.6f, -7.1f), 0.35f, SpiderBlack, SpiderBlackSheen);

            // Missile pods on the abdomen, their hatches toward the player.
            Vector3 podCentre = new(side * 2.4f, 3.2f, 3.4f);
            b.AddBox(podCentre - new Vector3(0.8f, 0.6f, 1.3f), podCentre + new Vector3(0.8f, 0.6f, 1.3f), SpiderJoint, SpiderBlack);
            b.AddBox(podCentre + new Vector3(-0.55f, -0.4f, -1.42f), podCentre + new Vector3(0.55f, 0.4f, -1.3f), pod);
        }

        // Lava nozzle between the fangs.
        b.AddBox(new Vector3(-0.5f, -1.3f, -6.9f), new Vector3(0.5f, -0.5f, -6.4f), SpiderBlack);
        b.AddBox(new Vector3(-0.35f, -1.15f, -7f), new Vector3(0.35f, -0.65f, -6.88f), mouth);

        // Hip sockets round the thorax, one for each leg.
        foreach (float angle in new[] { -1.1f, -0.25f, 0.25f, 1.1f, MathF.PI + 1.1f, MathF.PI + 0.25f, MathF.PI - 0.25f, MathF.PI - 1.1f })
        {
            var socket = new Vector3(MathF.Cos(angle) * 3.6f, -0.5f, MathF.Sin(angle) * 4.4f);
            b.AddBox(socket - new Vector3(0.75f), socket + new Vector3(0.75f), SpiderJoint, SpiderBlack);
        }

        return b.Build();
    }

    /// <summary>
    /// A leg in pose <paramref name="frame"/> (see <see cref="SpiderLeg"/>), its knee at the origin, the hip back along
    /// -X and the foot out along +X. Splayed frames show a glowing, broken knee (bright on 3 for sparks).
    /// </summary>
    public static MeshData SpiderLegMesh(int frame)
    {
        var b = new MeshBuilder();
        SpiderLegPose pose = SpiderLeg.Pose(frame);
        bool broken = frame is SpiderLeg.SplayedPose or SpiderLeg.SplayedSparkFrame;
        Vector3 hip = new(-pose.Knee.X, -pose.Knee.Y, 0f);
        Vector3 foot = new(pose.Foot.X - pose.Knee.X, pose.Foot.Y - pose.Knee.Y, 0f);
        Vector4 light = frame switch
        {
            SpiderLeg.SplayedPose => Palette.Glow(1f, 0.4f, 0.05f),
            SpiderLeg.SplayedSparkFrame => Palette.Glow(1f, 0.95f, 0.6f),
            _ => Palette.Glow(0.35f, 0.85f, 1f),
        };

        // Thigh up to the knee, shin down to the foot: blue with black tops.
        AddLegSegment(b, hip, Vector3.Zero, 0.75f, broken ? SpiderBlueDark : SpiderBlue);
        AddLegSegment(b, Vector3.Zero, foot, 0.55f, broken ? SpiderBlueDark : SpiderBlue);

        // Knee joint with a light and a spike on top; hip joint.
        b.AddBox(new Vector3(-0.85f), new Vector3(0.85f), SpiderJoint, SpiderBlack);
        b.AddBox(new Vector3(-0.4f, -0.4f, -0.9f), new Vector3(0.4f, 0.4f, -0.85f), light);
        AddSpike(b, new Vector3(0f, 0.8f, 0f), new Vector3(-0.3f, 2f, 0f), 0.35f, SpiderBlack, SpiderBlackSheen);
        b.AddBox(hip - new Vector3(0.6f), hip + new Vector3(0.6f), SpiderJoint);

        // A black claw at the tip, carrying on the line of the shin.
        Vector3 along = Vector3.Normalize(foot);
        AddSpike(b, foot - (along * 0.4f), foot + (along * 1.3f), 0.45f, SpiderBlack, SpiderBlackSheen);

        if (broken)
        {
            // Torn wiring hanging out of the knee.
            AddSpike(b, new Vector3(0.3f, -0.6f, 0f), new Vector3(0.9f, -1.9f, 0.3f), 0.15f, light, light);
            AddSpike(b, new Vector3(-0.3f, -0.6f, 0f), new Vector3(-0.5f, -1.6f, -0.4f), 0.12f, light, light);
        }

        return b.Build();
    }

    /// <summary>The core's hatch, facing up (+Y): sealed (frame 0), or open with the glowing core pulsing (1, 2).</summary>
    public static MeshData SpiderCoreMesh(int frame)
    {
        var b = new MeshBuilder();
        if (frame == 0)
        {
            // Two armoured half-domes closed over it, a blue seam between.
            foreach (float side in new[] { -1f, 1f })
            {
                AddOrientedBox(b, new Vector3(side * 0.95f, 0.25f, 0f), new Vector3(0.9f, 0f, 0f), new Vector3(0f, 0.3f, 0f), new Vector3(0f, 0f, 1.7f),
                    SpiderBlack, SpiderBlackSheen);
            }

            b.AddBox(new Vector3(-0.08f, 0.2f, -1.6f), new Vector3(0.08f, 0.6f, 1.6f), SpiderBlueLight);
            return b.Build();
        }

        Vector4 hot = frame == 1 ? Palette.Glow(1f, 0.6f, 0.1f) : Palette.Glow(1f, 0.95f, 0.55f);
        Vector4 warm = frame == 1 ? Palette.Glow(1f, 0.35f, 0.05f) : Palette.Glow(1f, 0.7f, 0.2f);

        // Hatch halves swung up and out to the sides.
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 tall = Vector3.Normalize(new Vector3(side * 0.35f, 1f, 0f));
            Vector3 thick = new(tall.Y * side, -tall.X * side, 0f);
            AddOrientedBox(b, new Vector3(side * 2.2f, 0.9f, 0f), thick * 0.15f, tall * 0.9f, new Vector3(0f, 0f, 1.7f),
                SpiderBlack, SpiderBlackSheen);
        }

        // Rim and the glowing core.
        AddOrientedBox(b, new Vector3(0f, 0.1f, 0f), new Vector3(1.8f, 0f, 0f), new Vector3(0f, 0.15f, 0f), new Vector3(0f, 0f, 1.8f), SpiderJoint);
        EnemyMeshes.AddOctahedron(b, new Vector3(0f, 0.9f, 0f), new Vector3(1.5f, 1.3f, 1.5f), hot, warm);
        return b.Build();
    }

    /// <summary>A broken-off chunk of blue armour with a black top (debris when it crashes or blows up).</summary>
    public static MeshData SpiderArmourChunk()
    {
        var b = new MeshBuilder();
        AddOrientedBox(b, Vector3.Zero, new Vector3(1.2f, 0.2f, 0.1f), new Vector3(-0.15f, 0.6f, 0.1f), new Vector3(0.2f, 0f, 0.9f), SpiderBlue, SpiderBlack);
        AddSpike(b, new Vector3(0.4f, 0.3f, 0f), new Vector3(1.6f, 1.1f, 0.4f), 0.3f, SpiderJoint, SpiderBlack);
        return b.Build();
    }

    /// <summary>
    /// A faceted ellipsoid: black where it faces up, blue round the sides, darker blue underneath (alternating shades
    /// so the facets read).
    /// </summary>
    private static void AddCarapace(MeshBuilder b, Vector3 centre, Vector3 radii)
    {
        const int Around = 10, Rings = 5;
        Vector3 P(int ring, int around)
        {
            float lat = -MathF.PI / 2f + (ring * MathF.PI / Rings);
            float lon = (around * MathF.Tau / Around) + (MathF.PI / Around);
            return centre + new Vector3(MathF.Cos(lat) * MathF.Cos(lon) * radii.X, MathF.Sin(lat) * radii.Y, MathF.Cos(lat) * MathF.Sin(lon) * radii.Z);
        }

        for (int ring = 0; ring < Rings; ring++)
        {
            for (int around = 0; around < Around; around++)
            {
                Vector3 p0 = P(ring, around), p1 = P(ring, around + 1), p2 = P(ring + 1, around + 1), p3 = P(ring + 1, around);
                Vector3 mid = (p0 + p1 + p2 + p3) * 0.25f;
                Vector3 outward = mid - centre;
                float up = Vector3.Normalize(new Vector3(outward.X / radii.X, outward.Y / radii.Y, outward.Z / radii.Z)).Y;
                bool shade = ((ring + around) & 1) == 0;
                Vector4 colour = up > 0.5f ? (shade ? SpiderBlack : SpiderBlackSheen)
                    : up > -0.35f ? (shade ? SpiderBlue : SpiderBlueLight)
                    : SpiderBlueDark;
                b.AddQuadFacing(p0, p1, p2, p3, colour, outward);
            }
        }
    }

    /// <summary>A square-section leg segment in the XY plane from <paramref name="from"/> to <paramref name="to"/>, black on top.</summary>
    private static void AddLegSegment(MeshBuilder b, Vector3 from, Vector3 to, float halfWidth, Vector4 colour)
    {
        Vector3 axis = (to - from) * 0.5f;
        Vector3 up = Vector3.Normalize(Vector3.Cross(Vector3.UnitZ, Vector3.Normalize(axis)));
        if (up.Y < 0f)
        {
            up = -up;
        }

        AddOrientedBox(b, (from + to) * 0.5f, axis, up * halfWidth, Vector3.UnitZ * halfWidth, colour, SpiderBlack);
    }
}
