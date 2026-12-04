using System.Numerics;
using ImGuiNET;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Data;
using PolyGunner.Game.Editing;
using PolyGunner.Game.Galaxy;
using PolyGunner.Game.Meshes;
using Silk.NET.OpenGL;

namespace PolyGunner.Editor;

/// <summary>
/// The galaxy editor: the runtime map's bodies under a free orbit camera, with node icons, routes and names drawn
/// over them. Click to select a body or node; drag a body (or free node) on the XZ plane, Alt-drag to move it in
/// Y. The link tool joins two nodes; right-click a route to delete it. Right-drag orbits, middle-drag pans and
/// the wheel zooms.
/// </summary>
internal sealed class GalaxyView : IDisposable
{
    private const float NodePickPixels = 9f;
    private const float LinkPickPixels = 5f;

    private static readonly uint _routeColour = 0xC0A0B0C0;
    private static readonly uint _selectedColour = 0xFF40D0FF;
    private static readonly uint _startColour = 0xFF30C0FF;

    private readonly GalaxyRenderer _renderer;
    private readonly RenderTexture _target;
    private int _builtRevision = -1;
    private Campaign? _builtFor;
    private float _time;

    // Orbit camera.
    private float _yaw = 0.35f;
    private float _pitch = 0.6f;
    private float _distance = 140f;
    private Vector3 _focus;
    private bool _framed;

    private Matrix4x4 _viewProjection = Matrix4x4.Identity;
    private Vector2 _origin;
    private Vector2 _size;

    private enum Drag
    {
        None,
        Body,
        FreeNode,
    }

    private Drag _drag;
    private string? _dragId;
    private Vector3 _dragOffset;
    private Vector2 _rightDownAt;

    public GalaxyView(GL gl)
    {
        _renderer = new GalaxyRenderer(gl);
        _target = new RenderTexture(gl);
    }

    /// <summary>The selected body's id, if any.</summary>
    public string? SelectedBody { get; set; }

    /// <summary>The selected node's id, if any.</summary>
    public string? SelectedNode { get; set; }

    /// <summary>True while the link tool is on.</summary>
    public bool LinkTool { get; set; }

    /// <summary>The first node picked with the link tool, waiting for the second.</summary>
    public string? LinkFrom { get; set; }

    /// <summary>Bodies spin and drift while true.</summary>
    public bool Animate { get; set; } = true;

    /// <summary>Esc: drops the link tool (and a half-made link).</summary>
    public void CancelTool()
    {
        LinkTool = false;
        LinkFrom = null;
    }

    /// <summary>Points the camera at everything.</summary>
    public void FrameAll(GalaxyFile galaxy)
    {
        (Vector3 centre, float radius) = GalaxyLayout.Bounds(galaxy);
        _focus = centre;
        _distance = radius * 2.3f;
        _framed = true;
    }

    /// <summary>The point the camera orbits (where new bodies and free nodes go).</summary>
    public Vector3 Focus => _focus;

    /// <summary>Draws the view and handles its mouse input.</summary>
    public void Draw(EditorDocument doc, RenderContext context, float deltaSeconds)
    {
        GalaxyFile galaxy = doc.Campaign.Galaxy;
        if (!_framed)
        {
            FrameAll(galaxy);
        }

        if (_builtRevision != doc.Revision || !ReferenceEquals(_builtFor, doc.Campaign))
        {
            _renderer.Build(galaxy);
            _builtRevision = doc.Revision;
            _builtFor = doc.Campaign;
        }

        if (Animate)
        {
            _time += deltaSeconds;
        }

        Vector2 avail = ImGui.GetContentRegionAvail();
        _size = new Vector2(MathF.Floor(MathF.Max(64f, avail.X)), MathF.Floor(MathF.Max(64f, avail.Y)));
        _origin = ImGui.GetCursorScreenPos();

        // ---- 3D --------------------------------------------------------------------------------------
        Vector3 eye = _focus + (Offset() * _distance);
        Matrix4x4 view = Matrix4x4.CreateLookAt(eye, _focus, Vector3.UnitY);
        Matrix4x4 projection = Matrix4x4.CreatePerspectiveFieldOfView(50f * MathF.PI / 180f, _size.X / _size.Y, 0.5f, GalaxyRenderer.FarPlane + _distance);
        _viewProjection = view * projection;

        _target.EnsureSize((int)_size.X, (int)_size.Y);
        _target.Begin(new Vector3(0f, 0f, 0.012f));
        FlatRenderer flat = context.Flat;
        flat.Begin(view, projection, eye, _size, GalaxyRenderer.Lighting, 0, false);
        flat.SetFadeEnabled(false);
        _renderer.DrawStars(flat, _focus, _time);
        _renderer.DrawBodies(flat, eye, _time);
        _target.End((int)context.TargetSize.X, (int)context.TargetSize.Y);

        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        draw.AddImage((IntPtr)_target.Texture, _origin, _origin + _size, new Vector2(0f, 1f), new Vector2(1f, 0f));
        ImGui.InvisibleButton("##galaxy", _size, ImGuiButtonFlags.MouseButtonLeft | ImGuiButtonFlags.MouseButtonMiddle | ImGuiButtonFlags.MouseButtonRight);
        bool hovered = ImGui.IsItemHovered();

        DrawOverlay(doc, draw);
        HandleCamera(hovered);
        HandleMouse(doc, hovered);

        string help = LinkTool
            ? (LinkFrom is null ? "Link tool: click the node the route starts from (Esc to stop)." : $"Link tool: click the node {LinkFrom} leads to.")
            : "Click: select. Drag: move on XZ (Alt: up/down). Right-drag: orbit. Middle-drag: pan. Wheel: zoom. Right-click a route: delete it.";
        draw.AddText(_origin + new Vector2(8f, _size.Y - 20f), 0xC0FFFFFF, help);
    }

    public void Dispose()
    {
        _renderer.Dispose();
        _target.Dispose();
    }

    // ---- Projection -------------------------------------------------------------------------------------

    private bool Project(Vector3 world, out Vector2 screen)
    {
        Vector4 clip = Vector4.Transform(new Vector4(world, 1f), _viewProjection);
        if (clip.W <= 0.01f)
        {
            screen = default;
            return false;
        }

        screen = _origin + new Vector2(((clip.X / clip.W) + 1f) * 0.5f * _size.X, (1f - (clip.Y / clip.W)) * 0.5f * _size.Y);
        return true;
    }

    private (Vector3 Origin, Vector3 Direction) Ray(Vector2 mouse)
    {
        Matrix4x4.Invert(_viewProjection, out Matrix4x4 inverse);
        float x = ((mouse.X - _origin.X) / _size.X * 2f) - 1f;
        float y = 1f - ((mouse.Y - _origin.Y) / _size.Y * 2f);
        Vector4 near = Vector4.Transform(new Vector4(x, y, 0f, 1f), inverse);
        Vector4 far = Vector4.Transform(new Vector4(x, y, 1f, 1f), inverse);
        Vector3 a = new Vector3(near.X, near.Y, near.Z) / near.W;
        Vector3 b = new Vector3(far.X, far.Y, far.Z) / far.W;
        return (a, Vector3.Normalize(b - a));
    }

    /// <summary>Where the mouse ray meets the horizontal plane at height <paramref name="y"/>.</summary>
    private bool OnPlane(Vector2 mouse, float y, out Vector3 point)
    {
        (Vector3 o, Vector3 d) = Ray(mouse);
        if (MathF.Abs(d.Y) < 1e-4f)
        {
            point = default;
            return false;
        }

        float t = (y - o.Y) / d.Y;
        point = o + (d * t);
        return t > 0f;
    }

    /// <summary>World units per screen pixel at <paramref name="at"/> (for Alt-drag and pick radii).</summary>
    private float UnitsPerPixel(Vector3 at)
    {
        float depth = MathF.Max(1f, Vector3.Distance(at, _focus + (Offset() * _distance)));
        return 2f * depth * MathF.Tan(25f * MathF.PI / 180f) / _size.Y;
    }

    /// <summary>Unit vector from the focus to the camera.</summary>
    private Vector3 Offset() =>
        new(MathF.Sin(_yaw) * MathF.Cos(_pitch), MathF.Sin(_pitch), MathF.Cos(_yaw) * MathF.Cos(_pitch));

    // ---- Picking ------------------------------------------------------------------------------------------

    private string? PickNode(GalaxyFile galaxy, Vector2 mouse)
    {
        string? best = null;
        float bestDistance = NodePickPixels;
        foreach (NodeData node in galaxy.Nodes)
        {
            if (Project(GalaxyLayout.IconPosition(galaxy, node), out Vector2 p) && Vector2.Distance(p, mouse) < bestDistance)
            {
                bestDistance = Vector2.Distance(p, mouse);
                best = node.Id;
            }
        }

        return best;
    }

    private string? PickBody(GalaxyFile galaxy, Vector2 mouse)
    {
        string? best = null;
        float bestScore = float.MaxValue;
        foreach (BodyData body in galaxy.Bodies)
        {
            Vector3 at = body.Position.ToVector3();
            if (!Project(at, out Vector2 p))
            {
                continue;
            }

            float radius = MathF.Max(10f, GalaxyMeshes.Extent(body) / UnitsPerPixel(at) * 0.8f);
            float d = Vector2.Distance(p, mouse);
            if (d < radius && d / radius < bestScore)
            {
                bestScore = d / radius;
                best = body.Id;
            }
        }

        return best;
    }

    private LinkData? PickLink(GalaxyFile galaxy, Vector2 mouse)
    {
        foreach (LinkData link in galaxy.Links)
        {
            if (Ends(galaxy, link) is ({ } a, { } b) && DistanceToSegment(mouse, a, b) < LinkPickPixels)
            {
                return link;
            }
        }

        return null;
    }

    private (Vector2?, Vector2?) Ends(GalaxyFile galaxy, LinkData link)
    {
        Vector2? a = GalaxyLayout.Node(galaxy, link.FromNodeId) is { } from && Project(GalaxyLayout.IconPosition(galaxy, from), out Vector2 pa) ? pa : null;
        Vector2? b = GalaxyLayout.Node(galaxy, link.ToNodeId) is { } to && Project(GalaxyLayout.IconPosition(galaxy, to), out Vector2 pb) ? pb : null;
        return (a, b);
    }

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = ab.LengthSquared() < 1e-4f ? 0f : Math.Clamp(Vector2.Dot(p - a, ab) / ab.LengthSquared(), 0f, 1f);
        return Vector2.Distance(p, a + (ab * t));
    }

    // ---- Input ----------------------------------------------------------------------------------------------

    private void HandleCamera(bool hovered)
    {
        ImGuiIOPtr io = ImGui.GetIO();
        if (hovered && io.MouseWheel != 0f)
        {
            _distance = Math.Clamp(_distance * (io.MouseWheel > 0f ? 0.88f : 1f / 0.88f), 10f, 700f);
        }

        if (hovered && ImGui.IsMouseClicked(ImGuiMouseButton.Right))
        {
            _rightDownAt = io.MousePos;
        }

        if (ImGui.IsItemActive() && ImGui.IsMouseDragging(ImGuiMouseButton.Right, 2f))
        {
            _yaw -= io.MouseDelta.X * 0.008f;
            _pitch = Math.Clamp(_pitch + (io.MouseDelta.Y * 0.006f), -1.45f, 1.45f);
        }

        if (ImGui.IsItemActive() && ImGui.IsMouseDragging(ImGuiMouseButton.Middle, 1f))
        {
            // Pan in the screen plane.
            Vector3 forward = -Offset();
            Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
            Vector3 up = Vector3.Cross(right, forward);
            _focus += ((-io.MouseDelta.X * right) + (io.MouseDelta.Y * up)) * UnitsPerPixel(_focus);
        }
    }

    private void HandleMouse(EditorDocument doc, bool hovered)
    {
        GalaxyFile galaxy = doc.Campaign.Galaxy;
        ImGuiIOPtr io = ImGui.GetIO();
        Vector2 mouse = io.MousePos;

        // Right-click (not a drag): delete the route under the mouse.
        if (hovered && ImGui.IsMouseReleased(ImGuiMouseButton.Right) && Vector2.Distance(mouse, _rightDownAt) < 4f &&
            PickLink(galaxy, mouse) is { } doomed)
        {
            doc.Edit("galaxy.unlink", false, c => GalaxyEditing.RemoveLink(c, doomed.FromNodeId, doomed.ToNodeId));
        }

        if (hovered && ImGui.IsMouseClicked(ImGuiMouseButton.Left))
        {
            string? node = PickNode(galaxy, mouse);
            if (LinkTool)
            {
                if (node is null)
                {
                    LinkFrom = null;
                }
                else if (LinkFrom is null)
                {
                    LinkFrom = node;
                }
                else
                {
                    string from = LinkFrom;
                    doc.Edit("galaxy.link", false, c => GalaxyEditing.AddLink(c, from, node));
                    LinkFrom = null;
                }

                return;
            }

            string? body = node is null ? PickBody(galaxy, mouse) : null;
            SelectedNode = node;
            SelectedBody = body ?? (node is not null ? GalaxyLayout.Node(galaxy, node)?.BodyId : null);
            _drag = Drag.None;
            if (body is not null && galaxy.Bodies.FirstOrDefault(b => b.Id == body) is { } picked)
            {
                StartDrag(Drag.Body, body, picked.Position.ToVector3(), mouse);
            }
            else if (node is not null && GalaxyLayout.Node(galaxy, node) is { BodyId: null, Position: { } free })
            {
                StartDrag(Drag.FreeNode, node, free.ToVector3(), mouse);
            }
        }

        if (_drag != Drag.None && ImGui.IsMouseDragging(ImGuiMouseButton.Left, 2f))
        {
            Vector3 current = DragTarget(galaxy);
            Vector3 moved;
            if (io.KeyAlt)
            {
                moved = current with { Y = current.Y - (io.MouseDelta.Y * UnitsPerPixel(current)) };
            }
            else if (OnPlane(mouse, current.Y, out Vector3 hit))
            {
                moved = new Vector3(hit.X + _dragOffset.X, current.Y, hit.Z + _dragOffset.Z);
            }
            else
            {
                moved = current;
            }

            if (moved != current)
            {
                string id = _dragId!;
                Drag kind = _drag;
                doc.Edit("galaxy.drag", true, c =>
                {
                    if (kind == Drag.Body && c.Galaxy.Bodies.FirstOrDefault(b => b.Id == id) is { } b)
                    {
                        b.Position = Vec3.From(moved);
                    }
                    else if (kind == Drag.FreeNode && GalaxyLayout.Node(c.Galaxy, id) is { } n)
                    {
                        n.Position = Vec3.From(moved);
                    }
                });
            }
        }

        if (_drag != Drag.None && ImGui.IsMouseReleased(ImGuiMouseButton.Left))
        {
            _drag = Drag.None;
            doc.EndGesture();
        }
    }

    private void StartDrag(Drag kind, string id, Vector3 at, Vector2 mouse)
    {
        _drag = kind;
        _dragId = id;
        _dragOffset = OnPlane(mouse, at.Y, out Vector3 hit) ? at - hit : Vector3.Zero;
    }

    private Vector3 DragTarget(GalaxyFile galaxy) => _drag switch
    {
        Drag.Body => galaxy.Bodies.FirstOrDefault(b => b.Id == _dragId)?.Position.ToVector3() ?? Vector3.Zero,
        _ => GalaxyLayout.Node(galaxy, _dragId!)?.Position?.ToVector3() ?? Vector3.Zero,
    };

    // ---- Overlay --------------------------------------------------------------------------------------------

    private void DrawOverlay(EditorDocument doc, ImDrawListPtr draw)
    {
        Campaign campaign = doc.Campaign;
        GalaxyFile galaxy = campaign.Galaxy;
        draw.PushClipRect(_origin, _origin + _size, true);

        // Body names, and a ring round the selected body.
        foreach (BodyData body in galaxy.Bodies)
        {
            Vector3 at = body.Position.ToVector3();
            if (!Project(at, out Vector2 p))
            {
                continue;
            }

            float radius = MathF.Max(8f, GalaxyMeshes.Extent(body) / UnitsPerPixel(at));
            if (body.Id == SelectedBody)
            {
                draw.AddCircle(p, radius + 4f, _selectedColour, 32, 1.5f);
            }

            Vector2 textSize = ImGui.CalcTextSize(body.Name);
            draw.AddText(p + new Vector2(-textSize.X * 0.5f, radius + 6f), 0x90C0C8D0, body.Name);
        }

        // Routes: dotted, with an arrowhead two-thirds of the way along.
        foreach (LinkData link in galaxy.Links)
        {
            if (Ends(galaxy, link) is not ({ } a, { } b))
            {
                continue;
            }

            float length = Vector2.Distance(a, b);
            if (length < 1f)
            {
                continue;
            }

            Vector2 dir = (b - a) / length;
            for (float d = 8f; d < length - 8f; d += 6f)
            {
                Vector2 p = a + (dir * d);
                draw.AddRectFilled(p - Vector2.One, p + Vector2.One, _routeColour);
            }

            Vector2 tip = a + (dir * length * 0.66f);
            var side = new Vector2(-dir.Y, dir.X);
            draw.AddTriangleFilled(tip + (dir * 6f), tip - (dir * 4f) + (side * 5f), tip - (dir * 4f) - (side * 5f), _routeColour);
        }

        // A half-made link follows the mouse.
        if (LinkTool && LinkFrom is not null && GalaxyLayout.Node(galaxy, LinkFrom) is { } fromNode &&
            Project(GalaxyLayout.IconPosition(galaxy, fromNode), out Vector2 start))
        {
            draw.AddLine(start, ImGui.GetIO().MousePos, _selectedColour, 1.5f);
        }

        // Nodes: a diamond, the level name, and the start marked.
        foreach (NodeData node in galaxy.Nodes)
        {
            if (!Project(GalaxyLayout.IconPosition(galaxy, node), out Vector2 p))
            {
                continue;
            }

            bool selected = node.Id == SelectedNode || node.Id == LinkFrom;
            bool hasLevel = campaign.Levels.ContainsKey(node.LevelId);
            uint fill = !hasLevel ? 0xFF4040FFu : selected ? _selectedColour : 0xFFFFFFFFu;
            draw.AddQuadFilled(p + new Vector2(0f, -7f), p + new Vector2(7f, 0f), p + new Vector2(0f, 7f), p + new Vector2(-7f, 0f), 0xC0000000);
            draw.AddQuadFilled(p + new Vector2(0f, -5f), p + new Vector2(5f, 0f), p + new Vector2(0f, 5f), p + new Vector2(-5f, 0f), fill);
            if (node.Id == campaign.Info.StartNodeId)
            {
                draw.AddCircle(p, 10f, _startColour, 20, 2f);
                draw.AddText(p + new Vector2(12f, -20f), _startColour, "START");
            }

            string label = hasLevel ? campaign.Levels[node.LevelId].Name : $"(no level '{node.LevelId}')";
            Vector2 size = ImGui.CalcTextSize(label);
            draw.AddText(p + new Vector2(-size.X * 0.5f, -24f), selected ? _selectedColour : 0xFFFFFFFF, label);
        }

        draw.PopClipRect();
    }

    // ---- Inspector ----------------------------------------------------------------------------------------

    /// <summary>The Inspector for the galaxy page: the selected node and/or body.</summary>
    public void DrawInspector(EditorDocument doc)
    {
        Campaign campaign = doc.Campaign;
        GalaxyFile galaxy = campaign.Galaxy;
        NodeData? node = SelectedNode is { } nodeId ? GalaxyLayout.Node(galaxy, nodeId) : null;
        BodyData? body = SelectedBody is { } bodyId ? galaxy.Bodies.FirstOrDefault(b => b.Id == bodyId) : null;

        if (node is null && body is null)
        {
            ImGui.TextWrapped("Select a body or a node in the view, or add one from the Palette.");
            ImGui.Spacing();
            ImGui.TextDisabled($"{galaxy.Bodies.Count} bodies, {galaxy.Nodes.Count} nodes, {galaxy.Links.Count} routes.");
            return;
        }

        if (node is not null)
        {
            DrawNode(doc, node);
        }

        if (body is not null)
        {
            DrawBody(doc, body);
        }
    }

    private void DrawNode(EditorDocument doc, NodeData node)
    {
        Campaign campaign = doc.Campaign;
        GalaxyFile galaxy = campaign.Galaxy;
        ImGui.SeparatorText($"Node: {node.Id}");

        const string newLevel = "New level...";
        List<string> levels = [.. campaign.Levels.Keys, newLevel];
        string currentLevel = node.LevelId;
        if (ImGui.BeginCombo("Level##node", campaign.Levels.TryGetValue(currentLevel, out LevelFile? lv) ? $"{lv.Name} [{currentLevel}]" : $"(missing) {currentLevel}"))
        {
            foreach (string id in levels)
            {
                string label = id == newLevel ? newLevel : $"{campaign.Levels[id].Name} [{id}]";
                if (ImGui.Selectable(label, id == currentLevel))
                {
                    string chosen = id;
                    if (chosen == newLevel)
                    {
                        string name = GalaxyLayout.Body(galaxy, node)?.Name ?? "New Level";
                        string? previous = doc.LevelId;
                        chosen = doc.AddLevel(name);
                        doc.OpenLevel(previous);
                    }

                    string nodeId = node.Id;
                    doc.Edit("galaxy.node.level", false, c =>
                    {
                        if (GalaxyLayout.Node(c.Galaxy, nodeId) is { } n)
                        {
                            n.LevelId = chosen;
                        }
                    });
                }
            }

            ImGui.EndCombo();
        }

        List<string> bodies = ["(free position)", .. galaxy.Bodies.Select(b => b.Id)];
        string onBody = node.BodyId ?? bodies[0];
        if (ImGui.BeginCombo("Body##node", onBody))
        {
            foreach (string id in bodies)
            {
                if (ImGui.Selectable(id, id == onBody))
                {
                    string nodeId = node.Id;
                    string? target = id == bodies[0] ? null : id;
                    doc.Edit("galaxy.node.body", false, c => GalaxyEditing.SetNodeBody(c, nodeId, target));
                }
            }

            ImGui.EndCombo();
        }

        if (node.BodyId is null && node.Position is { } position)
        {
            Widgets.Vector3Field(doc, "Position##node", position.ToVector3(), v => node.Position = Vec3.From(v), 0.2f);
        }

        Widgets.Vector3Field(doc, "Icon offset##node", node.IconOffset.ToVector3(), v => node.IconOffset = Vec3.From(v), 0.1f);
        Widgets.Help("Moves the icon (and where the ship parks) from just above the body.");

        bool isStart = campaign.Info.StartNodeId == node.Id;
        if (isStart)
        {
            ImGui.TextColored(new Vector4(1f, 0.75f, 0.2f, 1f), "This is the start node.");
        }
        else if (ImGui.Button("Make this the start"))
        {
            string nodeId = node.Id;
            doc.Edit("galaxy.start", false, c => c.Info.StartNodeId = nodeId);
        }

        ImGui.SeparatorText("Routes out");
        foreach (LinkData link in galaxy.Links.Where(l => l.FromNodeId == node.Id).ToList())
        {
            ImGui.PushID($"out{link.ToNodeId}");
            if (ImGui.SmallButton("x"))
            {
                LinkData doomed = link;
                doc.Edit("galaxy.unlink", false, c => GalaxyEditing.RemoveLink(c, doomed.FromNodeId, doomed.ToNodeId));
            }

            ImGui.SameLine();
            ImGui.Text($"to {link.ToNodeId}");
            ImGui.PopID();
        }

        if (ImGui.SmallButton("Add a route from here"))
        {
            LinkTool = true;
            LinkFrom = node.Id;
        }

        IEnumerable<string> into = galaxy.Links.Where(l => l.ToNodeId == node.Id).Select(l => l.FromNodeId);
        ImGui.TextDisabled($"Routes in: {string.Join(", ", into.DefaultIfEmpty("none"))}");

        if (ImGui.Button("Delete node"))
        {
            string nodeId = node.Id;
            doc.Edit("galaxy.node.delete", false, c => GalaxyEditing.DeleteNode(c, nodeId));
            SelectedNode = null;
        }
    }

    private void DrawBody(EditorDocument doc, BodyData body)
    {
        ImGui.SeparatorText($"{body.KindName}: {body.Id}");
        Widgets.Text(doc, "Name##body", body.Name, v => body.Name = v);
        Widgets.Vector3Field(doc, "Position##body", body.Position.ToVector3(), v => body.Position = Vec3.From(v), 0.2f);

        switch (body)
        {
            case PlanetBody planet:
                PlanetParams p = planet.Planet;
                Widgets.Float(doc, "Radius##planet", p.Radius, v => p.Radius = v, 0.05f, 0.5f, 40f, "%.1f");
                InspectorPanel.DrawPlanet(doc, p);
                DrawMoons(doc, p);
                break;

            case AsteroidBeltBody belt:
                Widgets.Enum(doc, "Shape##belt", belt.Shape, v => belt.Shape = v);
                Widgets.Float(doc, belt.Shape == BeltShape.Line ? "Length##belt" : "Radius##belt", belt.Radius, v => belt.Radius = v, 0.1f, 1f, 100f);
                Widgets.Float(doc, "Width##belt", belt.Width, v => belt.Width = v, 0.05f, 0.1f, 40f);
                Widgets.Float(doc, "Thickness##belt", belt.Thickness, v => belt.Thickness = v, 0.05f, 0f, 20f);
                Widgets.Int(doc, "Rocks##belt", belt.RockCount, v => belt.RockCount = v, 1, 400);
                Widgets.Float(doc, "Rock size min##belt", belt.RockSizeMin, v => belt.RockSizeMin = v, 0.01f, 0.05f, 5f, "%.2f");
                Widgets.Float(doc, "Rock size max##belt", belt.RockSizeMax, v => belt.RockSizeMax = v, 0.01f, 0.05f, 5f, "%.2f");
                Widgets.Colour(doc, "Colour##belt", belt.Colour, v => belt.Colour = v);
                Widgets.Float(doc, "Drift##belt", belt.Drift, v => belt.Drift = v, 0.1f, -60f, 60f);
                Widgets.Int(doc, "Seed##belt", belt.Seed, v => belt.Seed = v);
                break;

            case ArmadaBody armada:
                Widgets.Int(doc, "Ships##armada", armada.ShipCount, v => armada.ShipCount = v, 1, 30);
                Widgets.Enum(doc, "Formation##armada", armada.Formation, v => armada.Formation = v);
                Widgets.Float(doc, "Spread##armada", armada.Spread, v => armada.Spread = v, 0.05f, 0.5f, 30f);
                Widgets.Colour(doc, "Hull##armada", armada.HullColour, v => armada.HullColour = v);
                Widgets.Float(doc, "Drift##armada", armada.Drift, v => armada.Drift = v, 0.05f, 0f, 10f, "%.2f");
                break;

            case NebulaBody nebula:
                Widgets.Vector3Field(doc, "Size##nebula", nebula.Size.ToVector3(), v => nebula.Size = Vec3.From(Vector3.Max(v, Vector3.One)), 0.1f);
                Widgets.Colour(doc, "Colour A##nebula", nebula.ColourA, v => nebula.ColourA = v);
                Widgets.Colour(doc, "Colour B##nebula", nebula.ColourB, v => nebula.ColourB = v);
                Widgets.Int(doc, "Puffs##nebula", nebula.PuffCount, v => nebula.PuffCount = v, 1, 80);
                Widgets.Float(doc, "Density##nebula", nebula.Density, v => nebula.Density = v, 0.01f, 0.05f, 1f, "%.2f");
                Widgets.Int(doc, "Seed##nebula", nebula.Seed, v => nebula.Seed = v);
                break;
        }

        ImGui.Spacing();
        if (!doc.Campaign.Galaxy.Nodes.Any(n => n.BodyId == body.Id) && ImGui.Button("Add a node here"))
        {
            AddNodeOn(doc, body.Id);
        }

        if (ImGui.Button("Delete body"))
        {
            string id = body.Id;
            doc.Edit("galaxy.body.delete", false, c => GalaxyEditing.DeleteBody(c, id));
            SelectedBody = null;
        }

        Widgets.Help("Nodes on a deleted body stay where they were, as free nodes.");
    }

    private static void DrawMoons(EditorDocument doc, PlanetParams planet)
    {
        ImGui.SeparatorText("Moons");
        for (int i = 0; i < planet.Moons.Count; i++)
        {
            MoonData moon = planet.Moons[i];
            ImGui.PushID($"moon{i}");
            Widgets.Float(doc, "Radius", moon.Radius, v => moon.Radius = v, 0.02f, 0.1f, 10f, "%.2f");
            Widgets.Float(doc, "Distance", moon.Distance, v => moon.Distance = v, 0.1f, 1f, 80f);
            Widgets.Float(doc, "Speed", moon.Speed, v => moon.Speed = v, 0.2f, -180f, 180f, "%.0f deg/s");
            Widgets.Colour(doc, "Colour", moon.Colour, v => moon.Colour = v);
            int index = i;
            if (ImGui.SmallButton("Remove moon"))
            {
                doc.Edit("planet.moon.remove", false, _ => planet.Moons.RemoveAt(index));
            }

            ImGui.PopID();
            ImGui.Separator();
        }

        if (ImGui.SmallButton("Add moon"))
        {
            doc.Edit("planet.moon.add", false, _ => planet.Moons.Add(new MoonData { Distance = (planet.Radius * 1.8f) + (planet.Moons.Count * 3f) }));
        }
    }

    /// <summary>Adds a node on a body for the first level that has no node yet (or the first level).</summary>
    public void AddNodeOn(EditorDocument doc, string? bodyId)
    {
        Campaign campaign = doc.Campaign;
        string level = campaign.Levels.Keys.FirstOrDefault(id => campaign.Galaxy.Nodes.All(n => n.LevelId != id))
                       ?? campaign.Levels.Keys.FirstOrDefault() ?? string.Empty;
        Vector3 at = _focus;
        string? created = null;
        doc.Edit("galaxy.node.add", false, c => created = GalaxyEditing.AddNode(c, bodyId, at, level));
        SelectedNode = created;
        SelectedBody = bodyId;
    }

    /// <summary>Adds a body of <paramref name="kind"/> at the camera's focus and selects it.</summary>
    public void AddBody(EditorDocument doc, BodyKind kind)
    {
        Vector3 at = _focus;
        string? created = null;
        doc.Edit("galaxy.body.add", false, c => created = GalaxyEditing.AddBody(c, kind, at));
        SelectedBody = created;
        SelectedNode = null;
    }

    /// <summary>Deletes whatever is selected (the node first, if both are).</summary>
    public void DeleteSelected(EditorDocument doc)
    {
        if (SelectedNode is { } nodeId)
        {
            doc.Edit("galaxy.node.delete", false, c => GalaxyEditing.DeleteNode(c, nodeId));
            SelectedNode = null;
        }
        else if (SelectedBody is { } bodyId)
        {
            doc.Edit("galaxy.body.delete", false, c => GalaxyEditing.DeleteBody(c, bodyId));
            SelectedBody = null;
        }
    }
}
