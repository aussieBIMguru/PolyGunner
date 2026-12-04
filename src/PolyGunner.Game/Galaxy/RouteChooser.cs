using PolyGunner.Game.Data;

namespace PolyGunner.Game.Galaxy;

/// <summary>Where the map is in choosing and flying a route.</summary>
public enum RoutePhase
{
    /// <summary>Cycling the available routes (or waiting for Fire at the start).</summary>
    Choosing,

    /// <summary>The ship is flying the chosen route.</summary>
    Flying,

    /// <summary>Arrived (or confirmed with nowhere to fly): the map is done.</summary>
    Done,
}

/// <summary>
/// The galaxy map's choice: cycle the available routes, commit one with Fire, then fly it. Pure, so it's tested
/// without a window.
/// </summary>
public sealed class RouteChooser
{
    /// <summary>Seconds the ship takes to fly a route.</summary>
    public const float FlightSeconds = 1.8f;

    private readonly IReadOnlyList<LinkData> _routes;

    /// <summary>Starts choosing between <paramref name="routes"/> (empty: Fire just confirms).</summary>
    public RouteChooser(IReadOnlyList<LinkData> routes)
    {
        _routes = routes;
    }

    /// <summary>The routes on offer, in file order.</summary>
    public IReadOnlyList<LinkData> Routes => _routes;

    /// <summary>The highlighted route's index (0 when there are none).</summary>
    public int Index { get; private set; }

    /// <summary>The highlighted (or, once committed, chosen) route, or null when there are none.</summary>
    public LinkData? Highlighted => _routes.Count > 0 ? _routes[Index] : null;

    /// <summary>Where it is in the choose-and-fly sequence.</summary>
    public RoutePhase Phase { get; private set; }

    /// <summary>0..1 along the chosen route while flying (1 once done).</summary>
    public float Progress { get; private set; }

    /// <summary>Moves the highlight by <paramref name="direction"/> (wrapping). Returns true if it moved.</summary>
    public bool Cycle(int direction)
    {
        if (Phase != RoutePhase.Choosing || _routes.Count < 2 || direction == 0)
        {
            return false;
        }

        Index = (Index + Math.Sign(direction) + _routes.Count) % _routes.Count;
        return true;
    }

    /// <summary>Fire: fly the highlighted route, or finish straight away if there's nothing to fly.</summary>
    public void Commit()
    {
        if (Phase != RoutePhase.Choosing)
        {
            return;
        }

        Phase = _routes.Count > 0 ? RoutePhase.Flying : RoutePhase.Done;
        Progress = Phase == RoutePhase.Done ? 1f : 0f;
    }

    /// <summary>Advances the flight.</summary>
    public void Update(float deltaSeconds)
    {
        if (Phase != RoutePhase.Flying)
        {
            return;
        }

        Progress = MathF.Min(1f, Progress + (deltaSeconds / FlightSeconds));
        if (Progress >= 1f)
        {
            Phase = RoutePhase.Done;
        }
    }
}
