using System.Numerics;
using PolyGunner.Game.Crew;
using PolyGunner.Game.Enemies;
using PolyGunner.Game.Flight;
using PolyGunner.Game.World;

namespace PolyGunner.Game.Data;

/// <summary>A level turned into the runtime pieces the scene runs on.</summary>
public sealed class LevelRuntime
{
    public required LevelFile Level { get; init; }

    public required RailPath Rail { get; init; }

    public required PropField Props { get; init; }

    public required IReadOnlyList<Wave> Waves { get; init; }

    public required IReadOnlyList<CrewEventCue> CrewCues { get; init; }

    /// <summary>Where the level ends (clamped onto the rail).</summary>
    public float Goal => Math.Clamp(Level.Placements.Checkpoints.Goal, 1f, Rail.Length);

    /// <summary>True when the level has a ground plane.</summary>
    public bool HasGround => Level.Environment.Ground.Mode == GroundMode.Planet;
}

/// <summary>
/// Turns <see cref="LevelFile"/> data into runtime objects: the rail, the prop field (scatter plus hand-placed props),
/// the spawn table (waves plus tail chasers) and the crew cue list. Pure.
/// </summary>
public static class LevelBuilder
{
    /// <summary>
    /// The standard size of each prop kind; a placement's <see cref="PropPlacement.Scale"/> multiplies it,
    /// so (1, 1, 1) is always a sensible prop.
    /// </summary>
    public static Vector3 DefaultSize(PropPlacementKind kind) => kind switch
    {
        PropPlacementKind.Pillar => new Vector3(4f, 24f, 4f),
        PropPlacementKind.Block => new Vector3(9f, 6f, 6f),
        PropPlacementKind.Arch => new Vector3(14f),
        PropPlacementKind.Post => new Vector3(1.4f, 30f, 1.4f),
        _ => new Vector3(11f, 8f, 1f), // gate: half-size of an opening a little bigger than the screen box
    };

    /// <summary>Builds everything.</summary>
    public static LevelRuntime Build(LevelFile level)
    {
        RailPath rail = BuildRail(level);
        return new LevelRuntime
        {
            Level = level,
            Rail = rail,
            Props = new PropField(BuildProps(level, rail)),
            Waves = BuildWaves(level),
            CrewCues = BuildCrewCues(level),
        };
    }

    /// <summary>The rail; a level with fewer than two points gets a short straight one so it still loads.</summary>
    public static RailPath BuildRail(LevelFile level)
    {
        List<Vector3> points = [.. level.Rail.ControlPoints.Select(p => p.ToVector3())];
        if (points.Count < 2)
        {
            points = [new Vector3(0f, 8f, 0f), new Vector3(0f, 8f, -1000f)];
        }

        return new RailPath(points);
    }

    /// <summary>Scatter plus hand-placed props, unsorted.</summary>
    public static List<Prop> BuildProps(LevelFile level, RailPath rail)
    {
        var props = new List<Prop>();
        if (level.Scatter is { } scatter)
        {
            PropKind[] kinds = [.. scatter.Kinds.Select(ToPropKind).Distinct()];
            props.AddRange(PropField.Scatter(rail, scatter.Seed, scatter.Density, kinds));
        }

        bool hasGround = level.Environment.Ground.Mode == GroundMode.Planet;
        props.AddRange(level.Placements.Props.Select(p => ToProp(p, rail, hasGround)));
        return props;
    }

    /// <summary>Places one prop in the world from its rail-space placement.</summary>
    public static Prop ToProp(PropPlacement placement, RailPath rail, bool hasGround)
    {
        float at = Math.Clamp(placement.At, 0f, rail.Length);
        RailFrame frame = rail.Evaluate(at);
        float yaw = PropField.YawFacing(frame) + (placement.Yaw * MathF.PI / 180f);
        Vector3 scale = DefaultSize(placement.Kind) * placement.Scale.ToVector3();

        Vector3 position;
        if (placement.Kind == PropPlacementKind.Gate)
        {
            position = frame.ToWorld(new Vector2(placement.X, placement.Y));
        }
        else if (hasGround)
        {
            // Stand on the ground under the rail, raised by Y.
            Vector3 ground = new(frame.Position.X, 0f, frame.Position.Z);
            position = ground + (frame.Right * placement.X) + new Vector3(0f, placement.Y, 0f);
        }
        else
        {
            position = frame.ToWorld(new Vector2(placement.X, placement.Y));
        }

        return new Prop(ToPropKind(placement.Kind), at, position, yaw, scale);
    }

    /// <summary>The spawn table: waves plus each tail point as a Chaser wave coming from behind.</summary>
    public static List<Wave> BuildWaves(LevelFile level)
    {
        var waves = new List<Wave>();
        waves.AddRange(level.Placements.Waves.Select(ToWave));
        waves.AddRange(level.Placements.Tails.Select(ToWave));
        return waves;
    }

    /// <summary>One wave placement as a runtime wave.</summary>
    public static Wave ToWave(WavePlacement w) => new(w.At, w.Kind)
    {
        Count = Math.Max(1, w.Count),
        Offset = w.Offset.ToVector2(),
        Step = w.Step.ToVector2(),
        Ahead = w.Ahead,
        AheadStep = w.AheadStep,
        Direction = w.Direction,
        Bonus = w.Bonus,
    };

    /// <summary>A tail point as a Chaser wave (negative ahead: they start behind the player).</summary>
    public static Wave ToWave(TailPlacement t)
    {
        int count = Math.Max(1, t.Count);
        return new Wave(t.At, EnemyKind.Chaser)
        {
            Count = count,
            Offset = t.Offset.ToVector2(),
            Step = count > 1 ? t.Step.ToVector2() : Vector2.Zero,
            Ahead = -TailPlacement.Behind,
            AheadStep = count > 1 ? -TailPlacement.BehindStep : 0f,
        };
    }

    /// <summary>Crew cues. An unknown pilot falls back to the first wingmate (the validator reports it).</summary>
    public static List<CrewEventCue> BuildCrewCues(LevelFile level) =>
    [
        .. level.Placements.CrewEvents.Select(e =>
        {
            CrewEventKind kind = e.Kind switch
            {
                CrewEventPlacementKind.Intro => CrewEventKind.Intro,
                CrewEventPlacementKind.Rescue => CrewEventKind.Rescue,
                _ => CrewEventKind.Chase,
            };
            CrewMember who = Roster.TryParse(e.Who, out CrewMember member) ? member : Roster.Wingmates[0];
            return new CrewEventCue(e.At, kind, who);
        }),
        .. level.Placements.Assists.Select(a =>
        {
            bool named = Roster.TryParse(a.Who, out CrewMember member);
            return new CrewEventCue(a.At, CrewEventKind.Assist, named ? member : Roster.Wingmates[0], Anyone: !named);
        }),
    ];

    private static PropKind ToPropKind(PropPlacementKind kind) => kind switch
    {
        PropPlacementKind.Block => PropKind.Block,
        PropPlacementKind.Arch => PropKind.Arch,
        PropPlacementKind.Post => PropKind.Post,
        PropPlacementKind.Gate => PropKind.Gate,
        _ => PropKind.Pillar,
    };
}
