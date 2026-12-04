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
}

/// <summary>
/// Tracks the player's way through a level: the checkpoint rings and the goal. Crossing a ring's distance counts as
/// flying through it (the ring surrounds the whole screen box). Pure.
/// </summary>
public sealed class LevelProgress
{
    private readonly CheckpointsData _checkpoints;
    private float _distance;

    /// <summary>Creates the tracker for a level, starting at <paramref name="startDistance"/>.</summary>
    public LevelProgress(CheckpointsData checkpoints, float startDistance = 0f)
    {
        _checkpoints = checkpoints;
        ResetTo(startDistance);
        CheckpointDistance = startDistance;
    }

    /// <summary>Where a crash respawns the player: the last ring passed, or where the level started.</summary>
    public float CheckpointDistance { get; private set; }

    /// <summary>True once the goal has been reached.</summary>
    public bool IsComplete { get; private set; }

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

        return events;
    }

    /// <summary>Jumps back to <paramref name="distance"/> (a respawn), re-arming everything after it.</summary>
    public void ResetTo(float distance)
    {
        _distance = distance;
        IsComplete = distance >= _checkpoints.Goal;
    }

    private static bool Crossed(float? at, float from, float to) => at is { } a && from < a && to >= a;
}
