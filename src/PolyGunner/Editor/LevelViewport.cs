using System.Numerics;
using ImGuiNET;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Crew;
using PolyGunner.Game.Data;
using PolyGunner.Game.Editing;
using PolyGunner.Game.Enemies;
using PolyGunner.Game.Flight;
using PolyGunner.Game.Meshes;
using PolyGunner.Game.World;
using Silk.NET.OpenGL;

namespace PolyGunner.Editor;

/// <summary>What the last click in the viewport was about, so Del knows what to delete.</summary>
internal enum ViewportFocus
{
    Items,
    RailPoint,
}

/// <summary>
/// The level editor's main view: the straightened rail in an oblique projection with the game's own meshes,
/// rulers, the screen-box tunnel and item markers, plus the overview strip along the bottom and three insets
/// (plan view of the real rail, front view of the box at the cursor, and the pilot's-eye preview).
/// </summary>
internal sealed class LevelViewport : IDisposable
{
    private const float OverviewHeight = 40f;
    private const float RulerHeight = 28f;
    private const float PickRadius = 14f;
    private const float EnemyScale = 2f;
    private const float CrewY = 12.5f;
    private const float AssistY = 15.5f;
    private const float BossY = 18f;
    private const float RingY = 0.75f;
    private const float RingRadius = 9.5f;
    private const float PreviewRebuildSeconds = 0.25f;
    private const float PreviewMinDistance = 30f;
    private static readonly Vector2 _planSize = new(250f, 180f);
    private static readonly Vector2 _frontSize = new(220f, 170f);
    private static readonly Vector2 _pilotSize = new(320f, 240f);
    private static readonly SceneLighting _lighting = new(new Vector3(-0.35f, -1f, -0.55f), 0.45f);
    private static readonly SceneLighting _pilotLighting = new(new Vector3(-0.4f, -1f, -0.35f), 0.35f);

    private readonly GL _gl;
    private readonly EditorMeshes _meshes;
    private readonly RenderTexture _target;
    private readonly RenderTexture _preview;
    private readonly List<Mesh> _levelMeshes = [];
    private readonly RetroSettings _retro = new();

    // ---- Caches, rebuilt when the document changes -------------------------------------------------
    private int _cacheRevision = -1;
    private string? _cacheLevel;
    private RailPath? _rail;
    private Mesh? _groundStrip;
    private EnvironmentRenderer? _previewEnvironment;
    private PropField? _previewProps;
    private int _previewRevision = -1;
    private float _previewRebuildTimer;
    private float _time;

    // ---- Interaction ------------------------------------------------------------------------------------
    private enum DragMode
    {
        None,
        Move,
        BoxSelect,
        Cursor,
        Pan,
        Overview,
        RailPoint,
        FrontBox,
    }

    private DragMode _drag;
    private Vector2 _dragStart;
    private float _dragPressAt;
    private float _dragApplied;
    private Vector2 _frontApplied;
    private int _railPoint = -1;

    public LevelViewport(GL gl, EditorMeshes meshes)
    {
        _gl = gl;
        _meshes = meshes;
        _target = new RenderTexture(gl);
        _preview = new RenderTexture(gl);
    }

    /// <summary>The straightened view (scroll and zoom).</summary>
    public StraightView View { get; } = new();

    /// <summary>The palette item being placed, if any.</summary>
    public PaletteItem? Tool { get; set; }

    public bool ShowPlan { get; set; } = true;

    public bool ShowFront { get; set; } = true;

    public bool ShowPilotsEye { get; set; } = true;

    /// <summary>What Del should act on.</summary>
    public ViewportFocus Focus { get; private set; }

    /// <summary>The rail control point selected in the plan inset, or -1.</summary>
    public int SelectedRailPoint => _railPoint;

    /// <summary>The rail of the open level (for stats).</summary>
    public RailPath? Rail => _rail;

    /// <summary>Deletes the selected rail control point (keeping at least two).</summary>
    public void DeleteRailPoint(EditorDocument doc)
    {
        if (doc.Level is not { } level || _railPoint < 0 || _railPoint >= level.Rail.ControlPoints.Count || level.Rail.ControlPoints.Count <= 2)
        {
            return;
        }

        int index = _railPoint;
        doc.Edit("rail.delete", false, _ => level.Rail.ControlPoints.RemoveAt(index));
        _railPoint = -1;
    }

    /// <summary>Draws the view, overlays, insets and overview strip into the current ImGui window, and handles the mouse.</summary>
    public void Draw(EditorDocument doc, RenderContext context, float deltaSeconds)
    {
        _time += deltaSeconds;
        Vector2 origin = ImGui.GetCursorScreenPos();
        Vector2 avail = ImGui.GetContentRegionAvail();
        if (doc.Level is not { } level || avail.X < 50f || avail.Y < OverviewHeight + 80f)
        {
            ImGui.TextDisabled(doc.Level is null ? "No level open. Add one in the Campaign panel." : string.Empty);
            return;
        }

        EnsureCache(doc, level);
        var size = new Vector2(MathF.Floor(avail.X), MathF.Floor(avail.Y - OverviewHeight - 4f));
        View.Size = size;

        RenderStraight(doc, level, context, size);

        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        draw.AddImage((IntPtr)_target.Texture, origin, origin + size, new Vector2(0f, 1f), new Vector2(1f, 0f));
        ImGui.SetCursorScreenPos(origin);
        ImGui.InvisibleButton("##straight", size, ImGuiButtonFlags.MouseButtonLeft | ImGuiButtonFlags.MouseButtonMiddle | ImGuiButtonFlags.MouseButtonRight);
        bool hovered = ImGui.IsItemHovered();

        draw.PushClipRect(origin, origin + size, true);
        DrawOverlay(doc, level, draw, origin, size);

        // Insets: their own mouse handling comes first, so the main view ignores clicks on them.
        bool overInset = false;
        var planMin = new Vector2(origin.X + size.X - _planSize.X - 8f, origin.Y + RulerHeight + 8f);
        var frontMin = new Vector2(origin.X + size.X - _frontSize.X - 8f, origin.Y + size.Y - _frontSize.Y - 8f);
        var pilotMin = new Vector2(origin.X + 8f, origin.Y + size.Y - _pilotSize.Y - 8f);
        if (ShowPlan)
        {
            overInset |= DrawPlanInset(doc, level, draw, planMin, _planSize, hovered);
        }

        if (ShowFront)
        {
            overInset |= DrawFrontInset(doc, level, draw, frontMin, _frontSize, hovered);
        }

        if (ShowPilotsEye)
        {
            overInset |= DrawPilotsEye(doc, level, context, draw, pilotMin, _pilotSize, deltaSeconds);
        }

        HandleMouse(doc, level, origin, hovered && !overInset);
        draw.PopClipRect();

        // ---- Overview strip --------------------------------------------------------------------------
        var stripMin = new Vector2(origin.X, origin.Y + size.Y + 4f);
        ImGui.SetCursorScreenPos(stripMin);
        ImGui.InvisibleButton("##overview", new Vector2(size.X, OverviewHeight));
        DrawOverview(doc, level, draw, stripMin, new Vector2(size.X, OverviewHeight));
    }

    /// <summary>Scrolls so <paramref name="at"/> is in view (validation jumps, play-test return).</summary>
    public void Reveal(float at)
    {
        if (at < View.Start + (View.UnitsAcross * 0.1f) || at > View.End - (View.UnitsAcross * 0.1f))
        {
            View.CentreOn(at);
        }
    }

    public void Dispose()
    {
        DisposeLevelMeshes();
        _previewEnvironment?.Dispose();
        _target.Dispose();
        _preview.Dispose();
    }

    // ================================================================================================
    // Caches
    // ================================================================================================

    private void EnsureCache(EditorDocument doc, LevelFile level)
    {
        if (_cacheRevision == doc.Revision && _cacheLevel == level.Id)
        {
            return;
        }

        bool newLevel = _cacheLevel != level.Id;
        _cacheRevision = doc.Revision;
        _cacheLevel = level.Id;
        _rail = LevelBuilder.BuildRail(level);
        DisposeLevelMeshes();

        if (level.Environment.Ground.Mode == GroundMode.Planet)
        {
            _groundStrip = Mesh.Upload(_gl, GroundStrip(level, _rail));
            _levelMeshes.Add(_groundStrip);
        }

        if (newLevel)
        {
            View.Start = MathF.Max(-40f, doc.Cursor - 40f);
            View.CentreY = 2f;
            _railPoint = -1;
            _previewEnvironment?.Dispose();
            _previewEnvironment = null;
            _previewRevision = -1;
        }
    }

    /// <summary>The ground under the rail, unrolled: a strip following the rail's height, banded every 50 units.</summary>
    private static MeshData GroundStrip(LevelFile level, RailPath rail)
    {
        Vector4[] colours = GroundMeshes.Colours(level.Environment.Ground.Colours);
        var b = new MeshBuilder();
        const float step = 10f, halfWidth = 32f, skirt = 3f;
        for (float d = 0f; d < rail.Length; d += step)
        {
            float d1 = MathF.Min(rail.Length, d + step);
            float y0 = RailSpace.GroundY(rail, d), y1 = RailSpace.GroundY(rail, d1);
            Vector4 colour = colours[(int)(d / 50f) % 2];
            b.AddQuadFacing(new Vector3(d, y0, -halfWidth), new Vector3(d1, y1, -halfWidth), new Vector3(d1, y1, halfWidth), new Vector3(d, y0, halfWidth), colour, Vector3.UnitY);
            b.AddQuadFacing(new Vector3(d, y0, halfWidth), new Vector3(d1, y1, halfWidth), new Vector3(d1, y1 - skirt, halfWidth), new Vector3(d, y0 - skirt, halfWidth), (colour * 0.8f) with { W = 1f }, Vector3.UnitZ);
        }

        return b.Build();
    }

    private void DisposeLevelMeshes()
    {
        foreach (Mesh mesh in _levelMeshes)
        {
            mesh.Dispose();
        }

        _levelMeshes.Clear();
        _groundStrip = null;
    }

    // ================================================================================================
    // 3D: the straightened rail
    // ================================================================================================

    private void RenderStraight(EditorDocument doc, LevelFile level, RenderContext context, Vector2 size)
    {
        _target.EnsureSize((int)size.X, (int)size.Y);
        Vector3 background = level.Environment.Sky.Mode == SkyMode.Off ? new Vector3(0.03f, 0.03f, 0.06f) : new Vector3(0.16f, 0.18f, 0.22f);
        _target.Begin(background);

        FlatRenderer flat = context.Flat;
        flat.Begin(View.View, View.Projection, Vector3.Zero, size, _lighting, 0, false);
        ShipClass shipClass = doc.Campaign.Info.Settings.ShipClass;
        SquadSetup squad = SquadSetup.From(doc.Campaign.Info.Settings);
        Mesh leadShip = _meshes.Ship(shipClass, new PilotId(doc.Campaign.Info.Settings.LeadPilot));

        if (_groundStrip is not null)
        {
            flat.Draw(_groundStrip, Matrix4x4.Identity);
        }

        float from = View.Start - 60f, to = View.End + 60f;
        PlacementsData p = level.Placements;
        bool hasGround = level.Environment.Ground.Mode == GroundMode.Planet;

        foreach (PropPlacement prop in p.Props)
        {
            if (prop.At >= from && prop.At <= to)
            {
                flat.Draw(_meshes.Prop(prop), PropModel(prop, hasGround));
            }
        }

        foreach (WavePlacement wave in p.Waves)
        {
            if (wave.At < from - 200f || wave.At > to)
            {
                continue;
            }

            for (int i = 0; i < Math.Clamp(wave.Count, 1, 24); i++)
            {
                Vector3 position = WaveMember(wave, i);
                flat.Draw(_meshes.Enemy(wave.Kind), Matrix4x4.CreateScale(EnemyScale) * StraightView.FacingThePlayer * Matrix4x4.CreateTranslation(position));
            }
        }

        foreach (TailPlacement tail in p.Tails.Where(t => t.At >= from && t.At <= to))
        {
            for (int i = 0; i < Math.Clamp(tail.Count, 1, 8); i++)
            {
                var position = new Vector3(tail.At - (i * 6f), tail.Offset.Y + (i * tail.Step.Y), tail.Offset.X + (i * tail.Step.X));
                flat.Draw(_meshes.Enemy(EnemyKind.Chaser), Matrix4x4.CreateScale(EnemyScale) * StraightView.FacingAlongRail * Matrix4x4.CreateTranslation(position));
            }
        }

        foreach (CrewEventPlacement crew in p.CrewEvents.Where(c => c.At >= from && c.At <= to))
        {
            Mesh mesh = _meshes.Ship(shipClass, squad.Resolve(new PilotId(crew.Who ?? string.Empty)));
            flat.Draw(mesh, Matrix4x4.CreateScale(2.2f) * StraightView.FacingAlongRail * Matrix4x4.CreateTranslation(crew.At, CrewY, 0f));
        }

        Matrix4x4 ringSpin = Matrix4x4.CreateRotationZ(_time * 0.5f) * StraightView.FacingAlongRail;
        if (p.Checkpoints.Midway is { } midway && midway >= from && midway <= to)
        {
            flat.Draw(_meshes.MidwayRing, ringSpin * Matrix4x4.CreateTranslation(midway, RingY, 0f));
        }

        if (p.Checkpoints.PreBoss is { } preBoss && preBoss >= from && preBoss <= to)
        {
            flat.Draw(_meshes.PreBossRing, ringSpin * Matrix4x4.CreateTranslation(preBoss, RingY, 0f));
        }

        // The goal has no gate (the overlay marks it); with a boss, the station waits just past it.
        float goal = p.Checkpoints.Goal;
        if (BossCatalog.HasBoss(level.Boss) && goal + 80f >= from && goal <= to)
        {
            flat.Draw(_meshes.Enemy(BossCatalog.PreviewKind(level.Boss)), StraightView.FacingThePlayer * Matrix4x4.CreateTranslation(goal + 80f, 4f, 0f));
        }

        // The player at the cursor, so the scale of everything reads at a glance.
        flat.Draw(leadShip, Matrix4x4.CreateScale(1.5f) * StraightView.FacingAlongRail * Matrix4x4.CreateTranslation(doc.Cursor, 2f, 0f));

        _target.End((int)context.TargetSize.X, (int)context.TargetSize.Y);
    }

    private Matrix4x4 PropModel(PropPlacement prop, bool hasGround)
    {
        Vector3 size = LevelBuilder.DefaultSize(prop.Kind) * prop.Scale.ToVector3();
        if (prop.Kind == PropPlacementKind.LavaPlume)
        {
            size.Z = size.X; // a round column: its size is (radius, height)
        }

        Vector3 position = PropBase(prop, hasGround);
        if (prop.Kind == PropPlacementKind.Station)
        {
            // One long tunnel from the entrance (its sections follow the rail in the game), centred on the opening.
            size.Z = MathF.Max(LevelBuilder.StationSection * 3f, size.Z);
            position.X += size.Z * 0.5f;
            position.Y = prop.Y + Placements.MidBoxY; // box-centred, like the game's sections
        }

        return Matrix4x4.CreateScale(size) * Matrix4x4.CreateRotationY(prop.Yaw * MathF.PI / 180f) * StraightView.FacingAlongRail * Matrix4x4.CreateTranslation(position);
    }

    /// <summary>Where a prop's origin sits in straight space (matches <see cref="LevelBuilder.ToProp"/>).</summary>
    private Vector3 PropBase(PropPlacement prop, bool hasGround)
    {
        bool centred = PropPlacementKinds.IsBoxCentred(prop.Kind);
        float y = !centred && hasGround && _rail is not null
            ? RailSpace.GroundY(_rail, prop.At) + prop.Y
            : prop.Y;
        return new Vector3(prop.At, y, prop.X);
    }

    private static Vector3 WaveMember(WavePlacement wave, int i) =>
        new(wave.At + (i * wave.AheadStep), wave.Offset.Y + (i * wave.Step.Y), wave.Offset.X + (i * wave.Step.X));

    // ================================================================================================
    // Overlay: rulers, box tunnel, markers, selection
    // ================================================================================================

    /// <summary>The straight-space point used to pick and label an item.</summary>
    private Vector3 Anchor(LevelFile level, PlacementRef item)
    {
        PlacementsData p = level.Placements;
        bool hasGround = level.Environment.Ground.Mode == GroundMode.Planet;
        switch (item.Kind)
        {
            case PlacementKind.Prop:
            {
                PropPlacement prop = p.Props[item.Index];
                Vector3 basePosition = PropBase(prop, hasGround);
                float half = PropPlacementKinds.IsBoxCentred(prop.Kind)
                    ? 0f
                    : LevelBuilder.DefaultSize(prop.Kind).Y * prop.Scale.Y * 0.5f;
                return basePosition + new Vector3(0f, half, 0f);
            }

            case PlacementKind.Wave:
                return WaveMember(p.Waves[item.Index], 0);
            case PlacementKind.Tail:
                return new Vector3(p.Tails[item.Index].At, p.Tails[item.Index].Offset.Y, p.Tails[item.Index].Offset.X);
            case PlacementKind.CrewEvent:
                return new Vector3(p.CrewEvents[item.Index].At, CrewY, 0f);
            case PlacementKind.Assist:
                return new Vector3(p.Assists[item.Index].At, AssistY, 0f);
            case PlacementKind.ScatterZone:
                return new Vector3(p.ScatterZones[item.Index].WholeLevel ? 0f : p.ScatterZones[item.Index].At, BossY, 0f);
            case PlacementKind.Midway:
            case PlacementKind.PreBoss:
                return new Vector3(Placements.GetAt(level, item), RingY - RingRadius, 0f);
            default:
                return new Vector3(p.Checkpoints.Goal, RingY - 8.5f, 0f);
        }
    }

    private Vector2 Screen(Vector2 origin, Vector3 straight) => origin + View.ToScreen(straight.X, straight.Y, straight.Z);

    private void DrawOverlay(EditorDocument doc, LevelFile level, ImDrawListPtr draw, Vector2 origin, Vector2 size)
    {
        PlacementsData p = level.Placements;
        float speed = MathF.Max(1f, level.Rail.BaseSpeed);

        // ---- Scatter zones: tinted bands across the full height, labelled with what they put down ------------
        float railLength = _rail?.Length ?? p.Checkpoints.Goal;
        for (int z = 0; z < p.ScatterZones.Count; z++)
        {
            ScatterZone zone = p.ScatterZones[z];
            (float start, float end) = zone.Span(railLength);
            float x0 = origin.X + View.ToScreen(start, 0f).X, x1 = origin.X + View.ToScreen(end, 0f).X;
            if (x1 < origin.X || x0 > origin.X + size.X)
            {
                continue;
            }

            bool armada = zone.Kinds.Contains(ScatterKind.Armada);
            uint fill = zone.WholeLevel ? Col(0.4f, 0.7f, 0.4f, 0.03f) : armada ? Col(0.5f, 0.5f, 0.9f, 0.10f) : Col(0.3f, 0.8f, 0.6f, 0.08f);
            draw.AddRectFilled(new Vector2(x0, origin.Y), new Vector2(x1, origin.Y + size.Y), fill);
            float labelX = MathF.Max(x0, origin.X) + 4f;
            draw.AddText(new Vector2(labelX, origin.Y + RulerHeight + 4f + (z % 3 * 14f)), Col(0.6f, 1f, 0.8f), Placements.ZoneLabel(zone).ToUpperInvariant());
        }

        // ---- The goal: a flag line, and the boss fought past it --------------------------------------------
        float goalX = origin.X + View.ToScreen(p.Checkpoints.Goal, 0f).X;
        if (goalX >= origin.X && goalX <= origin.X + size.X)
        {
            draw.AddLine(new Vector2(goalX, origin.Y), new Vector2(goalX, origin.Y + size.Y), Col(1f, 1f, 1f, 0.6f), 2f);
            string goalLabel = BossCatalog.HasBoss(level.Boss) ? $"GOAL - BOSS: {BossCatalog.NameOf(level.Boss).ToUpperInvariant()}" : "GOAL - LEVEL ENDS";
            draw.AddText(new Vector2(goalX + 4f, origin.Y + size.Y - 34f), Col(1f, 0.5f, 0.4f), goalLabel);
        }

        // ---- Screen-box tunnel ----------------------------------------------------------------------------
        uint tunnel = Col(0.4f, 0.85f, 1f, 0.35f);
        float boxW = 10f, boxLow = -6.5f, boxHigh = 8f;
        (float Y, float L)[] corners = [(boxLow, -boxW), (boxHigh, -boxW), (boxHigh, boxW), (boxLow, boxW)];
        foreach ((float y, float l) in corners)
        {
            draw.AddLine(Screen(origin, new Vector3(View.Start - 50f, y, l)), Screen(origin, new Vector3(View.End + 50f, y, l)), tunnel, 1f);
        }

        float section = View.UnitsAcross > 1200f ? 500f : 100f;
        for (float at = MathF.Floor(View.Start / section) * section; at <= View.End + 50f; at += section)
        {
            for (int c = 0; c < 4; c++)
            {
                (float y0, float l0) = corners[c];
                (float y1, float l1) = corners[(c + 1) % 4];
                draw.AddLine(Screen(origin, new Vector3(at, y0, l0)), Screen(origin, new Vector3(at, y1, l1)), Col(0.4f, 0.85f, 1f, 0.15f), 1f);
            }
        }

        // ---- Crew spans, flags, chevrons, wave discs ------------------------------------------------------
        for (int i = 0; i < p.CrewEvents.Count; i++)
        {
            CrewEventPlacement crew = p.CrewEvents[i];
            Vector2 at = Screen(origin, new Vector3(crew.At, CrewY, 0f));
            bool chase = crew.Kind == CrewEventPlacementKind.Chase;
            uint colour = crew.Kind switch
            {
                CrewEventPlacementKind.Chase => Col(0.3f, 0.9f, 1f),
                CrewEventPlacementKind.Rescue => Col(1f, 0.3f, 0.3f),
                _ => Col(0.8f, 0.8f, 0.8f),
            };

            if (crew.Kind != CrewEventPlacementKind.Intro)
            {
                float seconds = chase ? 14f : 16f;
                Vector2 end = Screen(origin, new Vector3(crew.At + (seconds * speed), CrewY, 0f));
                draw.AddRectFilled(new Vector2(at.X, at.Y - 22f), new Vector2(end.X, at.Y - 18f), colour & 0x80FFFFFFu);
            }

            draw.AddRectFilled(new Vector2(at.X - 8f, at.Y - 34f), new Vector2(at.X + 8f, at.Y - 22f), colour);
            draw.AddText(new Vector2(at.X - 3f, at.Y - 34f), Col(0f, 0f, 0f), WhoTag(crew.Who));
        }

        foreach (AssistPlacement assist in p.Assists)
        {
            Vector2 at = Screen(origin, new Vector3(assist.At, AssistY, 0f));
            draw.AddLine(at, at + new Vector2(0f, 26f), Col(0.8f, 0.8f, 0.8f), 2f);
            draw.AddTriangleFilled(at, at + new Vector2(22f, 6f), at + new Vector2(0f, 12f), Col(0.3f, 0.9f, 0.3f));
            draw.AddText(at + new Vector2(2f, -14f), Col(0.5f, 1f, 0.5f), assist.Who is { Length: > 0 } who ? WhoTag(who) : "ANY");
        }

        foreach (TailPlacement tail in p.Tails)
        {
            Vector2 at = Screen(origin, new Vector3(tail.At, tail.Offset.Y + 4f, tail.Offset.X));
            draw.AddTriangleFilled(at + new Vector2(-14f, 0f), at + new Vector2(0f, -8f), at + new Vector2(0f, 8f), Col(1f, 0.85f, 0.1f));
            draw.AddTriangleFilled(at + new Vector2(-4f, 0f), at + new Vector2(10f, -8f), at + new Vector2(10f, 8f), Col(1f, 0.85f, 0.1f));
        }

        for (int i = 0; i < p.Waves.Count; i++)
        {
            WavePlacement wave = p.Waves[i];
            Vector2 at = Screen(origin, new Vector3(wave.At, boxLow, 0f));
            draw.AddCircleFilled(at, 5f, WaveColour(i), 12);
            if (wave.Count > 1)
            {
                draw.AddText(at + new Vector2(7f, -6f), Col(1f, 1f, 1f, 0.8f), $"x{wave.Count}");
            }
        }

        // ---- Selection and hover -----------------------------------------------------------------------
        foreach (PlacementRef item in doc.Selection.Where(s => Placements.Exists(level, s)))
        {
            Vector2 at = Screen(origin, Anchor(level, item));
            draw.AddCircle(at, PickRadius, Col(1f, 0.9f, 0.2f), 20, 2f);
        }

        if (ImGui.IsItemHovered() && _drag == DragMode.None && Pick(level, origin, ImGui.GetMousePos()) is { } hover)
        {
            Vector2 at = Screen(origin, Anchor(level, hover));
            draw.AddCircle(at, PickRadius, Col(1f, 1f, 1f, 0.6f), 20, 1f);
            ImGui.SetTooltip($"{Placements.Label(level, hover)}  at {Placements.GetAt(level, hover):0}");
        }

        // ---- Cursor ----------------------------------------------------------------------------------------
        float cursorX = origin.X + View.ToScreen(doc.Cursor, 0f).X;
        draw.AddLine(new Vector2(cursorX, origin.Y), new Vector2(cursorX, origin.Y + size.Y), Col(1f, 0.55f, 0.1f, 0.9f), 2f);

        // ---- Rulers -----------------------------------------------------------------------------------------
        draw.AddRectFilled(origin, new Vector2(origin.X + size.X, origin.Y + RulerHeight), Col(0f, 0f, 0f, 0.55f));
        float minor = View.UnitsAcross > 1500f ? 250f : 50f, major = View.UnitsAcross > 1500f ? 1000f : 250f;
        foreach ((float at, bool isMajor) in StraightView.RulerTicks(View.Start, View.End, minor, major))
        {
            float x = origin.X + View.ToScreen(at, 0f).X;
            draw.AddLine(new Vector2(x, origin.Y + RulerHeight - (isMajor ? 10f : 5f)), new Vector2(x, origin.Y + RulerHeight), Col(1f, 1f, 1f, 0.7f), 1f);
            if (isMajor)
            {
                draw.AddText(new Vector2(x + 3f, origin.Y + 1f), Col(1f, 1f, 1f, 0.9f), $"{at:0}");
                draw.AddText(new Vector2(x + 3f, origin.Y + 13f), Col(0.6f, 0.8f, 1f, 0.8f), StraightView.TimeLabel(at, speed));
            }
        }

        draw.AddTriangleFilled(new Vector2(cursorX - 6f, origin.Y), new Vector2(cursorX + 6f, origin.Y), new Vector2(cursorX, origin.Y + 10f), Col(1f, 0.55f, 0.1f));

        // Rail end: everything past it is unreachable.
        if (_rail is not null)
        {
            float endX = origin.X + View.ToScreen(_rail.Length, 0f).X;
            if (endX < origin.X + size.X)
            {
                draw.AddRectFilled(new Vector2(MathF.Max(endX, origin.X), origin.Y + RulerHeight), origin + size, Col(0f, 0f, 0f, 0.45f));
                draw.AddText(new Vector2(endX + 4f, origin.Y + RulerHeight + 4f), Col(1f, 1f, 1f, 0.6f), "END OF RAIL");
            }
        }

        if (Tool is { } tool)
        {
            draw.AddText(new Vector2(origin.X + 8f, origin.Y + RulerHeight + 6f), Col(1f, 0.9f, 0.3f), $"Placing: {tool.Label}  (click to place, right-click or Esc to stop, Alt: no snap)");
        }

        if (_drag == DragMode.BoxSelect)
        {
            Vector2 mouse = ImGui.GetMousePos();
            draw.AddRectFilled(Vector2.Min(_dragStart, mouse), Vector2.Max(_dragStart, mouse), Col(0.4f, 0.7f, 1f, 0.15f));
            draw.AddRect(Vector2.Min(_dragStart, mouse), Vector2.Max(_dragStart, mouse), Col(0.4f, 0.7f, 1f, 0.8f));
        }
    }

    private static uint WaveColour(int index)
    {
        Vector3[] colours = [new(1f, 0.35f, 0.3f), new(1f, 0.6f, 0.2f), new(0.9f, 0.3f, 0.7f), new(0.6f, 0.4f, 1f)];
        Vector3 c = colours[index % colours.Length];
        return Col(c.X, c.Y, c.Z, 0.9f);
    }

    private PlacementRef? Pick(LevelFile level, Vector2 origin, Vector2 mouse)
    {
        PlacementRef? best = null;
        float bestDistance = PickRadius;
        foreach (PlacementRef item in Placements.All(level))
        {
            float at = Placements.GetAt(level, item);
            if (at < View.Start - 100f || at > View.End + 100f)
            {
                continue;
            }

            float distance = Vector2.Distance(Screen(origin, Anchor(level, item)), mouse);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = item;
            }
        }

        return best;
    }

    // ================================================================================================
    // Mouse
    // ================================================================================================

    private void HandleMouse(EditorDocument doc, LevelFile level, Vector2 origin, bool hovered)
    {
        ImGuiIOPtr io = ImGui.GetIO();
        Vector2 mouse = ImGui.GetMousePos();
        float length = _rail?.Length ?? 1000f;
        float mouseAt = View.DistanceAt(mouse.X - origin.X);

        if (hovered && io.MouseWheel != 0f)
        {
            if (io.KeyCtrl)
            {
                View.Zoom(io.MouseWheel > 0f ? 0.85f : 1f / 0.85f, mouse.X - origin.X);
            }
            else if (io.KeyShift)
            {
                View.CentreY += io.MouseWheel * View.UnitsAcross * 0.03f;
            }
            else
            {
                View.Pan(-io.MouseWheel * View.UnitsAcross * 0.15f, length);
            }
        }

        if (hovered && ImGui.IsMouseClicked(ImGuiMouseButton.Middle))
        {
            _drag = DragMode.Pan;
        }

        if (hovered && ImGui.IsMouseClicked(ImGuiMouseButton.Right))
        {
            Tool = null;
        }

        if (hovered && ImGui.IsMouseClicked(ImGuiMouseButton.Left))
        {
            Focus = ViewportFocus.Items;
            _dragStart = mouse;
            if (mouse.Y - origin.Y < RulerHeight)
            {
                _drag = DragMode.Cursor;
            }
            else if (Tool is { } tool)
            {
                float at = io.KeyAlt ? mouseAt : Placements.Snap(mouseAt);
                doc.Place(tool, at);
            }
            else if (Pick(level, origin, mouse) is { } hit)
            {
                if (io.KeyShift)
                {
                    doc.AddToSelection([hit], toggle: true);
                }
                else if (!doc.Selection.Contains(hit))
                {
                    doc.Select([hit]);
                }

                _drag = doc.Selection.Contains(hit) ? DragMode.Move : DragMode.None;
                _dragPressAt = mouseAt;
                _dragApplied = 0f;
            }
            else
            {
                _drag = DragMode.BoxSelect;
            }
        }

        switch (_drag)
        {
            case DragMode.Pan when ImGui.IsMouseDown(ImGuiMouseButton.Middle):
                View.Pan(-io.MouseDelta.X / View.PixelsPerUnit, length);
                View.CentreY += io.MouseDelta.Y / View.PixelsPerUnit;
                break;

            case DragMode.Cursor when ImGui.IsMouseDown(ImGuiMouseButton.Left):
                doc.Cursor = Math.Clamp(io.KeyAlt ? mouseAt : Placements.Snap(mouseAt), 0f, length);
                break;

            case DragMode.Move when ImGui.IsMouseDown(ImGuiMouseButton.Left):
            {
                float total = mouseAt - _dragPressAt;
                float wanted = io.KeyAlt ? total : Placements.Snap(total);
                float delta = wanted - _dragApplied;
                if (delta != 0f)
                {
                    doc.MoveSelection(delta, continuing: true);
                    _dragApplied = wanted;
                }

                break;
            }

            case DragMode.BoxSelect when ImGui.IsMouseDown(ImGuiMouseButton.Left):
                break;

            case DragMode.BoxSelect:
            {
                // Released: a click on empty space moves the cursor; a drag selects what's inside the box.
                if (Vector2.Distance(_dragStart, mouse) < 4f)
                {
                    doc.Cursor = Math.Clamp(Placements.Snap(View.DistanceAt(_dragStart.X - origin.X)), 0f, length);
                    if (!io.KeyShift)
                    {
                        doc.ClearSelection();
                    }
                }
                else
                {
                    Vector2 min = Vector2.Min(_dragStart, mouse), max = Vector2.Max(_dragStart, mouse);
                    List<PlacementRef> inside = [.. Placements.All(level).Where(item =>
                    {
                        Vector2 s = Screen(origin, Anchor(level, item));
                        return s.X >= min.X && s.X <= max.X && s.Y >= min.Y && s.Y <= max.Y;
                    })];
                    if (io.KeyShift)
                    {
                        doc.AddToSelection(inside);
                    }
                    else
                    {
                        doc.Select(inside);
                    }
                }

                _drag = DragMode.None;
                break;
            }

            case DragMode.Move:
            case DragMode.Pan:
            case DragMode.Cursor:
                doc.EndGesture();
                _drag = DragMode.None;
                break;
        }
    }

    // ================================================================================================
    // Overview strip
    // ================================================================================================

    private void DrawOverview(EditorDocument doc, LevelFile level, ImDrawListPtr draw, Vector2 min, Vector2 size)
    {
        float length = MathF.Max(1f, _rail?.Length ?? 1f);
        float scale = size.X / length;
        draw.AddRectFilled(min, min + size, Col(0.08f, 0.09f, 0.11f));

        void Tick(float at, uint colour, float row)
        {
            float x = min.X + (at * scale);
            draw.AddLine(new Vector2(x, min.Y + 4f + (row * 8f)), new Vector2(x, min.Y + 10f + (row * 8f)), colour, 1f);
        }

        PlacementsData p = level.Placements;
        foreach (PropPlacement prop in p.Props) Tick(prop.At, Col(0.6f, 0.6f, 0.65f), 0);
        foreach (WavePlacement wave in p.Waves) Tick(wave.At, Col(1f, 0.35f, 0.3f), 1);
        foreach (TailPlacement tail in p.Tails) Tick(tail.At, Col(1f, 0.85f, 0.1f), 2);
        foreach (CrewEventPlacement crew in p.CrewEvents) Tick(crew.At, crew.Kind == CrewEventPlacementKind.Rescue ? Col(1f, 0.3f, 0.3f) : Col(0.3f, 0.9f, 1f), 3);
        foreach (AssistPlacement assist in p.Assists) Tick(assist.At, Col(0.3f, 0.9f, 0.3f), 3);
        foreach (ScatterZone zone in p.ScatterZones.Where(z => !z.WholeLevel))
        {
            draw.AddRectFilled(new Vector2(min.X + (zone.At * scale), min.Y), new Vector2(min.X + ((zone.At + zone.Length) * scale), min.Y + size.Y), Col(0.3f, 0.8f, 0.6f, 0.2f));
        }

        void Marker(float? at, uint colour)
        {
            if (at is { } a)
            {
                float x = min.X + (a * scale);
                draw.AddLine(new Vector2(x, min.Y), new Vector2(x, min.Y + size.Y), colour, 2f);
            }
        }

        Marker(p.Checkpoints.Midway, Col(0.4f, 0.8f, 1f));
        Marker(p.Checkpoints.PreBoss, Col(1f, 0.45f, 0.3f));
        Marker(p.Checkpoints.Goal, Col(1f, 1f, 1f));
        Marker(doc.Cursor, Col(1f, 0.55f, 0.1f));

        // The window: what the main view shows. Click or drag to move it.
        var windowMin = new Vector2(min.X + (View.Start * scale), min.Y);
        var windowMax = new Vector2(min.X + (View.End * scale), min.Y + size.Y);
        draw.AddRectFilled(windowMin, windowMax, Col(1f, 1f, 1f, 0.08f));
        draw.AddRect(windowMin, windowMax, Col(1f, 1f, 1f, 0.6f));

        if (ImGui.IsItemActive() && ImGui.IsMouseDown(ImGuiMouseButton.Left))
        {
            float at = (ImGui.GetMousePos().X - min.X) / scale;
            View.CentreOn(Math.Clamp(at, 0f, length));
        }
    }

    // ================================================================================================
    // Plan inset: the real, curved rail from above
    // ================================================================================================

    private bool DrawPlanInset(EditorDocument doc, LevelFile level, ImDrawListPtr draw, Vector2 min, Vector2 size, bool viewHovered)
    {
        List<Vec3> points = level.Rail.ControlPoints;
        if (points.Count < 2 || _rail is null)
        {
            return false;
        }

        Vector2 max = min + size;
        draw.AddRectFilled(min, max, Col(0.05f, 0.06f, 0.08f, 0.92f));
        draw.AddRect(min, max, Col(0.5f, 0.6f, 0.7f, 0.8f));
        draw.AddText(min + new Vector2(4f, 2f), Col(0.7f, 0.8f, 0.9f), "Rail (plan)");

        // Fit the control points into the inset, keeping proportions. Screen up is world -Z (the way the rail runs).
        float minX = points.Min(p => p.X), maxX = points.Max(p => p.X), minZ = points.Min(p => p.Z), maxZ = points.Max(p => p.Z);
        float spanX = MathF.Max(1f, maxX - minX), spanZ = MathF.Max(1f, maxZ - minZ);
        float scale = MathF.Min((size.X - 24f) / spanX, (size.Y - 30f) / spanZ);
        Vector2 centre = min + new Vector2(size.X * 0.5f, (size.Y * 0.5f) + 6f);
        Vector2 ToInset(float x, float z) => centre + new Vector2((x - ((minX + maxX) * 0.5f)) * scale, (z - ((minZ + maxZ) * 0.5f)) * scale);
        (float X, float Z) FromInset(Vector2 s) => (((s.X - centre.X) / scale) + ((minX + maxX) * 0.5f), ((s.Y - centre.Y) / scale) + ((minZ + maxZ) * 0.5f));

        Vector2 previous = default;
        for (float d = 0f; d <= _rail.Length; d += MathF.Max(10f, _rail.Length / 200f))
        {
            Vector3 position = _rail.Evaluate(d).Position;
            Vector2 s = ToInset(position.X, position.Z);
            if (d > 0f)
            {
                draw.AddLine(previous, s, Col(0.4f, 0.85f, 1f, 0.8f), 1.5f);
            }

            previous = s;
        }

        Vector3 cursorPosition = _rail.Evaluate(doc.Cursor).Position;
        draw.AddCircleFilled(ToInset(cursorPosition.X, cursorPosition.Z), 4f, Col(1f, 0.55f, 0.1f));
        Vector3 goalPosition = _rail.Evaluate(level.Placements.Checkpoints.Goal).Position;
        draw.AddCircle(ToInset(goalPosition.X, goalPosition.Z), 5f, Col(1f, 1f, 1f), 12, 1.5f);

        Vector2 mouse = ImGui.GetMousePos();
        bool inside = viewHovered && mouse.X >= min.X && mouse.X <= max.X && mouse.Y >= min.Y && mouse.Y <= max.Y;
        int hoverPoint = -1;
        for (int i = 0; i < points.Count; i++)
        {
            Vector2 s = ToInset(points[i].X, points[i].Z);
            bool selected = i == _railPoint;
            if (inside && Vector2.Distance(s, mouse) < 7f)
            {
                hoverPoint = i;
            }

            draw.AddCircleFilled(s, selected ? 5f : 3.5f, selected ? Col(1f, 0.9f, 0.2f) : i == 0 ? Col(0.3f, 1f, 0.4f) : Col(0.9f, 0.9f, 0.9f));
        }

        if (inside && ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left) && hoverPoint < 0)
        {
            // Insert a point on the nearest segment between control points.
            int best = -1;
            float bestDistance = 10f;
            for (int i = 0; i < points.Count - 1; i++)
            {
                float distance = DistanceToSegment(mouse, ToInset(points[i].X, points[i].Z), ToInset(points[i + 1].X, points[i + 1].Z));
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }

            if (best >= 0)
            {
                (float x, float z) = FromInset(mouse);
                float y = (points[best].Y + points[best + 1].Y) * 0.5f;
                int insertAt = best + 1;
                doc.Edit("rail.insert", false, _ => level.Rail.ControlPoints.Insert(insertAt, new Vec3(x, y, z)));
                _railPoint = insertAt;
                Focus = ViewportFocus.RailPoint;
            }
        }
        else if (inside && ImGui.IsMouseClicked(ImGuiMouseButton.Left))
        {
            _railPoint = hoverPoint;
            Focus = ViewportFocus.RailPoint;
            if (hoverPoint >= 0)
            {
                _drag = DragMode.RailPoint;
            }
        }

        if (_drag == DragMode.RailPoint)
        {
            if (ImGui.IsMouseDown(ImGuiMouseButton.Left) && _railPoint >= 0 && _railPoint < points.Count)
            {
                Vector2 delta = ImGui.GetIO().MouseDelta;
                if (delta != Vector2.Zero)
                {
                    int index = _railPoint;
                    Vec3 point = points[index];
                    doc.Edit("rail.drag", true, _ => level.Rail.ControlPoints[index] = new Vec3(point.X + (delta.X / scale), point.Y, point.Z + (delta.Y / scale)));
                }
            }
            else
            {
                doc.EndGesture();
                _drag = DragMode.None;
            }
        }

        if (inside && hoverPoint >= 0)
        {
            ImGui.SetTooltip($"Rail point {hoverPoint}: drag to move, Del to remove. Double-click the line to add a point.");
        }

        return inside || _drag == DragMode.RailPoint;
    }

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Math.Clamp(Vector2.Dot(p - a, ab) / MathF.Max(1e-4f, ab.LengthSquared()), 0f, 1f);
        return Vector2.Distance(p, a + (ab * t));
    }

    // ================================================================================================
    // Front inset: the screen box at the cursor
    // ================================================================================================

    private bool DrawFrontInset(EditorDocument doc, LevelFile level, ImDrawListPtr draw, Vector2 min, Vector2 size, bool viewHovered)
    {
        const float window = 60f;
        Vector2 max = min + size;
        draw.AddRectFilled(min, max, Col(0.05f, 0.06f, 0.08f, 0.92f));
        draw.AddRect(min, max, Col(0.5f, 0.6f, 0.7f, 0.8f));
        draw.AddText(min + new Vector2(4f, 2f), Col(0.7f, 0.8f, 0.9f), $"Box at {doc.Cursor:0} (±{window:0})");

        // x -12..12, y -9..10 into the inset (y up).
        const float rangeX = 12f, lowY = -9f, highY = 10f;
        float scale = MathF.Min((size.X - 16f) / (rangeX * 2f), (size.Y - 26f) / (highY - lowY));
        Vector2 centre = new(min.X + (size.X * 0.5f), min.Y + 18f + (highY * scale));
        Vector2 ToInset(Vector2 box) => centre + new Vector2(box.X * scale, -box.Y * scale);

        draw.AddRect(ToInset(new Vector2(-10f, 8f)), ToInset(new Vector2(10f, -6.5f)), Col(0.4f, 0.85f, 1f, 0.7f));
        if (level.Environment.Ground.Mode == GroundMode.Planet && _rail is not null)
        {
            float groundY = MathF.Max(lowY, RailSpace.GroundY(_rail, doc.Cursor));
            draw.AddLine(ToInset(new Vector2(-rangeX, groundY)), ToInset(new Vector2(rangeX, groundY)), Col(0.3f, 0.7f, 0.3f), 2f);
        }

        Vector2 mouse = ImGui.GetMousePos();
        bool inside = viewHovered && mouse.X >= min.X && mouse.X <= max.X && mouse.Y >= min.Y && mouse.Y <= max.Y;
        PlacementRef? hover = null;
        foreach (PlacementRef item in Placements.All(level))
        {
            if (Placements.GetBox(level, item) is not { } box || MathF.Abs(Placements.GetAt(level, item) - doc.Cursor) > window)
            {
                continue;
            }

            Vector2 s = ToInset(box);
            bool selected = doc.Selection.Contains(item);
            uint colour = item.Kind switch
            {
                PlacementKind.Wave => Col(1f, 0.35f, 0.3f),
                PlacementKind.Tail => Col(1f, 0.85f, 0.1f),
                _ => Col(0.7f, 0.7f, 0.75f),
            };
            draw.AddCircleFilled(s, selected ? 5f : 3.5f, colour);
            if (selected)
            {
                draw.AddCircle(s, 7f, Col(1f, 0.9f, 0.2f), 12, 1.5f);
            }

            if (inside && Vector2.Distance(s, mouse) < 7f)
            {
                hover = item;
            }
        }

        if (inside && ImGui.IsMouseClicked(ImGuiMouseButton.Left) && hover is { } hit)
        {
            if (!doc.Selection.Contains(hit))
            {
                doc.Select([hit]);
            }

            _drag = DragMode.FrontBox;
            _frontApplied = Vector2.Zero;
            _dragStart = mouse;
        }

        if (_drag == DragMode.FrontBox)
        {
            if (ImGui.IsMouseDown(ImGuiMouseButton.Left))
            {
                Vector2 total = (mouse - _dragStart) / scale;
                total.Y = -total.Y;
                if (!ImGui.GetIO().KeyAlt)
                {
                    total = new Vector2(MathF.Round(total.X * 2f) / 2f, MathF.Round(total.Y * 2f) / 2f);
                }

                Vector2 delta = total - _frontApplied;
                if (delta != Vector2.Zero)
                {
                    List<PlacementRef> moving = [.. doc.Selection.Where(s => Placements.Exists(level, s) && Placements.GetBox(level, s) is not null)];
                    doc.Edit("front.drag", true, _ =>
                    {
                        foreach (PlacementRef item in moving)
                        {
                            Placements.SetBox(level, item, Placements.GetBox(level, item)!.Value + delta);
                        }
                    });
                    _frontApplied = total;
                }
            }
            else
            {
                doc.EndGesture();
                _drag = DragMode.None;
            }
        }

        return inside || _drag == DragMode.FrontBox;
    }

    // ================================================================================================
    // Pilot's-eye preview: the level through the retro pipeline from the cursor
    // ================================================================================================

    private bool DrawPilotsEye(EditorDocument doc, LevelFile level, RenderContext context, ImDrawListPtr draw, Vector2 min, Vector2 size, float deltaSeconds)
    {
        if (_rail is null)
        {
            return false;
        }

        // Rebuild the environment and props now and then while editing (not every frame of a slider drag).
        _previewRebuildTimer -= deltaSeconds;
        if (_previewEnvironment is null || (_previewRevision != doc.Revision && _previewRebuildTimer <= 0f))
        {
            _previewEnvironment?.Dispose();
            _previewEnvironment = new EnvironmentRenderer(level.Environment, _rail);
            _previewEnvironment.Load(_gl, doc.Cursor);
            _previewProps = new PropField(LevelBuilder.BuildProps(level, _rail));
            _previewRevision = doc.Revision;
            _previewRebuildTimer = PreviewRebuildSeconds;
        }

        // The game's own camera, behind a ship parked at the cursor. The rail clamps at 0, so near the start the
        // camera would sit on top of the ship: preview from a little way in instead.
        float at = MathF.Max(doc.Cursor, PreviewMinDistance);
        var ship = new PlayerShip(new FlightTuning { CruiseSpeed = level.Rail.BaseSpeed });
        ship.PlaceAt(at);
        var chase = new ChaseCamera();
        chase.Snap(_rail, ship);
        Camera camera = chase.Camera;

        _previewEnvironment.Update(deltaSeconds, at, BoostMode.Cruise);
        _preview.EnsureSize(256, 192);
        _preview.Begin(_previewEnvironment.ClearColour);
        FlatRenderer flat = context.Flat;
        flat.Begin(camera.View, camera.Projection(4f / 3f), camera.Position, _preview.Size, _pilotLighting, _retro.LightLevels, true, _previewEnvironment.Fade);
        _previewEnvironment.DrawBackground(flat, camera.Position);
        _previewEnvironment.DrawForeground(flat, camera.Position, at);

        if (_previewProps is not null)
        {
            foreach (Prop prop in _previewProps.Range(at - 15f, at + level.Environment.CullDistance))
            {
                Mesh mesh = prop.Kind switch
                {
                    PropKind.Arch => _meshes.Prop(PropPlacementKind.Arch),
                    PropKind.Block => _meshes.Prop(PropPlacementKind.Block),
                    PropKind.Post => _meshes.Prop(PropPlacementKind.Post),
                    PropKind.Gate => _meshes.Prop(PropPlacementKind.Gate),
                    PropKind.RiseTower => _meshes.Prop(PropPlacementKind.RiseTower),
                    PropKind.CrossBar => _meshes.Prop(PropPlacementKind.CrossBar),
                    PropKind.Asteroid => _meshes.Prop(PropPlacementKind.Asteroid),
                    PropKind.Boulder => _meshes.Prop(PropPlacementKind.Boulder),
                    PropKind.Hill => _meshes.Prop(PropPlacementKind.Hill),
                    PropKind.Skyscraper => _meshes.Prop(PropPlacementKind.Skyscraper),
                    PropKind.Hangar => _meshes.Prop(PropPlacementKind.Hangar),
                    _ => _meshes.Prop(PropPlacementKind.Pillar),
                };
                flat.Draw(mesh, prop.ModelAt(_time));
            }
        }

        RailFrame frame = _rail.Evaluate(at);
        RailFrame shipFrame = frame with { Position = frame.ToWorld(ship.Offset) };
        CampaignSettings settings = doc.Campaign.Info.Settings;
        flat.Draw(_meshes.Ship(settings.ShipClass, new PilotId(settings.LeadPilot)), shipFrame.ToMatrix());
        _preview.End((int)context.TargetSize.X, (int)context.TargetSize.Y);

        Vector2 max = min + size;
        draw.AddImage((IntPtr)_preview.Texture, min, max, new Vector2(0f, 1f), new Vector2(1f, 0f));
        draw.AddRect(min, max, Col(0.5f, 0.6f, 0.7f, 0.8f));
        draw.AddText(min + new Vector2(4f, 2f), Col(1f, 1f, 1f, 0.9f), "Pilot's eye");

        Vector2 mouse = ImGui.GetMousePos();
        return mouse.X >= min.X && mouse.X <= max.X && mouse.Y >= min.Y && mouse.Y <= max.Y;
    }

    private static uint Col(float r, float g, float b, float a = 1f) => ImGui.GetColorU32(new Vector4(r, g, b, a));

    /// <summary>A crew event's one-character tag: the slot number ("Wingmate 2" is 2), or a named pilot's initial.</summary>
    private static string WhoTag(string? who) => who switch
    {
        null or "" => "?",
        _ when who.StartsWith("Wingmate ", StringComparison.Ordinal) => who[^1..],
        _ => who[..1].ToUpperInvariant(),
    };
}
