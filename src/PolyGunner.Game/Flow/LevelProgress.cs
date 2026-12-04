using PolyGunner.Game.Data;

namespace PolyGunner.Game.Flow;

/// <summary>Progress milestones passed in one step.</summary>
[Flags]
public enum ProgressEvents
{
    None = 0,
    MidwayPassed = 1,
    PreBossPassed = 2,
    GoalReached = 4,
    BossZoneEntered = 8,
    BossZoneLeft = 16,
}

/// <summary>
/// Tracks the player's way through a level: the checkpoint rings, the goal and any boss zones. Crossing a ring's
/// distance counts as flying through it (the ring surrounds the whole screen box). Pure.
/// </summary>
public sealed class LevelProgress
{
    private readonly CheckpointsData _checkpoints;
    private readonly IReadOnlyList<BossZonePlacement> _bossZones;
    private float _distance;
    private int _bossZone = -1;

    /// <summary>Creates the tracker for a level, starting at <paramref name="startDistance"/>.</summary>
    public LevelProgress(CheckpointsData checkpoints, IReadOnlyList<BossZonePlacement> bossZones, float startDistance = 0f)
    {
        _checkpoints = checkpoints;
        _bossZones = bossZones;
        ResetTo(startDistance);
        CheckpointDistance = startDistance;
    }

    /// <summary>Where a crash respawns the player: the last ring passed, or where the level started.</summary>
    public float CheckpointDistance { get; private set; }

    /// <summary>True once the goal has been reached.</summary>
    public bool IsComplete { get; private set; }

    /// <summary>The boss zone the player is in, if any.</summary>
    public BossZonePlacement? CurrentBossZone => _bossZone >= 0 ? _bossZones[_bossZone] : null;

    public float Goal => _checkpoints.Goal;

    public float? Midway => _checkpoints.Midway;

    public float? PreBoss => _checkpoints.PreBoss;

    /// <summary>Advances to <paramref name="distance"/> and reports what was passed on the way.</summary>
    public ProgressEvents Update(float distance)
    {
        ProgressEvents events = ProgressEvents.None;
        float from = _distance;
        _distance = distance;

        if (Crossed(_checkpoints.Midway, from, distance))
        {
            events |= ProgressEvents.MidwayPassed;
            CheckpointDistance = MathF.Max(CheckpointDistance, _checkpoints.Midway!.Value);
        }

        if (Crossed(_checkpoints.PreBoss, from, distance))
        {
            events |= ProgressEvents.PreBossPassed;
            CheckpointDistance = MathF.Max(CheckpointDistance, _checkpoints.PreBoss!.Value);
        }

        if (!IsComplete && distance >= _checkpoints.Goal)
        {
            IsComplete = true;
            events |= ProgressEvents.GoalReached;
        }

        int zone = ZoneAt(distance);
        if (zone != _bossZone)
        {
            if (_bossZone >= 0)
            {
                events |= ProgressEvents.BossZoneLeft;
            }

            if (zone >= 0)
            {
                events |= ProgressEvents.BossZoneEntered;
            }

            _bossZone = zone;
        }

        return events;
    }

    /// <summary>Jumps back to <paramref name="distance"/> (a respawn), re-arming everything after it.</summary>
    public void ResetTo(float distance)
    {
        _distance = distance;
        IsComplete = distance >= _checkpoints.Goal;
        _bossZone = ZoneAt(distance);
    }

    private static bool Crossed(float? at, float from, float to) => at is { } a && from < a && to >= a;

    private int ZoneAt(float distance)
    {
        for (int i = 0; i < _bossZones.Count; i++)
        {
            if (distance >= _bossZones[i].At && distance < _bossZones[i].At + _bossZones[i].Length)
            {
                return i;
            }
        }

        return -1;
    }
}
