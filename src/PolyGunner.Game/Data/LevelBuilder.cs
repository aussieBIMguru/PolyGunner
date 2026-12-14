using System.Numerics;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Crew;
using PolyGunner.Game.Meshes;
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

    /// <summary>True when reaching the goal starts a boss fight rather than ending the level.</summary>
    public bool HasBoss => BossCatalog.HasBoss(Level.Boss);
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
        PropPlacementKind.RiseTower => new Vector3(5f, 18f, 5f),
        PropPlacementKind.CrossBar => new Vector3(26f, 1.8f, 1.6f),
        PropPlacementKind.Asteroid => new Vector3(5f),
        PropPlacementKind.Boulder => new Vector3(14f, 20f, 14f),
        PropPlacementKind.Hill => new Vector3(54f, 20f, 40f),
        PropPlacementKind.Skyscraper => new Vector3(16f, 64f, 16f),
        PropPlacementKind.Hangar or PropPlacementKind.HangarDoor => new Vector3(15f, 22f, 90f),
        PropPlacementKind.ShootGate or PropPlacementKind.CycleGate or PropPlacementKind.Shutter => new Vector3(9f, 6.5f, 1f),
        PropPlacementKind.LavaPlume => new Vector3(3.5f, 30f, 1f),
        PropPlacementKind.TallTree => new Vector3(11f, 34f, 11f),
        PropPlacementKind.Station => new Vector3(StationHalfWidth, StationHalfHeight, 600f),
        _ => new Vector3(11f, 8f, 1f), // gate: half-size of an opening a little bigger than the screen box
    };

    /// <summary>How far a boss level's rail runs on, straight, past its last control point: the boss arena.</summary>
    public const float BossArenaLength = 24000f;

    /// <summary>Spacing between capital ships in an armada zone at density 1.</summary>
    public const float ArmadaSpacing = 150f;

    /// <summary>How far ahead of the player capital ships appear.</summary>
    public const float ArmadaAhead = 260f;

    /// <summary>A station's default half-width and half-height: its opening is a little inside the screen box.</summary>
    public const float StationHalfWidth = 10.8f, StationHalfHeight = 8f;

    /// <summary>A station is built of sections this long.</summary>
    public const float StationSection = 60f;

    /// <summary>Where along a station its reactor stands (the rest is the escape run).</summary>
    public const float StationReactorShare = 0.7f;

    /// <summary>Builds everything.</summary>
    public static LevelRuntime Build(LevelFile level)
    {
        RailPath rail = BuildRail(level, extendForBoss: BossCatalog.HasBoss(level.Boss));
        return new LevelRuntime
        {
            Level = level,
            Rail = rail,
            Props = new PropField(BuildProps(level, rail)),
            Waves = BuildWaves(level, rail),
            CrewCues = BuildCrewCues(level),
        };
    }

    /// <summary>
    /// The rail; a level with fewer than two points gets a short straight one so it still loads. With
    /// <paramref name="extendForBoss"/> the rail runs on straight and level past its end for
    /// <see cref="BossArenaLength"/>, so a boss fight can go on as long as it takes.
    /// </summary>
    public static RailPath BuildRail(LevelFile level, bool extendForBoss = false)
    {
        List<Vector3> points = [.. level.Rail.ControlPoints.Select(p => p.ToVector3())];
        if (points.Count < 2)
        {
            points = [new Vector3(0f, 8f, 0f), new Vector3(0f, 8f, -1000f)];
        }

        if (extendForBoss)
        {
            Vector3 last = points[^1];
            Vector3 heading = (last - points[^2]) with { Y = 0f };
            heading = heading.LengthSquared() > 1e-6f ? Vector3.Normalize(heading) : -Vector3.UnitZ;
            const float step = 400f;
            for (float d = step; d <= BossArenaLength; d += step)
            {
                points.Add(last + (heading * d));
            }
        }

        return new RailPath(points);
    }

    /// <summary>
    /// The level's own length: the end of its rail as authored, before any boss arena is added. Zones stop here,
    /// or at the goal on a boss level so the arena stays clear.
    /// </summary>
    public static float ZoneLimit(LevelFile level, RailPath rail)
    {
        float authored = level.Rail.ControlPoints.Count >= 2 ? BuildRail(level).Length : rail.Length;
        float limit = Math.Min(authored, rail.Length);
        return BossCatalog.HasBoss(level.Boss) ? Math.Min(limit, level.Placements.Checkpoints.Goal) : limit;
    }

    /// <summary>How far past the goal a canopy floor carries on under a boss fight.</summary>
    public const float ArenaCanopyLength = 9000f;

    /// <summary>Scatter zones plus hand-placed props, unsorted.</summary>
    public static List<Prop> BuildProps(LevelFile level, RailPath rail)
    {
        var props = new List<Prop>();
        bool hasGround = level.Environment.Ground.Mode == GroundMode.Planet;
        float limit = ZoneLimit(level, rail);
        foreach (ScatterZone zone in level.Placements.ScatterZones)
        {
            (float from, float to) = zone.Span(limit);
            if (to <= from)
            {
                continue;
            }

            PropKind[] still = [.. zone.Kinds.Where(k => k is ScatterKind.Pillar or ScatterKind.Block or ScatterKind.Arch)
                .Select(k => k switch { ScatterKind.Block => PropKind.Block, ScatterKind.Arch => PropKind.Arch, _ => PropKind.Pillar })
                .Distinct()];
            if (still.Length > 0)
            {
                props.AddRange(PropField.Scatter(rail, zone.Seed, zone.Density, still, from, to));
            }

            if (zone.Kinds.Contains(ScatterKind.RiseTower))
            {
                props.AddRange(ZoneScatter.RiseTowers(rail, from, to, zone.Seed, zone.Density, hasGround));
            }

            if (zone.Kinds.Contains(ScatterKind.CrossBars))
            {
                props.AddRange(ZoneScatter.CrossBars(rail, from, to, zone.Seed, zone.Density));
            }

            if (zone.Kinds.Contains(ScatterKind.Asteroids))
            {
                props.AddRange(ZoneScatter.Asteroids(rail, from, to, zone.Seed, zone.Density));
            }

            if (zone.Kinds.Contains(ScatterKind.Boulders))
            {
                props.AddRange(ZoneScatter.Boulders(rail, from, to, zone.Seed, zone.Density, hasGround));
            }

            if (zone.Kinds.Contains(ScatterKind.Skyscrapers))
            {
                props.AddRange(ZoneScatter.Skyscrapers(rail, from, to, zone.Seed, zone.Density, hasGround));
            }

            if (zone.Kinds.Contains(ScatterKind.Canopy))
            {
                props.AddRange(ZoneScatter.Canopy(rail, from, to, zone.Seed, zone.Density, hasGround));

                // The boss arena runs on past the zone limit: keep the treetop floor going under the fight.
                if (hasGround && to >= limit - 1f && limit < rail.Length)
                {
                    props.AddRange(ZoneScatter.CanopyFloor(rail, limit, MathF.Min(rail.Length, limit + ArenaCanopyLength), zone.Seed, 12f, 3));
                }
            }
        }

        ClearRoundPlacements(props, level.Placements.Props, rail);

        // Interactive obstacles run as enemies (see BuildWaves); a hangar door still brings its tunnel as scenery.
        foreach (PropPlacement placement in level.Placements.Props)
        {
            if (placement.Kind == PropPlacementKind.HangarDoor)
            {
                props.Add(ToProp(placement with { Kind = PropPlacementKind.Hangar }, rail, hasGround));
            }
            else if (placement.Kind == PropPlacementKind.Station)
            {
                props.AddRange(StationSections(placement, rail));
            }
            else if (!PropPlacementKinds.IsInteractive(placement.Kind))
            {
                props.Add(ToProp(placement, rail, hasGround));
            }
        }

        return props;
    }

    /// <summary>
    /// Takes scattered landmarks (boulders, hills, skyscrapers) out of the flight path round anything placed to fly
    /// through - gates, shutters, hangars - so a scattered rock never blocks an opening.
    /// </summary>
    private static void ClearRoundPlacements(List<Prop> props, IEnumerable<PropPlacement> placements, RailPath rail)
    {
        List<(float From, float To)> clear = [];
        foreach (PropPlacement placement in placements)
        {
            if (placement.Kind is PropPlacementKind.Gate or PropPlacementKind.ShootGate or PropPlacementKind.CycleGate
                or PropPlacementKind.Shutter or PropPlacementKind.Hangar or PropPlacementKind.HangarDoor or PropPlacementKind.Station)
            {
                float half = placement.Kind is PropPlacementKind.Hangar or PropPlacementKind.HangarDoor or PropPlacementKind.Station
                    ? DefaultSize(placement.Kind).Z * placement.Scale.Z * 0.5f
                    : 0f;
                clear.Add((placement.At - half - 45f, placement.At + half + 45f));
            }
        }

        if (clear.Count == 0)
        {
            return;
        }

        props.RemoveAll(prop =>
        {
            if (prop.Kind is not (PropKind.Boulder or PropKind.Hill or PropKind.Skyscraper or PropKind.TallTree) ||
                !clear.Any(c => prop.RailDistance >= c.From && prop.RailDistance <= c.To))
            {
                return false;
            }

            RailFrame frame = rail.Evaluate(prop.RailDistance);
            float lateral = MathF.Abs(Vector3.Dot(prop.Position - frame.Position, frame.Right));
            return lateral - (MathF.Max(prop.Scale.X, prop.Scale.Z) * 0.5f) < 16f;
        });
    }

    /// <summary>
    /// The enemy wave that puts an interactive obstacle in place: it triggers <see cref="Obstacles.SpawnAhead"/> before
    /// the obstacle's spot, so it's standing there before it comes into view.
    /// </summary>
    public static Wave ObstacleWave(PropPlacement placement, RailPath rail)
    {
        float at = Math.Clamp(placement.At, 0f, rail.Length);
        Vector3 size = DefaultSize(placement.Kind) * placement.Scale.ToVector3();
        Vector2 offset = new(placement.X, placement.Y);
        float spawnAt = at;
        if (placement.Kind == PropPlacementKind.HangarDoor)
        {
            // The door fills the tunnel's mouth, at the near end, standing on the ground.
            spawnAt = Math.Max(0f, at - (size.Z * 0.5f));
            float halfHeight = size.Y * LandmarkMeshes.HangarOpeningHeight * 0.5f;
            offset = new Vector2(placement.X, RailSpace.GroundY(rail, spawnAt) + placement.Y + halfHeight);
            size = new Vector3(size.X * LandmarkMeshes.HangarOpeningWidth, halfHeight, 1f);
        }

        return new Wave(spawnAt - Obstacles.SpawnAhead, PropPlacementKinds.ObstacleKind(placement.Kind))
        {
            Offset = offset,
            Ahead = Obstacles.SpawnAhead,
            Size = size,
            Variant = placement.Variant,
        };
    }

    /// <summary>Places one prop in the world from its rail-space placement.</summary>
    public static Prop ToProp(PropPlacement placement, RailPath rail, bool hasGround)
    {
        float at = Math.Clamp(placement.At, 0f, rail.Length);
        RailFrame frame = rail.Evaluate(at);
        float yaw = PropField.YawFacing(frame) + (placement.Yaw * MathF.PI / 180f);
        Vector3 scale = DefaultSize(placement.Kind) * placement.Scale.ToVector3();

        Vector3 position;
        if (PropPlacementKinds.IsBoxCentred(placement.Kind))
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

        var prop = new Prop(ToPropKind(placement.Kind), at, position, yaw, scale);

        // Moving props start somewhere in their cycle chosen by where they stand, so a row doesn't move in lockstep.
        float phase = Hash.Unit((int)(at * 10f), (int)(placement.X * 10f), 77);
        return placement.Kind switch
        {
            PropPlacementKind.RiseTower => prop with { Period = 3.6f, Phase = phase },
            PropPlacementKind.CrossBar => prop with { Period = 3f, Phase = phase, Travel = frame.Up * 5f },
            PropPlacementKind.Asteroid => prop with { Period = 8f + (phase * 6f), Phase = phase },
            _ => prop,
        };
    }

    /// <summary>The spawn table: waves, each tail point as a Chaser wave coming from behind, and armada zones' ships.</summary>
    public static List<Wave> BuildWaves(LevelFile level, RailPath? rail = null)
    {
        var waves = new List<Wave>();
        waves.AddRange(level.Placements.Waves.Select(ToWave));
        waves.AddRange(level.Placements.Tails.Select(ToWave));
        rail ??= BuildRail(level, BossCatalog.HasBoss(level.Boss));
        float limit = ZoneLimit(level, rail);
        foreach (ScatterZone zone in level.Placements.ScatterZones.Where(z => z.Kinds.Contains(ScatterKind.Armada)))
        {
            (float from, float to) = zone.Span(limit);
            waves.AddRange(ArmadaWaves(from, to, zone.Seed, zone.Density));
        }

        foreach (ScatterZone zone in level.Placements.ScatterZones.Where(z => z.Kinds.Contains(ScatterKind.LavaPlumes)))
        {
            (float from, float to) = zone.Span(limit);
            waves.AddRange(LavaPlumeWaves(from, to, zone.Seed, zone.Density));
        }

        foreach (ScatterZone zone in level.Placements.ScatterZones.Where(z => z.Kinds.Contains(ScatterKind.Derelicts)))
        {
            (float from, float to) = zone.Span(limit);
            waves.AddRange(DerelictWaves(from, to, zone.Seed, zone.Density));
        }

        waves.AddRange(level.Placements.Props.Where(p => PropPlacementKinds.IsInteractive(p.Kind)).Select(p => ObstacleWave(p, rail)));
        foreach (PropPlacement station in level.Placements.Props.Where(p => p.Kind == PropPlacementKind.Station))
        {
            waves.AddRange(StationWaves(station, rail));
        }

        return waves;
    }

    /// <summary>A station's span along the rail: (entrance, reactor, exit).</summary>
    public static (float Start, float Reactor, float End) StationSpan(PropPlacement station, RailPath rail)
    {
        float length = MathF.Max(StationSection * 3f, DefaultSize(PropPlacementKind.Station).Z * station.Scale.Z);
        float start = Math.Clamp(station.At, 0f, rail.Length);
        float end = MathF.Min(rail.Length, start + length);
        return (start, start + ((end - start) * StationReactorShare), end);
    }

    /// <summary>
    /// A station's tunnel: sections end to end from its entrance, each following the rail, the ones past the reactor
    /// in meltdown red.
    /// </summary>
    public static List<Prop> StationSections(PropPlacement station, RailPath rail)
    {
        var props = new List<Prop>();
        (float start, float reactor, float end) = StationSpan(station, rail);
        Vector3 size = DefaultSize(PropPlacementKind.Station) * station.Scale.ToVector3();
        for (float d = start; d < end - 1f; d += StationSection)
        {
            float length = MathF.Min(StationSection, end - d);
            float middle = d + (length * 0.5f);
            RailFrame frame = rail.Evaluate(middle);
            Vector3 centre = frame.ToWorld(new Vector2(station.X, 0.75f + station.Y));
            PropKind kind = middle > reactor ? PropKind.StationAlarm : PropKind.Station;
            props.Add(new Prop(kind, middle, centre, PropField.YawFacing(frame), new Vector3(size.X, size.Y, length + 0.4f)));
        }

        return props;
    }

    /// <summary>
    /// What happens inside a station: a shoot-gate on the way in, then a clear run at the reactor across the tunnel, and
    /// debris (a shutter) in the escape run. No tail chasers follow you in.
    /// </summary>
    public static List<Wave> StationWaves(PropPlacement station, RailPath rail)
    {
        var waves = new List<Wave>();
        (float start, float reactor, float end) = StationSpan(station, rail);
        float inside = reactor - start;
        waves.Add(ObstacleWave(new PropPlacement { Kind = PropPlacementKind.ShootGate, At = start + (inside * 0.25f), X = station.X, Y = station.Y + 0.75f }, rail));

        waves.Add(new Wave(reactor - Obstacles.SpawnAhead, EnemyKind.Reactor)
        {
            Offset = new Vector2(station.X, station.Y + 0.75f),
            Ahead = Obstacles.SpawnAhead,
            Seed = (int)start,
        });

        float run = end - reactor;
        if (run > 90f)
        {
            waves.Add(ObstacleWave(new PropPlacement { Kind = PropPlacementKind.Shutter, At = reactor + (run * 0.45f), X = station.X, Y = station.Y + 0.75f, Variant = 1 }, rail));
        }

        return waves;
    }

    /// <summary>A derelict zone's hulks: one every 70 units (divided by density), drifting in and around the path.</summary>
    public static List<Wave> DerelictWaves(float from, float to, int seed, float density)
    {
        var waves = new List<Wave>();
        float spacing = 70f / Math.Clamp(density, 0.1f, 10f);
        int hulk = 0;
        for (float d = MathF.Max(from, 120f) + (spacing * 0.5f); d < to; d += spacing, hulk++)
        {
            bool inPath = (hulk % 3) == 1;
            float side = Hash.Unit(hulk, seed, 1000) < 0.5f ? -1f : 1f;
            float lateral = inPath ? side * (3f + (Hash.Unit(hulk, seed, 1001) * 5f)) : side * (18f + (Hash.Unit(hulk, seed, 1002) * 20f));
            float height = -4f + (Hash.Unit(hulk, seed, 1003) * 10f);
            waves.Add(new Wave(d - 160f, EnemyKind.Derelict)
            {
                Offset = new Vector2(lateral, height),
                Ahead = 160f,
                Seed = (int)Hash.Mix(hulk, seed, 1004),
            });
        }

        return waves;
    }

    /// <summary>
    /// A lava-plume zone's vents, as waves: a row of two or three across the path every 90 units (divided by density),
    /// each vent out of step with its neighbours so there's always a way through.
    /// </summary>
    public static List<Wave> LavaPlumeWaves(float from, float to, int seed, float density)
    {
        var waves = new List<Wave>();
        float spacing = 90f / Math.Clamp(density, 0.1f, 10f);
        int row = 0;
        for (float d = MathF.Max(from, Obstacles.SpawnAhead) + (spacing * 0.5f); d < to; d += spacing, row++)
        {
            int vents = 2 + (int)(Hash.Unit(row, seed, 600) * 2f);
            float shift = (Hash.Unit(row, seed, 601) - 0.5f) * 6f;
            for (int i = 0; i < vents; i++)
            {
                float x = ((i - ((vents - 1) * 0.5f)) * 8f) + shift;
                waves.Add(new Wave(d - Obstacles.SpawnAhead, EnemyKind.LavaPlume)
                {
                    Offset = new Vector2(x, 0f),
                    Ahead = Obstacles.SpawnAhead + (i * 4f),
                    Size = new Vector3(3.2f + (Hash.Unit(row, seed, 610 + i) * 1.2f), 30f, 1f),
                    Variant = (row * 3) + (i * 2) + 1,
                });
            }
        }

        return waves;
    }

    /// <summary>
    /// An armada zone's capital ships, as waves: one every <see cref="ArmadaSpacing"/> (divided by density),
    /// alternating sides of the flight path at varying heights, each built from its own seed.
    /// </summary>
    public static List<Wave> ArmadaWaves(float from, float to, int seed, float density)
    {
        var waves = new List<Wave>();
        float spacing = ArmadaSpacing / Math.Clamp(density, 0.1f, 10f);
        int ship = 0;
        for (float d = MathF.Max(from, ArmadaAhead) + (spacing * 0.3f); d < to; d += spacing, ship++)
        {
            float side = ((ship + (seed & 1)) & 1) == 0 ? -1f : 1f;
            float lateral = side * (21f + (Hash.Unit(ship, seed, 500) * 6f));
            float height = -2f + (Hash.Unit(ship, seed, 501) * 8f);
            waves.Add(new Wave(d - ArmadaAhead, EnemyKind.CapitalShip)
            {
                Offset = new Vector2(lateral, height),
                Ahead = ArmadaAhead,
                Seed = (int)Hash.Mix(ship, seed, 502),
            });
        }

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

    /// <summary>
    /// Crew cues. A pilot who isn't flying in this squad is stood in for by another wingmate at run time
    /// (the validator reports it).
    /// </summary>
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
            return new CrewEventCue(e.At, kind, new PilotId(e.Who ?? string.Empty));
        }),
        .. level.Placements.Assists.Select(a => a.Who is { Length: > 0 } who
            ? new CrewEventCue(a.At, CrewEventKind.Assist, new PilotId(who))
            : new CrewEventCue(a.At, CrewEventKind.Assist, default, Anyone: true)),
    ];

    private static PropKind ToPropKind(PropPlacementKind kind) => kind switch
    {
        PropPlacementKind.Block => PropKind.Block,
        PropPlacementKind.Arch => PropKind.Arch,
        PropPlacementKind.Post => PropKind.Post,
        PropPlacementKind.Gate => PropKind.Gate,
        PropPlacementKind.RiseTower => PropKind.RiseTower,
        PropPlacementKind.CrossBar => PropKind.CrossBar,
        PropPlacementKind.Asteroid => PropKind.Asteroid,
        PropPlacementKind.Boulder => PropKind.Boulder,
        PropPlacementKind.Hill => PropKind.Hill,
        PropPlacementKind.Skyscraper => PropKind.Skyscraper,
        PropPlacementKind.Hangar or PropPlacementKind.HangarDoor => PropKind.Hangar,
        PropPlacementKind.TallTree => PropKind.TallTree,
        PropPlacementKind.Station => PropKind.Station,
        _ => PropKind.Pillar,
    };
}
