using System.Numerics;
using PolyGunner.Engine.Core;
using PolyGunner.Engine.Input;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Crew;
using PolyGunner.Game.Data;
using PolyGunner.Game.Flow;
using PolyGunner.Game.Galaxy;
using PolyGunner.Game.Hud;
using PolyGunner.Game.Meshes;
using Silk.NET.OpenGL;

namespace PolyGunner.Game.Scenes;

/// <summary>
/// The galaxy map between levels: the campaign's bodies under a slowly swaying three-quarter camera, level nodes
/// as icons, and dotted routes. Left/right cycles the available routes; Fire flies the player's ship along the
/// chosen one. At the start of a run (nothing cleared yet) Fire just launches the first level.
/// </summary>
public sealed class GalaxyMapScene : IScene
{
    private const int W = HudRenderer.CanvasWidth;
    private const int H = HudRenderer.CanvasHeight;
    private const float InputDelay = 0.4f;
    private const float ShipScale = 2.4f;

    private static readonly Vector4 _shadow = new(0f, 0f, 0f, 0.7f);
    private static readonly Vector4 _locked = new(0.42f, 0.47f, 0.58f, 0.55f);
    private static readonly Vector4 _available = new(0.45f, 1f, 0.5f, 1f);
    private static readonly Vector4 _highlighted = new(1f, 0.85f, 0.3f, 1f);
    private static readonly Vector4 _chosen = new(0.95f, 0.97f, 1f, 1f);
    private static readonly Vector4 _cleared = new(0.5f, 0.52f, 0.6f, 0.8f);

    private readonly Campaign _campaign;
    private readonly RunState _run;
    private readonly SoundBoard? _sounds;
    private readonly SoundQueue _queue = new();
    private readonly RouteChooser _chooser;
    private readonly Camera _camera = new() { FarPlane = GalaxyRenderer.FarPlane, FieldOfViewDegrees = 50f };
    private Vector3 _centre;
    private float _viewDistance;
    private bool _framed;

    private GalaxyRenderer? _renderer;
    private Mesh? _ship;
    private Matrix4x4 _viewProjection = Matrix4x4.Identity;
    private float _time;
    private int _lastDirection;

    /// <summary>Creates the map for <paramref name="run"/>.</summary>
    public GalaxyMapScene(Campaign campaign, RunState run, SoundBoard? sounds)
    {
        _campaign = campaign;
        _run = run;
        _sounds = sounds;
        _chooser = new RouteChooser(run.NeedsToPlayCurrent ? [] : run.AvailableLinks(campaign.Galaxy));
        FrameCamera(1f);
    }

    /// <summary>
    /// Eases the camera onto what matters now: where you are and the routes on offer (just the leg being flown once
    /// you've chosen), close up rather than the whole galaxy.
    /// </summary>
    private void FrameCamera(float blend)
    {
        List<string> focus = [_run.CurrentNodeId];
        if (_chooser.Phase != RoutePhase.Choosing && _chooser.Highlighted is { } flying)
        {
            focus.Add(flying.ToNodeId);
        }
        else if (_chooser.Routes.Count > 0)
        {
            focus.AddRange(_chooser.Routes.Select(r => r.ToNodeId));
        }
        else
        {
            // Nothing to choose (about to launch here): show the way on from here too.
            focus.AddRange(_campaign.Galaxy.Links.Where(l => l.FromNodeId == _run.CurrentNodeId).Select(l => l.ToNodeId));
        }

        (Vector3 centre, float radius) = GalaxyLayout.FocusBounds(_campaign.Galaxy, focus);
        float distance = radius / MathF.Tan(_camera.FieldOfViewDegrees * 0.5f * MathF.PI / 180f) * 0.9f;
        if (!_framed)
        {
            _framed = true;
            blend = 1f;
        }

        _centre = Vector3.Lerp(_centre, centre, blend);
        _viewDistance += (distance - _viewDistance) * blend;
    }

    /// <summary>True once the player has committed (and the ship has arrived).</summary>
    public bool IsDone => _chooser.Phase == RoutePhase.Done;

    /// <summary>The route flown, or null if Fire just launched the current node (or there was nowhere to go).</summary>
    public LinkData? Chosen => IsDone ? _chooser.Highlighted : null;

    /// <summary>The route chooser (tests and the smoke run read it).</summary>
    public RouteChooser Chooser => _chooser;

    /// <inheritdoc />
    public Vector3 ClearColour => new(0f, 0f, 0.012f);

    /// <inheritdoc />
    public void Load(GL gl)
    {
        _renderer = new GalaxyRenderer(gl);
        _renderer.Build(_campaign.Galaxy);
        var squad = SquadSetup.From(_run.Settings);
        _ship = Mesh.Upload(gl, ShipMeshes.ForClass(squad.ShipClass, Roster.Profile(squad.Lead).Livery));
    }

    /// <inheritdoc />
    public void Update(float deltaSeconds, InputState input)
    {
        _time += deltaSeconds;
        _chooser.Update(deltaSeconds);
        FrameCamera(1f - MathF.Exp(-2.5f * deltaSeconds));

        if (_chooser.Phase == RoutePhase.Choosing && _time >= InputDelay)
        {
            float x = input.Move.X, y = input.Move.Y;
            int direction = x > 0.5f || y < -0.5f ? 1 : x < -0.5f || y > 0.5f ? -1 : 0;
            if (direction != _lastDirection && _chooser.Cycle(direction))
            {
                _queue.Play(Sfx.MenuMove);
            }

            _lastDirection = direction;

            if (input.WasPressed(GameAction.Fire) || input.WasPressed(GameAction.Pause))
            {
                _chooser.Commit();
                _queue.Play(Sfx.MenuSelect);
            }
        }

        if (_sounds is not null)
        {
            _sounds.Flush(_queue);
        }
        else
        {
            _queue.Clear();
        }
    }

    /// <inheritdoc />
    public void Render(RenderContext context)
    {
        if (_renderer is null)
        {
            return;
        }

        // A fixed three-quarter view with a slow sway.
        float yaw = MathF.Sin(_time * 0.21f) * 0.07f;
        float pitch = 0.62f + (MathF.Sin(_time * 0.13f) * 0.03f);
        var offset = new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch));
        _camera.Position = _centre + (offset * _viewDistance);
        _camera.Target = _centre;

        FlatRenderer flat = context.Flat;
        flat.Begin(_camera, context.Aspect, context.TargetSize, GalaxyRenderer.Lighting, context.Settings);
        flat.SetFadeEnabled(false);
        _renderer.DrawStars(flat, _centre, _time);
        _renderer.DrawBodies(flat, _camera.Position, _time);
        DrawShip(flat);

        _viewProjection = _camera.View * _camera.Projection(context.Aspect);
    }

    /// <inheritdoc />
    public void RenderHud(HudRenderer hud)
    {
        GalaxyFile galaxy = _campaign.Galaxy;
        LinkData? highlighted = _chooser.Highlighted;

        foreach (LinkData link in galaxy.Links)
        {
            DrawLink(hud, link, GalaxyLayout.StateOf(link, _run, highlighted));
        }

        foreach (NodeData node in galaxy.Nodes)
        {
            DrawNode(hud, node, GalaxyLayout.StateOf(node, _run, galaxy));
        }

        // Names: where you are, and where the highlighted route goes.
        DrawNodeName(hud, _run.CurrentNodeId, _chooser.Phase == RoutePhase.Choosing ? MenuLine.White : _cleared);
        if (highlighted is not null)
        {
            DrawNodeName(hud, highlighted.ToNodeId, Blink(4f) || _chooser.Phase != RoutePhase.Choosing ? _highlighted : _highlighted with { W = 0.5f });
        }

        PixelFont.Draw(hud, 8, 8, "GALAXY MAP", MenuLine.Gold, 2, _shadow);
        PixelFont.DrawRight(hud, W - 8, 8, $"LIVES {_run.Lives}", MenuLine.Grey, 1, _shadow);
        PixelFont.DrawRight(hud, W - 8, 18, $"HITS {_run.TotalHits}", MenuLine.Grey, 1, _shadow);

        if (_chooser.Phase == RoutePhase.Choosing && _time >= InputDelay && Blink(2.5f))
        {
            string prompt = _chooser.Routes.Count switch
            {
                0 when _run.NeedsToPlayCurrent => "PRESS FIRE TO LAUNCH",
                0 => "PRESS FIRE",
                1 => "FIRE  GO",
                _ => "< >  CHOOSE ROUTE    FIRE  GO",
            };
            PixelFont.Draw(hud, MathF.Floor((W - PixelFont.Measure(prompt)) / 2f), H - 18, prompt, MenuLine.White, 1, _shadow);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _renderer?.Dispose();
        _renderer = null;
        _ship?.Dispose();
        _ship = null;
    }

    private bool Blink(float rate) => ((int)(_time * rate) & 1) == 0;

    private void DrawShip(FlatRenderer flat)
    {
        if (_ship is null || GalaxyLayout.Node(_campaign.Galaxy, _run.CurrentNodeId) is not { } here)
        {
            return;
        }

        // The ship hovers just beside (and in front of) a node's icon, and flies between those points.
        var beside = new Vector3(6f, -1.5f, 3f);
        Vector3 from = GalaxyLayout.IconPosition(_campaign.Galaxy, here) + beside;
        Vector3 position, forward;
        LinkData? route = _chooser.Highlighted;
        Vector3? to = route is not null && GalaxyLayout.Node(_campaign.Galaxy, route.ToNodeId) is { } there
            ? GalaxyLayout.IconPosition(_campaign.Galaxy, there) + beside
            : null;

        if (to is { } target && _chooser.Phase != RoutePhase.Choosing)
        {
            float t = _chooser.Progress;
            position = GalaxyLayout.AlongRoute(from, target, t);
            Vector3 ahead = GalaxyLayout.AlongRoute(from, target, MathF.Min(1f, t + 0.02f)) - GalaxyLayout.AlongRoute(from, target, MathF.Max(0f, t - 0.02f));
            forward = ahead.LengthSquared() > 1e-6f ? Vector3.Normalize(ahead) : Vector3.Normalize(target - from);
        }
        else
        {
            // Hover just beside the icon, nose towards the highlighted route.
            position = from + new Vector3(0f, MathF.Sin(_time * 2f) * 0.25f, 0f);
            Vector3 towards = to is { } t2 ? t2 - from : -Vector3.UnitZ;
            towards.Y = 0f;
            forward = towards.LengthSquared() > 1e-6f ? Vector3.Normalize(towards) : -Vector3.UnitZ;
        }

        flat.Draw(_ship, Matrix4x4.CreateScale(ShipScale) * RailSpace.Orient(position, forward, Vector3.UnitY));
    }

    private bool Project(Vector3 world, out Vector2 canvas) => ReticleScreen.TryProject(world, _viewProjection, out canvas);

    private void DrawLink(HudRenderer hud, LinkData link, LinkState state)
    {
        GalaxyFile galaxy = _campaign.Galaxy;
        if (GalaxyLayout.Node(galaxy, link.FromNodeId) is not { } from || GalaxyLayout.Node(galaxy, link.ToNodeId) is not { } to ||
            !Project(GalaxyLayout.IconPosition(galaxy, from), out Vector2 a) || !Project(GalaxyLayout.IconPosition(galaxy, to), out Vector2 b))
        {
            return;
        }

        (Vector4 colour, float march) = state switch
        {
            LinkState.Highlighted => (Blink(6f) ? _highlighted : _highlighted with { W = 0.55f }, 14f),
            LinkState.Available => (_available with { W = Blink(2f) ? 0.9f : 0.45f }, 6f),
            LinkState.Chosen => (_chosen with { W = 0.6f }, 0f),
            _ => (_locked with { W = 0.18f }, 0f), // not an option now: barely there
        };

        // Dots every 5 pixels, marching towards the destination when the route is open. Stop short of the icons.
        float length = Vector2.Distance(a, b);
        if (length < 12f)
        {
            return;
        }

        Vector2 step = (b - a) / length;
        const float spacing = 5f;
        float start = 6f + ((_time * march) % spacing);
        for (float d = start; d < length - 6f; d += spacing)
        {
            Vector2 p = a + (step * d);
            hud.Rect(MathF.Floor(p.X), MathF.Floor(p.Y), 2, 2, colour);
        }
    }

    private void DrawNode(HudRenderer hud, NodeData node, NodeState state)
    {
        if (!Project(GalaxyLayout.IconPosition(_campaign.Galaxy, node), out Vector2 p))
        {
            return;
        }

        float x = MathF.Floor(p.X), y = MathF.Floor(p.Y);
        Vector4 colour = state switch
        {
            NodeState.Current => MenuLine.White,
            NodeState.Open => _available,
            NodeState.Cleared => _cleared,
            _ => _locked with { W = 0.3f },
        };

        // A small diamond with a dark outline.
        Diamond(hud, x, y, 4, new Vector4(0f, 0f, 0f, 0.8f));
        Diamond(hud, x, y, 3, colour);

        if (state == NodeState.Current)
        {
            // A pulsing frame round where you are.
            float r = 6f + (Blink(3f) ? 1f : 0f);
            hud.Frame(x - r, y - r, (r * 2f) + 1f, (r * 2f) + 1f, 1f, MenuLine.Gold);
        }
        else if (state == NodeState.Cleared)
        {
            // Closed off with a dim cross.
            for (int i = -4; i <= 4; i++)
            {
                hud.Rect(x + i, y + i, 1, 1, _cleared);
                hud.Rect(x + i, y - i, 1, 1, _cleared);
            }
        }
    }

    private static void Diamond(HudRenderer hud, float x, float y, int radius, Vector4 colour)
    {
        for (int row = -radius; row <= radius; row++)
        {
            int half = radius - Math.Abs(row);
            hud.Rect(x - half, y + row, (half * 2) + 1, 1, colour);
        }
    }

    private void DrawNodeName(HudRenderer hud, string nodeId, Vector4 colour)
    {
        if (GalaxyLayout.Node(_campaign.Galaxy, nodeId) is not { } node ||
            !Project(GalaxyLayout.IconPosition(_campaign.Galaxy, node), out Vector2 p))
        {
            return;
        }

        string name = _campaign.Levels.TryGetValue(node.LevelId, out LevelFile? level) ? level.Name.ToUpperInvariant() : node.LevelId.ToUpperInvariant();
        float x = Math.Clamp(MathF.Floor(p.X - (PixelFont.Measure(name) / 2f)), 2f, W - 2f - PixelFont.Measure(name));
        float y = Math.Clamp(MathF.Floor(p.Y - 16f), 30f, H - 30f);
        PixelFont.Draw(hud, x, y, name, colour, 1, _shadow);
    }
}
