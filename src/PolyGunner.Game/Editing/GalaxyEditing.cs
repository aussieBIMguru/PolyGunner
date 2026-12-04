using System.Numerics;
using PolyGunner.Game.Data;

namespace PolyGunner.Game.Editing;

/// <summary>Kinds of body the galaxy editor can add.</summary>
public enum BodyKind
{
    Planet,
    AsteroidBelt,
    Armada,
    Nebula,
}

/// <summary>
/// The galaxy editor's data operations: adding and removing bodies, nodes and links. Pure functions on a
/// <see cref="Campaign"/>; the editor calls them inside <see cref="EditorDocument.Edit"/> so each is undoable.
/// </summary>
public static class GalaxyEditing
{
    /// <summary>An id not used by any body or node, made from <paramref name="prefix"/>.</summary>
    public static string UniqueId(GalaxyFile galaxy, string prefix)
    {
        bool Used(string id) => galaxy.Bodies.Any(b => b.Id == id) || galaxy.Nodes.Any(n => n.Id == id);
        if (!Used(prefix))
        {
            return prefix;
        }

        for (int i = 2; ; i++)
        {
            string id = $"{prefix}-{i}";
            if (!Used(id))
            {
                return id;
            }
        }
    }

    /// <summary>Adds a body of <paramref name="kind"/> with sensible defaults at <paramref name="at"/>. Returns its id.</summary>
    public static string AddBody(Campaign campaign, BodyKind kind, Vector3 at)
    {
        GalaxyFile galaxy = campaign.Galaxy;
        string id = UniqueId(galaxy, kind switch
        {
            BodyKind.AsteroidBelt => "belt",
            BodyKind.Armada => "armada",
            BodyKind.Nebula => "nebula",
            _ => "planet",
        });

        BodyData body = kind switch
        {
            BodyKind.AsteroidBelt => new AsteroidBeltBody { Name = "Asteroid Belt", Seed = galaxy.Bodies.Count + 1 },
            BodyKind.Armada => new ArmadaBody { Name = "Armada" },
            BodyKind.Nebula => new NebulaBody { Name = "Nebula", Seed = galaxy.Bodies.Count + 1 },
            _ => new PlanetBody { Name = "Planet", Planet = new PlanetParams { PatternSeed = galaxy.Bodies.Count + 1 } },
        };

        body.Id = id;
        body.Position = Vec3.From(at);
        galaxy.Bodies.Add(body);
        return id;
    }

    /// <summary>
    /// Deletes a body. Nodes that sat on it stay where they were, as free nodes, so no level loses its place.
    /// </summary>
    public static void DeleteBody(Campaign campaign, string bodyId)
    {
        GalaxyFile galaxy = campaign.Galaxy;
        if (galaxy.Bodies.FirstOrDefault(b => b.Id == bodyId) is not { } body)
        {
            return;
        }

        foreach (NodeData node in galaxy.Nodes.Where(n => n.BodyId == bodyId))
        {
            node.BodyId = null;
            node.Position = body.Position;
        }

        galaxy.Bodies.Remove(body);
    }

    /// <summary>
    /// Adds a node for <paramref name="levelId"/> on <paramref name="bodyId"/>, or at <paramref name="position"/>
    /// when there's no body. The first node of a galaxy becomes the start. Returns its id.
    /// </summary>
    public static string AddNode(Campaign campaign, string? bodyId, Vector3 position, string levelId)
    {
        GalaxyFile galaxy = campaign.Galaxy;
        string id = UniqueId(galaxy, "node-" + (bodyId ?? levelId));
        var node = new NodeData
        {
            Id = id,
            BodyId = bodyId,
            Position = bodyId is null ? Vec3.From(position) : null,
            LevelId = levelId,
        };
        galaxy.Nodes.Add(node);
        if (galaxy.Nodes.Count == 1 || !galaxy.Nodes.Any(n => n.Id == campaign.Info.StartNodeId))
        {
            campaign.Info.StartNodeId = id;
        }

        return id;
    }

    /// <summary>Deletes a node and every route into or out of it.</summary>
    public static void DeleteNode(Campaign campaign, string nodeId)
    {
        GalaxyFile galaxy = campaign.Galaxy;
        galaxy.Nodes.RemoveAll(n => n.Id == nodeId);
        galaxy.Links.RemoveAll(l => l.FromNodeId == nodeId || l.ToNodeId == nodeId);
    }

    /// <summary>
    /// Adds a one-way route. Returns false (and changes nothing) for a route to itself, a duplicate, or a node
    /// that doesn't exist.
    /// </summary>
    public static bool AddLink(Campaign campaign, string fromNodeId, string toNodeId)
    {
        GalaxyFile galaxy = campaign.Galaxy;
        if (fromNodeId == toNodeId || galaxy.Nodes.All(n => n.Id != fromNodeId) || galaxy.Nodes.All(n => n.Id != toNodeId) ||
            galaxy.Links.Any(l => l.FromNodeId == fromNodeId && l.ToNodeId == toNodeId))
        {
            return false;
        }

        galaxy.Links.Add(new LinkData { FromNodeId = fromNodeId, ToNodeId = toNodeId });
        return true;
    }

    /// <summary>Removes the route from one node to another, if there is one.</summary>
    public static bool RemoveLink(Campaign campaign, string fromNodeId, string toNodeId) =>
        campaign.Galaxy.Links.RemoveAll(l => l.FromNodeId == fromNodeId && l.ToNodeId == toNodeId) > 0;

    /// <summary>
    /// Moves a node onto <paramref name="bodyId"/>, or off its body to a free position where it was (null).
    /// </summary>
    public static void SetNodeBody(Campaign campaign, string nodeId, string? bodyId)
    {
        GalaxyFile galaxy = campaign.Galaxy;
        if (galaxy.Nodes.FirstOrDefault(n => n.Id == nodeId) is not { } node)
        {
            return;
        }

        if (bodyId is null)
        {
            Vector3 at = Galaxy.GalaxyLayout.Anchor(galaxy, node);
            node.BodyId = null;
            node.Position = Vec3.From(at);
        }
        else
        {
            node.BodyId = bodyId;
            node.Position = null;
        }
    }
}
