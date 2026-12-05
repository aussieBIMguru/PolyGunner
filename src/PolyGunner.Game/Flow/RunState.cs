using PolyGunner.Game.Combat;
using PolyGunner.Game.Data;

namespace PolyGunner.Game.Flow;

/// <summary>How a wingmate came out of a level.</summary>
public enum WingmateStatus
{
    /// <summary>Flew it and came home unhurt.</summary>
    Ok,

    /// <summary>Came home with damage (repaired in full before the next level).</summary>
    Damaged,

    /// <summary>Shot down this level: sits out the next mission, then comes back repaired.</summary>
    Downed,

    /// <summary>Sat this one out after being shot down last time: back, repaired, for the next.</summary>
    Resting,
}

/// <summary>How a level ended for one wingmate.</summary>
/// <param name="PilotId">Who.</param>
/// <param name="Health">Hidden health left (0 = shot down, or sitting this one out).</param>
/// <param name="Kills">Kills this level.</param>
/// <param name="Status">How they came out of it.</param>
public readonly record struct WingmateResult(string PilotId, int Health, int Kills, WingmateStatus Status = WingmateStatus.Ok)
{
    /// <summary>True if they're still flying.</summary>
    public bool IsAlive => Health > 0;

    /// <summary>The status for a wingmate who came in with <paramref name="startHealth"/> and left with <paramref name="endHealth"/>.</summary>
    public static WingmateStatus StatusFor(int startHealth, int endHealth) =>
        startHealth <= 0 ? WingmateStatus.Resting
        : endHealth <= 0 ? WingmateStatus.Downed
        : endHealth < Crew.Wingmate.MaxHealth ? WingmateStatus.Damaged
        : WingmateStatus.Ok;
}

/// <summary>The outcome of a cleared level, for the level-clear screen and the run.</summary>
public sealed record LevelResult
{
    public required string LevelId { get; init; }

    public required string LevelName { get; init; }

    public int Hits { get; init; }

    public IReadOnlyList<WingmateResult> Wingmates { get; init; } = [];

    /// <summary>Laser tier at the goal (carried into the next level).</summary>
    public LaserTier LaserTier { get; init; }

    /// <summary>Lives left at the goal.</summary>
    public int Lives { get; init; }

    /// <summary>Shots the player fired over the level.</summary>
    public int ShotsFired { get; init; }

    /// <summary>Shots that struck something.</summary>
    public int ShotsHit { get; init; }

    /// <summary>Share of shots that struck something, 0..1.</summary>
    public float HitRate => ShotsFired == 0 ? 0f : Math.Clamp(ShotsHit / (float)ShotsFired, 0f, 1f);

    /// <summary>Bonus hits for the clear: wingmates brought home and lives in hand.</summary>
    public int Bonus => (Wingmates.Count(w => w.IsAlive) * 10) + (Lives * 5);
}

/// <summary>
/// One play-through of a campaign: what carries from level to level (lives, bombs, laser tier, wingmate health)
/// and where on the galaxy map the player has been. Pure; the scenes read and update it.
/// </summary>
public sealed class RunState
{
    private readonly HashSet<string> _cleared = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _wingmateHealth = new(StringComparer.Ordinal);
    private readonly List<LinkData> _travelled = [];

    /// <summary>Starts a run with the campaign's settings, at its start node.</summary>
    public RunState(CampaignFile campaign, int wingmateHealth = Crew.Wingmate.MaxHealth)
    {
        Settings = campaign.Settings;
        Lives = Math.Max(1, campaign.Settings.StartingLives);
        Bombs = Math.Max(0, campaign.Settings.StartingBombs);
        CurrentNodeId = campaign.StartNodeId;
        foreach (string pilot in campaign.Settings.Wingmates)
        {
            _wingmateHealth[pilot] = wingmateHealth;
        }
    }

    /// <summary>The squad and ship this run flies.</summary>
    public CampaignSettings Settings { get; }

    public int Lives { get; private set; }

    public int Bombs { get; set; }

    public LaserTier LaserTier { get; set; } = LaserTier.Single;

    /// <summary>Enemies the player has shot down across the run (plus clear bonuses).</summary>
    public int TotalHits { get; private set; }

    /// <summary>The node the player is at (just cleared, or about to play).</summary>
    public string CurrentNodeId { get; private set; }

    /// <summary>Nodes whose levels have been cleared this run.</summary>
    public IReadOnlyCollection<string> ClearedNodes => _cleared;

    /// <summary>True once the player has run out of lives.</summary>
    public bool IsGameOver => Lives <= 0;

    /// <summary>Hidden health per wingmate (0 = shot down: sitting out the next mission).</summary>
    public IReadOnlyDictionary<string, int> WingmateHealth => _wingmateHealth;

    /// <summary>Wingmates still flying.</summary>
    public IEnumerable<string> WingmatesAlive => _wingmateHealth.Where(p => p.Value > 0).Select(p => p.Key);

    /// <summary>True if <paramref name="nodeId"/> has been cleared.</summary>
    public bool IsCleared(string nodeId) => _cleared.Contains(nodeId);

    /// <summary>Loses a life. Returns true if that was the last one (game over).</summary>
    public bool LoseLife()
    {
        Lives = Math.Max(0, Lives - 1);
        return IsGameOver;
    }

    /// <summary>Adds lives (a 1-up, or a debug key).</summary>
    public void AddLife() => Lives++;

    /// <summary>
    /// Records a cleared level at the current node and carries its state forward. A wingmate who made it home is fully
    /// repaired; one shot down sits out the next mission (health 0), and one who sat this mission out comes back fully repaired.
    /// </summary>
    public void ClearLevel(LevelResult result)
    {
        _cleared.Add(CurrentNodeId);
        TotalHits += result.Hits + result.Bonus;
        LaserTier = result.LaserTier;
        Lives = result.Lives;
        foreach (WingmateResult wingmate in result.Wingmates)
        {
            _wingmateHealth[wingmate.PilotId] = wingmate.Status != WingmateStatus.Resting && wingmate.Health <= 0
                ? 0
                : Crew.Wingmate.MaxHealth;
        }
    }

    /// <summary>Records a wingmate's health mid-level (a checkpoint, or the level's end).</summary>
    public void SetWingmateHealth(string pilotId, int health) => _wingmateHealth[pilotId] = Math.Max(0, health);

    /// <summary>Routes out of the current node to nodes not yet cleared, in file order.</summary>
    public IReadOnlyList<LinkData> AvailableLinks(GalaxyFile galaxy) =>
        [.. galaxy.Links.Where(l => l.FromNodeId == CurrentNodeId && !_cleared.Contains(l.ToNodeId))];

    /// <summary>
    /// True when the current node is cleared and nothing uncleared leads on from it: the campaign is over.
    /// </summary>
    public bool IsCampaignComplete(GalaxyFile galaxy) => IsCleared(CurrentNodeId) && AvailableLinks(galaxy).Count == 0;

    /// <summary>
    /// The node to play next without choosing a route: the current one if it hasn't been cleared yet (the start).
    /// </summary>
    public bool NeedsToPlayCurrent => !IsCleared(CurrentNodeId);

    /// <summary>Travels along a link to its destination. Returns false if it isn't an available route.</summary>
    public bool MoveTo(GalaxyFile galaxy, string nodeId)
    {
        if (!AvailableLinks(galaxy).Any(l => l.ToNodeId == nodeId))
        {
            return false;
        }

        _travelled.Add(new LinkData { FromNodeId = CurrentNodeId, ToNodeId = nodeId });
        CurrentNodeId = nodeId;
        return true;
    }

    /// <summary>The routes flown so far this run, in order (the map draws them bright).</summary>
    public IReadOnlyList<LinkData> Travelled => _travelled;

    /// <summary>True if the run has flown from <paramref name="fromNodeId"/> to <paramref name="toNodeId"/>.</summary>
    public bool HasTravelled(string fromNodeId, string toNodeId) =>
        _travelled.Any(l => l.FromNodeId == fromNodeId && l.ToNodeId == toNodeId);
}
