using System.Numerics;
using PolyGunner.Game.Enemies;
using PolyGunner.Game.Flight;

namespace PolyGunner.Game.Data;

/// <summary>
/// The editor's data API: pure operations on <see cref="LevelFile"/>s that the editor's commands call, and that
/// code (the default campaign, tests) can use too. None of these touch rendering or the disk.
/// </summary>
public static class LevelEditing
{
    /// <summary>Rail length of a level (0 if the rail is incomplete).</summary>
    public static float RailLength(LevelFile level) =>
        level.Rail.ControlPoints.Count < 2 ? 0f : LevelBuilder.BuildRail(level).Length;

    /// <summary>Seconds to fly the level at base speed.</summary>
    public static float DurationSeconds(LevelFile level) =>
        level.Placements.Checkpoints.Goal / MathF.Max(1f, level.Rail.BaseSpeed);

    /// <summary>
    /// A gently weaving rail like the test course's: a straight run-in, then left/right weave and rolling altitude.
    /// </summary>
    public static List<Vec3> WeavingRail(int pointCount, int seed, float spacing = 200f)
    {
        float phase = seed * 1.7f;
        float weaveA = 40f + ((seed * 13) % 25);
        float weaveB = 12f + ((seed * 7) % 15);

        var points = new List<Vec3>(pointCount);
        for (int i = 0; i < pointCount; i++)
        {
            float weave = i < 3 ? 0f : (weaveA * MathF.Sin(((i - 3) * 0.33f) + phase)) + (weaveB * MathF.Sin(((i - 3) * 0.85f) + phase));
            if (i >= 3)
            {
                weave -= weaveA * MathF.Sin(phase) + weaveB * MathF.Sin(phase); // start the weave from the centre line
            }

            float altitude = 8f + (i < 3 ? 0f : 2.5f * MathF.Sin((i * 0.45f) + phase));
            points.Add(new Vec3(weave, altitude, -i * spacing));
        }

        return points;
    }

    /// <summary>
    /// Makes a shorter variation of <paramref name="source"/>: a new rail, the source's placements that still fit,
    /// a different environment and fresh checkpoints. Space levels lose ground-only content (scatter, turrets)
    /// and gain a few gates to fly through.
    /// </summary>
    public static LevelFile CreateVariation(LevelFile source, string id, string name, int seed, int pointCount, EnvironmentPreset preset)
    {
        LevelFile level = CampaignJson.Clone(source);
        level.Id = id;
        level.Name = name;
        level.PlanetName = null;
        level.Rail.ControlPoints = WeavingRail(pointCount, seed);
        ApplyPreset(level, preset);

        float length = RailLength(level);
        float goal = MathF.Floor((length - 60f) / 10f) * 10f;
        bool space = level.Environment.Ground.Mode == GroundMode.None;

        PlacementsData p = level.Placements;
        p.Waves.RemoveAll(w => w.At > goal - 250f || (space && EnemyKinds.NeedsGround(w.Kind)));
        p.Tails.RemoveAll(t => t.At > goal - 250f);
        p.Assists.RemoveAll(a => a.At > goal - 250f);
        p.Props.RemoveAll(prop => prop.At > goal - 50f);

        // Spread the crew events over the new length, keeping their order and the intro.
        List<CrewEventPlacement> events = [.. p.CrewEvents.Where(e => e.Kind != CrewEventPlacementKind.Intro)];
        int keep = Math.Clamp((int)(goal / 1500f), 2, events.Count);
        p.CrewEvents = [.. p.CrewEvents.Where(e => e.Kind == CrewEventPlacementKind.Intro)];
        for (int i = 0; i < keep; i++)
        {
            CrewEventPlacement e = events[i];
            p.CrewEvents.Add(e with { At = MathF.Round(goal * (i + 0.55f) / (keep + 0.5f)) });
        }

        // Zones keep their mix with a fresh seed; space has no ground for towers, blocks and arches to stand on.
        p.ScatterZones.RemoveAll(z => !z.WholeLevel && z.At > goal - 100f);
        foreach (ScatterZone zone in p.ScatterZones)
        {
            zone.Seed = seed + zone.Seed;
            if (space)
            {
                zone.Kinds.RemoveAll(k => k is ScatterKind.Pillar or ScatterKind.Block or ScatterKind.Arch);
            }
        }

        p.ScatterZones.RemoveAll(z => z.Kinds.Count == 0);
        if (space)
        {
            for (float at = 600f; at < goal - 200f; at += 900f)
            {
                p.Props.Add(new PropPlacement { Kind = PropPlacementKind.Gate, At = at, X = 0f, Y = 0.75f });
            }
        }

        p.Checkpoints = new CheckpointsData
        {
            Midway = MathF.Round(goal * 0.5f / 10f) * 10f,
            PreBoss = MathF.Round(goal * 0.85f / 10f) * 10f,
            Goal = goal,
        };
        level.Boss = BossCatalog.None;
        return level;
    }

    /// <summary>Replaces the level's environment with a fresh copy of a preset.</summary>
    public static void ApplyPreset(LevelFile level, EnvironmentPreset preset)
    {
        // The music isn't part of the look: keep the level's track.
        string music = level.Environment.Music;
        level.Environment = EnvironmentPresets.Create(preset);
        level.Environment.Music = music;
    }

    /// <summary>
    /// Reshapes the rail. Placements live in rail space, so they stay at the same distance and box offset;
    /// anything now past the end is pulled back onto the rail.
    /// </summary>
    public static void SetRail(LevelFile level, IEnumerable<Vector3> controlPoints)
    {
        level.Rail.ControlPoints = [.. controlPoints.Select(Vec3.From)];
        float length = RailLength(level);
        if (length <= 0f)
        {
            return;
        }

        CheckpointsData c = level.Placements.Checkpoints;
        c.Goal = MathF.Min(c.Goal, length);
    }
}
