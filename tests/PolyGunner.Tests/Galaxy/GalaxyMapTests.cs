using System.Numerics;
using PolyGunner.Game.Data;
using PolyGunner.Game.Editing;
using PolyGunner.Game.Flow;
using PolyGunner.Game.Galaxy;

namespace PolyGunner.Tests.Galaxy;

public class GalaxyLayoutTests
{
    private static LevelResult Cleared() => new() { LevelId = "x", LevelName = "X", Lives = 3 };

    [Fact]
    public void NodeIcons_SitAboveTheirBody_PlusTheOffset()
    {
        GalaxyFile galaxy = DefaultCampaign.CreateGalaxy();
        NodeData node = galaxy.Nodes.First(n => n.BodyId == "verdance");
        var planet = (PlanetBody)galaxy.Bodies.First(b => b.Id == "verdance");

        Vector3 icon = GalaxyLayout.IconPosition(galaxy, node);

        Vector3 expected = planet.Position.ToVector3() + new Vector3(0f, planet.Planet.Radius, 0f) + node.IconOffset.ToVector3();
        Assert.Equal(expected, icon);
    }

    [Fact]
    public void AFreeNode_UsesItsOwnPosition()
    {
        var galaxy = new GalaxyFile();
        var node = new NodeData { Id = "n", Position = new Vec3(5f, 1f, -2f), IconOffset = new Vec3(0f, 2f, 0f) };
        galaxy.Nodes.Add(node);

        Assert.Equal(new Vector3(5f, 3f, -2f), GalaxyLayout.IconPosition(galaxy, node));
    }

    [Fact]
    public void AtTheStart_EveryRouteIsLocked_AndTheStartIsCurrent()
    {
        Campaign campaign = DefaultCampaign.Create();
        var run = new RunState(campaign.Info);

        Assert.All(campaign.Galaxy.Links, l => Assert.Equal(LinkState.Locked, GalaxyLayout.StateOf(l, run, null)));
        NodeData start = campaign.Galaxy.Nodes.First(n => n.Id == campaign.Info.StartNodeId);
        Assert.Equal(NodeState.Current, GalaxyLayout.StateOf(start, run, campaign.Galaxy));
    }

    [Fact]
    public void AfterClearing_RoutesOutAreAvailable_TheHighlightedOneStandsOut_AndFlownRoutesAreChosen()
    {
        Campaign campaign = DefaultCampaign.Create();
        GalaxyFile galaxy = campaign.Galaxy;
        var run = new RunState(campaign.Info);
        run.ClearLevel(Cleared());

        IReadOnlyList<LinkData> routes = run.AvailableLinks(galaxy);
        Assert.Equal(LinkState.Highlighted, GalaxyLayout.StateOf(routes[0], run, routes[0]));
        Assert.Equal(LinkState.Available, GalaxyLayout.StateOf(routes[1], run, routes[0]));
        Assert.Equal(NodeState.Open, GalaxyLayout.StateOf(galaxy.Nodes.First(n => n.Id == routes[1].ToNodeId), run, galaxy));

        string start = run.CurrentNodeId;
        Assert.True(run.MoveTo(galaxy, routes[1].ToNodeId));

        Assert.Equal(LinkState.Chosen, GalaxyLayout.StateOf(routes[1], run, null));
        Assert.Equal(LinkState.Locked, GalaxyLayout.StateOf(routes[0], run, null));
        Assert.Equal(NodeState.Cleared, GalaxyLayout.StateOf(galaxy.Nodes.First(n => n.Id == start), run, galaxy));
        Assert.Single(run.Travelled);
    }

    [Fact]
    public void TheRouteArc_StartsAndEndsOnTheNodes_AndLiftsInTheMiddle()
    {
        var a = new Vector3(0f, 0f, 0f);
        var b = new Vector3(100f, 0f, 0f);

        Assert.Equal(a, GalaxyLayout.AlongRoute(a, b, 0f));
        Assert.Equal(b.X, GalaxyLayout.AlongRoute(a, b, 1f).X, 3);
        Assert.Equal(0f, GalaxyLayout.AlongRoute(a, b, 1f).Y, 3);
        Assert.True(GalaxyLayout.AlongRoute(a, b, 0.5f).Y > 5f);
    }

    [Fact]
    public void Bounds_TakeInEveryBody()
    {
        GalaxyFile galaxy = DefaultCampaign.CreateGalaxy();
        (Vector3 centre, float radius) = GalaxyLayout.Bounds(galaxy);

        Assert.All(galaxy.Bodies, b => Assert.True(Vector3.Distance(centre, b.Position.ToVector3()) <= radius));
    }
}

public class GalaxyEditingTests
{
    [Fact]
    public void AddedBodies_GetUniqueIds_AtThePointGiven()
    {
        Campaign campaign = DefaultCampaign.Create();
        string a = GalaxyEditing.AddBody(campaign, BodyKind.Planet, new Vector3(1f, 2f, 3f));
        string b = GalaxyEditing.AddBody(campaign, BodyKind.Planet, Vector3.Zero);

        Assert.NotEqual(a, b);
        Assert.Equal(new Vec3(1f, 2f, 3f), campaign.Galaxy.Bodies.First(x => x.Id == a).Position);
        Assert.IsType<PlanetBody>(campaign.Galaxy.Bodies.First(x => x.Id == b));
    }

    [Fact]
    public void DeletingABody_LeavesItsNodesWhereTheyWere()
    {
        Campaign campaign = DefaultCampaign.Create();
        BodyData verdance = campaign.Galaxy.Bodies.First(b => b.Id == "verdance");
        NodeData node = campaign.Galaxy.Nodes.First(n => n.BodyId == "verdance");

        GalaxyEditing.DeleteBody(campaign, "verdance");

        Assert.Null(node.BodyId);
        Assert.Equal(verdance.Position, node.Position);
        Assert.DoesNotContain(CampaignValidator.Validate(campaign), i => i.Severity == IssueSeverity.Error && i.Target.Path.Contains(node.Id));
    }

    [Fact]
    public void Links_RefuseSelfAndDuplicates_AndDeletingANodeDropsItsRoutes()
    {
        Campaign campaign = DefaultCampaign.Create();
        int before = campaign.Galaxy.Links.Count;

        Assert.False(GalaxyEditing.AddLink(campaign, "node-cinder", "node-cinder"));
        Assert.False(GalaxyEditing.AddLink(campaign, "node-test-range", "node-cinder"));
        Assert.True(GalaxyEditing.AddLink(campaign, "node-cinder", "node-veil"));
        Assert.Equal(before + 1, campaign.Galaxy.Links.Count);

        GalaxyEditing.DeleteNode(campaign, "node-veil");
        Assert.DoesNotContain(campaign.Galaxy.Links, l => l.FromNodeId == "node-veil" || l.ToNodeId == "node-veil");
        Assert.True(GalaxyEditing.RemoveLink(campaign, "node-test-range", "node-cinder"));
    }

    [Fact]
    public void AnUnlinkedNode_IsFlaggedAsUnreachable_UntilARouteReachesIt()
    {
        Campaign campaign = DefaultCampaign.Create();
        string body = GalaxyEditing.AddBody(campaign, BodyKind.Nebula, Vector3.Zero);
        string node = GalaxyEditing.AddNode(campaign, body, Vector3.Zero, DefaultCampaign.TestRangeId);

        Assert.Contains(CampaignValidator.Validate(campaign), i => i.Target.Path == $"nodes[{node}]");

        GalaxyEditing.AddLink(campaign, "node-ironhold", node);
        Assert.DoesNotContain(CampaignValidator.Validate(campaign), i => i.Target.Path == $"nodes[{node}]");
    }

    [Fact]
    public void TheFirstNodeOfAnEmptyGalaxy_BecomesTheStart()
    {
        Campaign campaign = DefaultCampaign.Create();
        campaign.Galaxy = new GalaxyFile();
        campaign.Info.StartNodeId = string.Empty;

        string node = GalaxyEditing.AddNode(campaign, null, new Vector3(4f, 0f, 0f), DefaultCampaign.TestRangeId);

        Assert.Equal(node, campaign.Info.StartNodeId);
        Assert.Equal(new Vec3(4f, 0f, 0f), campaign.Galaxy.Nodes[0].Position);
    }

    [Fact]
    public void MovingANodeOffItsBody_KeepsItInPlace()
    {
        Campaign campaign = DefaultCampaign.Create();
        NodeData node = campaign.Galaxy.Nodes.First(n => n.BodyId == "cinder");
        Vector3 before = GalaxyLayout.Anchor(campaign.Galaxy, node);

        GalaxyEditing.SetNodeBody(campaign, node.Id, null);

        Assert.Null(node.BodyId);
        Assert.Equal(before, GalaxyLayout.Anchor(campaign.Galaxy, node));
    }
}

public class RouteChooserTests
{
    private static readonly LinkData _a = new() { FromNodeId = "s", ToNodeId = "a" };
    private static readonly LinkData _b = new() { FromNodeId = "s", ToNodeId = "b" };

    [Fact]
    public void Cycling_Wraps_BothWays()
    {
        var chooser = new RouteChooser([_a, _b]);

        Assert.Same(_a, chooser.Highlighted);
        Assert.True(chooser.Cycle(1));
        Assert.Same(_b, chooser.Highlighted);
        Assert.True(chooser.Cycle(1));
        Assert.Same(_a, chooser.Highlighted);
        Assert.True(chooser.Cycle(-1));
        Assert.Same(_b, chooser.Highlighted);
    }

    [Fact]
    public void OneRoute_DoesntCycle()
    {
        var chooser = new RouteChooser([_a]);
        Assert.False(chooser.Cycle(1));
    }

    [Fact]
    public void Committing_FliesTheRoute_ThenIsDone()
    {
        var chooser = new RouteChooser([_a, _b]);
        chooser.Cycle(1);
        chooser.Commit();

        Assert.Equal(RoutePhase.Flying, chooser.Phase);
        Assert.False(chooser.Cycle(1)); // locked in once flying
        Assert.Same(_b, chooser.Highlighted);

        for (int i = 0; i < 100 && chooser.Phase == RoutePhase.Flying; i++)
        {
            chooser.Update(0.05f);
        }

        Assert.Equal(RoutePhase.Done, chooser.Phase);
        Assert.Equal(1f, chooser.Progress);
    }

    [Fact]
    public void NoRoutes_FireIsDoneAtOnce()
    {
        var chooser = new RouteChooser([]);
        chooser.Commit();

        Assert.Equal(RoutePhase.Done, chooser.Phase);
        Assert.Null(chooser.Highlighted);
    }
}
