using System.Numerics;
using PolyGunner.Engine.Rendering;

namespace PolyGunner.Game.Meshes;

/// <summary>
/// Code-defined low-poly ships. Ships point down -Z (away from a chase camera), +Y up.
/// Roughly 2.8 units nose-to-tail and 3 units wingtip-to-wingtip.
/// </summary>
public static class ShipMeshes
{
    private static readonly Vector4 _canopy = Palette.Glow(0.35f, 0.85f, 1.0f);
    private static readonly Vector4 _engine = Palette.Glow(1.0f, 0.55f, 0.1f);

    /// <summary>Paint scheme for the fighter.</summary>
    /// <param name="Hull">Main upper surfaces.</param>
    /// <param name="HullDark">Underside.</param>
    /// <param name="Accent">Spine, wingtip panels and fins.</param>
    public readonly record struct Livery(Vector4 Hull, Vector4 HullDark, Vector4 Accent);

    /// <summary>Grizz's ship: silver with blue trim.</summary>
    public static Livery PlayerLivery { get; } = new(Palette.Hex(0xC8CCD6), Palette.Hex(0x7A8090), Palette.Hex(0x2F62E0));

    /// <summary>Lizzie: green with blue trim.</summary>
    public static Livery LizzieLivery { get; } = new(Palette.Hex(0x7CC87A), Palette.Hex(0x3E6A44), Palette.Hex(0x3878D8));

    /// <summary>Pedro: pink with brown trim.</summary>
    public static Livery PedroLivery { get; } = new(Palette.Hex(0xE8B0B0), Palette.Hex(0x8A6060), Palette.Hex(0x8A5A3A));

    /// <summary>Maive: tan with orange trim.</summary>
    public static Livery MaiveLivery { get; } = new(Palette.Hex(0xC49A6C), Palette.Hex(0x6A4A30), Palette.Hex(0xE07020));

    /// <summary>Sable: slate grey with a gold accent.</summary>
    public static Livery SableLivery { get; } = new(Palette.Hex(0x6E7884), Palette.Hex(0x3C424C), Palette.Hex(0xE0B040));

    /// <summary>Rook: black with a red accent.</summary>
    public static Livery RookLivery { get; } = new(Palette.Hex(0x34343C), Palette.Hex(0x1C1C22), Palette.Hex(0xE02828));

    /// <summary>Brock: olive with a white accent.</summary>
    public static Livery BrockLivery { get; } = new(Palette.Hex(0x707A40), Palette.Hex(0x3E4426), Palette.Hex(0xF0F0EA));

    /// <summary>Rivet: orange with a teal accent.</summary>
    public static Livery RivetLivery { get; } = new(Palette.Hex(0xE88A30), Palette.Hex(0x8A4A1A), Palette.Hex(0x20B0A8));

    /// <summary>The Corsair's own paint: red and white, with the pilot's accent on the fins.</summary>
    private static readonly Vector4 _corsairRed = Palette.Hex(0xD02830);
    private static readonly Vector4 _corsairWhite = Palette.Hex(0xE8E8EC);
    private static readonly Vector4 _corsairDark = Palette.Hex(0x7A1A20);
    private static readonly Vector4 _corsairCanopy = Palette.Hex(0x16161C);

    /// <summary>
    /// The Corsair, an original design: a long arrowhead fuselage, forward-swept main wings, twin tail booms with
    /// small canted fins and a raised black canopy. Red and white; only the fins carry the pilot's accent colour.
    /// </summary>
    public static MeshData Corsair(Livery? livery = null)
    {
        Vector4 accent = (livery ?? PlayerLivery).Accent;
        var b = new MeshBuilder();

        // ---- Fuselage: a long arrowhead ---------------------------------------------------
        Vector3 nose = new(0f, 0f, -1.85f);
        Vector3 canopyFront = new(0f, 0.2f, -0.75f);
        Vector3 canopyTop = new(0f, 0.42f, -0.25f);
        Vector3 spineRear = new(0f, 0.18f, 0.7f);
        Vector3 belly = new(0f, -0.22f, 0f);
        Vector3 midL = new(-0.3f, 0f, -0.25f), midR = new(0.3f, 0f, -0.25f);
        Vector3 rearL = new(-0.22f, 0f, 0.7f), rearR = new(0.22f, 0f, 0.7f);
        Vector3 centre = new(0f, 0.02f, -0.1f);

        void Hull(Vector3 a, Vector3 c, Vector3 d, Vector4 colour) =>
            b.AddTriangleFacing(a, c, d, colour, ((a + c + d) / 3f) - centre);

        Hull(nose, midL, canopyFront, _corsairRed);
        Hull(nose, canopyFront, midR, _corsairRed);
        Hull(canopyFront, midL, canopyTop, _corsairCanopy);
        Hull(canopyFront, canopyTop, midR, _corsairCanopy);
        Hull(canopyTop, midL, rearL, _corsairWhite);
        Hull(canopyTop, rearR, midR, _corsairWhite);
        Hull(canopyTop, rearL, spineRear, _corsairRed);
        Hull(canopyTop, spineRear, rearR, _corsairRed);

        Hull(nose, belly, midL, _corsairDark);
        Hull(nose, midR, belly, _corsairDark);
        Hull(belly, rearL, midL, _corsairDark);
        Hull(belly, midR, rearR, _corsairDark);

        b.AddTriangleFacing(rearL, rearR, spineRear, _engine, Vector3.UnitZ);
        b.AddTriangleFacing(rearL, belly, rearR, _corsairDark, new Vector3(0f, -0.5f, 1f));

        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 M(float x, float y, float z) => new(x * side, y, z);

            // ---- Forward-swept wing: the root sits aft, the tip reaches forward ---------------
            Vector3 rootFront = M(0.28f, 0f, -0.05f);
            Vector3 rootRear = M(0.24f, 0f, 0.6f);
            Vector3 ridge = M(0.62f, 0.06f, 0.2f);
            Vector3 underRidge = M(0.62f, -0.05f, 0.2f);
            Vector3 tipFront = M(1.45f, -0.05f, -0.45f);
            Vector3 tipRear = M(1.5f, -0.05f, -0.15f);

            b.AddTriangleFacing(rootFront, tipFront, ridge, _corsairWhite, Vector3.UnitY);
            b.AddTriangleFacing(ridge, tipFront, tipRear, _corsairRed, Vector3.UnitY);
            b.AddTriangleFacing(ridge, tipRear, rootRear, _corsairWhite, Vector3.UnitY);
            b.AddTriangleFacing(rootFront, ridge, rootRear, _corsairWhite, M(1f, 1f, 0f));

            b.AddTriangleFacing(rootFront, underRidge, tipFront, _corsairDark, -Vector3.UnitY);
            b.AddTriangleFacing(underRidge, tipRear, tipFront, _corsairDark, -Vector3.UnitY);
            b.AddTriangleFacing(underRidge, rootRear, tipRear, _corsairDark, -Vector3.UnitY);
            b.AddTriangleFacing(rootFront, rootRear, underRidge, _corsairDark, M(1f, -1f, 0f));

            // ---- Tail boom: a slim four-sided rod from mid-wing back past the tail ---------------
            const float w = 0.06f;
            float bx = 0.62f;
            Vector3 f0 = M(bx - w, w, 0.05f), f1 = M(bx + w, w, 0.05f), f2 = M(bx + w, -w, 0.05f), f3 = M(bx - w, -w, 0.05f);
            Vector3 r0 = M(bx - w, w, 1.05f), r1 = M(bx + w, w, 1.05f), r2 = M(bx + w, -w, 1.05f), r3 = M(bx - w, -w, 1.05f);
            b.AddQuadFacing(f0, f1, r1, r0, _corsairWhite, Vector3.UnitY);
            b.AddQuadFacing(f3, f2, r2, r3, _corsairDark, -Vector3.UnitY);
            b.AddQuadFacing(f1, f2, r2, r1, _corsairRed, M(1f, 0f, 0f));
            b.AddQuadFacing(f0, f3, r3, r0, _corsairRed, M(-1f, 0f, 0f));
            b.AddQuadFacing(r0, r1, r2, r3, _engine, Vector3.UnitZ);

            // ---- Small canted fin on each boom, leaning outward: pilot accent ----------------------
            Vector3 finFront = M(bx, w, 0.6f);
            Vector3 finRear = M(bx, w, 1.05f);
            Vector3 finTop = M(bx + 0.22f, 0.5f, 1.1f);
            b.AddTriangleFacing(finFront, finRear, finTop, accent, M(1f, -0.4f, 0f));
            b.AddTriangleFacing(finFront, finRear, finTop, accent, M(-1f, 0.4f, 0f));
        }

        return b.Build();
    }

    /// <summary>The mesh for a ship class in a pilot's livery.</summary>
    public static MeshData ForClass(Data.ShipClass shipClass, Livery livery) =>
        shipClass == Data.ShipClass.Corsair ? Corsair(livery) : PlayerFighter(livery);

    /// <summary>
    /// The squad's fighter: a dart fuselage with swept wings that dip down at the tips and twin tail fins.
    /// About 40 triangles - well inside a retro polygon budget. Wingmates fly the same ship in their own colours.
    /// </summary>
    public static MeshData PlayerFighter(Livery? livery = null)
    {
        Livery paint = livery ?? PlayerLivery;
        Vector4 hull = paint.Hull;
        Vector4 hullDark = paint.HullDark;
        Vector4 accent = paint.Accent;

        var b = new MeshBuilder();

        // ---- Fuselage -------------------------------------------------------------
        Vector3 nose = new(0f, 0f, -1.5f);
        Vector3 canopyTop = new(0f, 0.32f, -0.15f);
        Vector3 spineRear = new(0f, 0.2f, 0.75f);
        Vector3 belly = new(0f, -0.2f, 0.15f);
        Vector3 midL = new(-0.32f, 0f, -0.1f), midR = new(0.32f, 0f, -0.1f);
        Vector3 rearL = new(-0.26f, 0f, 0.75f), rearR = new(0.26f, 0f, 0.75f);
        Vector3 centre = new(0f, 0f, 0f);

        // Each face is oriented away from the fuselage centre.
        void Hull(Vector3 a, Vector3 c, Vector3 d, Vector4 colour) =>
            b.AddTriangleFacing(a, c, d, colour, ((a + c + d) / 3f) - centre);

        Hull(nose, midL, canopyTop, _canopy);
        Hull(nose, canopyTop, midR, _canopy);
        Hull(canopyTop, midL, rearL, hull);
        Hull(canopyTop, rearR, midR, hull);
        Hull(canopyTop, rearL, spineRear, accent);
        Hull(canopyTop, spineRear, rearR, accent);

        Hull(nose, belly, midL, hullDark);
        Hull(nose, midR, belly, hullDark);
        Hull(belly, rearL, midL, hullDark);
        Hull(belly, midR, rearR, hullDark);

        // Tail cap with an engine glow.
        b.AddTriangleFacing(rearL, rearR, spineRear, _engine, Vector3.UnitZ);
        b.AddTriangleFacing(rearL, belly, rearR, hullDark, new Vector3(0f, -0.5f, 1f));

        // ---- Wings and fins, mirrored --------------------------------------------
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 M(float x, float y, float z) => new(x * side, y, z);

            // Wing: root edge along the fuselage, tip swept back and dipped down.
            Vector3 rootFront = M(0.3f, 0f, -0.05f);
            Vector3 rootRear = M(0.26f, 0f, 0.65f);
            Vector3 ridge = M(0.55f, 0.07f, 0.3f);
            Vector3 underRidge = M(0.55f, -0.05f, 0.3f);
            Vector3 tipFront = M(1.5f, -0.22f, 0.4f);
            Vector3 tipRear = M(1.55f, -0.22f, 0.7f);

            // Top surface
            b.AddTriangleFacing(rootFront, tipFront, ridge, hull, Vector3.UnitY);
            b.AddTriangleFacing(ridge, tipFront, tipRear, accent, Vector3.UnitY);
            b.AddTriangleFacing(ridge, tipRear, rootRear, hull, Vector3.UnitY);
            b.AddTriangleFacing(rootFront, ridge, rootRear, hull, M(1f, 1f, 0f));

            // Under surface
            b.AddTriangleFacing(rootFront, underRidge, tipFront, hullDark, -Vector3.UnitY);
            b.AddTriangleFacing(underRidge, tipRear, tipFront, hullDark, -Vector3.UnitY);
            b.AddTriangleFacing(underRidge, rootRear, tipRear, hullDark, -Vector3.UnitY);
            b.AddTriangleFacing(rootFront, rootRear, underRidge, hullDark, M(1f, -1f, 0f));
            // Top and under fans share the outline edges, so the wing is a closed (if knife-edged) solid.

            // Tail fin: a thin blade, both faces.
            Vector3 finFront = M(0.14f, 0.12f, 0.3f);
            Vector3 finRear = M(0.2f, 0.15f, 0.75f);
            Vector3 finTop = M(0.36f, 0.62f, 0.9f);
            b.AddTriangleFacing(finFront, finRear, finTop, accent, M(1f, 0f, 0f));
            b.AddTriangleFacing(finFront, finRear, finTop, accent, M(-1f, 0f, 0f));
        }

        return b.Build();
    }
}
