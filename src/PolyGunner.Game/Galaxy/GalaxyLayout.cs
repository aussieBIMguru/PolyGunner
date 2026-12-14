using System.Numerics;
using PolyGunner.Game.Data;
using PolyGunner.Game.Flow;
using PolyGunner.Game.Meshes;

namespace PolyGunner.Game.Galaxy;

/// <summary>How a route is drawn on the map.</summary>
public enum LinkState
{
    /// <summary>Not reachable from here: dim.</summary>
    Locked,

    /// <summary>Out of the current node and not yet cleared: flashing.</summary>
    Available,

    /// <summary>The available route the player has highlighted: bright and flashing.</summary>
    Highlighted,

    /// <summary>Already flown this run: bright and steady.</summary>
    Chosen,
}

/// <summary>How a level node is drawn on the map.</summary>
public enum NodeState
{
    /// <summary>Not yet reachable.</summary>
    Locked,

    /// <summary>Where the player is now.</summary>
    Current,

    /// <summary>A destination of an available route.</summary>
    Open,

    /// <summary>Played and cleared: closed off with a dim cross.</summary>
    Cleared,
}

/// <summary>
/// Where things sit on the galaxy map and what state they're drawn in. Pure, so the runtime map, the editor
/// and the tests all agree.
/// </summary>
public static class GalaxyLayout
{
    /// <summary>
    /// The point a node's body (or free position) is anchored at: the body's position, else the node's own,
    /// else the origin.
    /// </summary>
    public static Vector3 Anchor(GalaxyFile galaxy, NodeData node) =>
        Body(galaxy, node)?.Position.ToVector3() ?? node.Position?.ToVector3() ?? Vector3.Zero;

    /// <summary>
    /// Where a node's icon sits: above the top of its body (by the body's <see cref="GalaxyMeshes.Extent"/>),
    /// then moved by <see cref="NodeData.IconOffset"/>. A free node's icon is its position plus the offset.
    /// </summary>
    public static Vector3 IconPosition(GalaxyFile galaxy, NodeData node)
    {
        BodyData? body = Body(galaxy, node);
        float lift = body is null ? 0f : BodyTop(body);
        return Anchor(galaxy, node) + new Vector3(0f, lift, 0f) + node.IconOffset.ToVector3();
    }

    /// <summary>The body a node sits on, if it names one that exists.</summary>
    public static BodyData? Body(GalaxyFile galaxy, NodeData node) =>
        node.BodyId is { } id ? galaxy.Bodies.FirstOrDefault(b => b.Id == id) : null;

    /// <summary>Finds a node by id.</summary>
    public static NodeData? Node(GalaxyFile galaxy, string nodeId) => galaxy.Nodes.FirstOrDefault(n => n.Id == nodeId);

    /// <summary>The middle of everything on the map and a radius that takes it all in (for the camera).</summary>
    public static (Vector3 Centre, float Radius) Bounds(GalaxyFile galaxy)
    {
        List<(Vector3 At, float Size)> points = [.. galaxy.Bodies.Select(b => (b.Position.ToVector3(), GalaxyMeshes.Extent(b)))];
        points.AddRange(galaxy.Nodes.Select(n => (IconPosition(galaxy, n), 2f)));
        if (points.Count == 0)
        {
            return (Vector3.Zero, 30f);
        }

        Vector3 min = new(float.MaxValue), max = new(float.MinValue);
        foreach ((Vector3 at, float size) in points)
        {
            min = Vector3.Min(min, at - new Vector3(size));
            max = Vector3.Max(max, at + new Vector3(size));
        }

        Vector3 centre = (min + max) * 0.5f;
        return (centre, MathF.Max(20f, (max - min).Length() * 0.5f));
    }

    /// <summary>
    /// The middle of a few nodes (and their bodies) and a radius that takes them in: what the map's camera frames so the
    /// player sees where they are and where they can go, close up. Never tighter than <paramref name="minimumRadius"/>.
    /// </summary>
    public static (Vector3 Centre, float Radius) FocusBounds(GalaxyFile galaxy, IEnumerable<string> nodeIds, float minimumRadius = 40f)
    {
        Vector3 min = new(float.MaxValue), max = new(float.MinValue);
        bool any = false;
        foreach (string id in nodeIds)
        {
            if (Node(galaxy, id) is not { } node)
            {
                continue;
            }

            any = true;
            Vector3 icon = IconPosition(galaxy, node);
            min = Vector3.Min(min, icon - new Vector3(4f));
            max = Vector3.Max(max, icon + new Vector3(4f));
            if (Body(galaxy, node) is { } body)
            {
                float size = MathF.Min(GalaxyMeshes.Extent(body), 30f);
                Vector3 at = body.Position.ToVector3();
                min = Vector3.Min(min, at - new Vector3(size));
                max = Vector3.Max(max, at + new Vector3(size));
            }
        }

        if (!any)
        {
            return Bounds(galaxy);
        }

        return ((min + max) * 0.5f, MathF.Max(minimumRadius, (max - min).Length() * 0.5f));
    }

    /// <summary>The state to draw <paramref name="link"/> in for <paramref name="run"/>.</summary>
    /// <param name="link">The route.</param>
    /// <param name="run">The run, or null (the editor) for everything plain.</param>
    /// <param name="highlighted">The route the player has picked, if any.</param>
    public static LinkState StateOf(LinkData link, RunState? run, LinkData? highlighted)
    {
        if (run is null)
        {
            return LinkState.Locked;
        }

        if (run.HasTravelled(link.FromNodeId, link.ToNodeId))
        {
            return LinkState.Chosen;
        }

        bool available = run.IsCleared(run.CurrentNodeId) && link.FromNodeId == run.CurrentNodeId && !run.IsCleared(link.ToNodeId);
        if (!available)
        {
            return LinkState.Locked;
        }

        return highlighted is not null && highlighted.FromNodeId == link.FromNodeId && highlighted.ToNodeId == link.ToNodeId
            ? LinkState.Highlighted
            : LinkState.Available;
    }

    /// <summary>The state to draw <paramref name="node"/> in for <paramref name="run"/> (Locked when there's no run).</summary>
    public static NodeState StateOf(NodeData node, RunState? run, GalaxyFile galaxy)
    {
        if (run is null)
        {
            return NodeState.Locked;
        }

        if (node.Id == run.CurrentNodeId)
        {
            return NodeState.Current;
        }

        if (run.IsCleared(node.Id))
        {
            return NodeState.Cleared;
        }

        return run.IsCleared(run.CurrentNodeId) && run.AvailableLinks(galaxy).Any(l => l.ToNodeId == node.Id)
            ? NodeState.Open
            : NodeState.Locked;
    }

    /// <summary>
    /// A point along a route at <paramref name="t"/> (0..1): a shallow arc that lifts in the middle, so the
    /// ship doesn't skim through anything sitting between two nodes.
    /// </summary>
    public static Vector3 AlongRoute(Vector3 from, Vector3 to, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        float lift = Vector3.Distance(from, to) * 0.12f * MathF.Sin(t * MathF.PI);
        return Vector3.Lerp(from, to, t) + new Vector3(0f, lift, 0f);
    }

    private static float BodyTop(BodyData body) => body switch
    {
        PlanetBody p => MathF.Max(1f, p.Planet.Radius),
        AsteroidBeltBody belt => belt.Thickness,
        ArmadaBody => 1.5f,
        NebulaBody nebula => nebula.Size.Y * 0.5f,
        _ => 1f,
    };
}
