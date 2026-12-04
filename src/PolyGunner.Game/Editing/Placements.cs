using System.Numerics;
using PolyGunner.Game.Data;
using PolyGunner.Game.Enemies;

namespace PolyGunner.Game.Editing;

/// <summary>Which list in <see cref="PlacementsData"/> an item lives in (checkpoints are single items).</summary>
public enum PlacementKind
{
    Prop,
    Wave,
    Tail,
    CrewEvent,
    Assist,
    ScatterZone,
    Midway,
    PreBoss,
    Goal,
}

/// <summary>A reference to one placed item in a level. Indices shift when items are deleted, so selections are cleared then.</summary>
public readonly record struct PlacementRef(PlacementKind Kind, int Index = 0);

/// <summary>Something the palette can place.</summary>
/// <param name="Kind">Which list it goes in.</param>
/// <param name="Label">Name shown in the palette.</param>
/// <param name="Enemy">For waves: the enemy kind.</param>
/// <param name="Prop">For props: the prop kind.</param>
/// <param name="CrewEvent">For crew events: chase, rescue or intro.</param>
public readonly record struct PaletteItem(
    PlacementKind Kind,
    string Label,
    EnemyKind Enemy = EnemyKind.Dart,
    PropPlacementKind Prop = PropPlacementKind.Pillar,
    CrewEventPlacementKind CrewEvent = CrewEventPlacementKind.Chase);

/// <summary>
/// Uniform access to every kind of placed item, for the editor's viewport, inspector and commands. Pure; every
/// operation edits the <see cref="LevelFile"/> in place (the document snapshots it first for undo).
/// </summary>
public static class Placements
{
    /// <summary>Middle of the screen box, where newly placed items go.</summary>
    public const float MidBoxY = 0.75f;

    /// <summary>Everything that can be placed, in palette order.</summary>
    public static IReadOnlyList<PaletteItem> Palette { get; } =
    [
        .. Enum.GetValues<EnemyKind>().Where(EnemyKinds.IsPlaceable).Select(k => new PaletteItem(PlacementKind.Wave, k.ToString(), Enemy: k)),
        new(PlacementKind.Tail, "Tail chasers"),
        new(PlacementKind.CrewEvent, "Crew chase", CrewEvent: CrewEventPlacementKind.Chase),
        new(PlacementKind.CrewEvent, "Crew rescue", CrewEvent: CrewEventPlacementKind.Rescue),
        new(PlacementKind.CrewEvent, "Crew intro", CrewEvent: CrewEventPlacementKind.Intro),
        new(PlacementKind.Assist, "Assist"),
        .. Enum.GetValues<PropPlacementKind>().Select(k => new PaletteItem(PlacementKind.Prop, k.ToString(), Prop: k)),
        new(PlacementKind.Midway, "Midway ring"),
        new(PlacementKind.PreBoss, "Pre-boss ring"),
        new(PlacementKind.Goal, "Goal"),
        new(PlacementKind.ScatterZone, "Scatter zone"),
    ];

    /// <summary>Every item in the level.</summary>
    public static IEnumerable<PlacementRef> All(LevelFile level)
    {
        PlacementsData p = level.Placements;
        for (int i = 0; i < p.Props.Count; i++) yield return new(PlacementKind.Prop, i);
        for (int i = 0; i < p.Waves.Count; i++) yield return new(PlacementKind.Wave, i);
        for (int i = 0; i < p.Tails.Count; i++) yield return new(PlacementKind.Tail, i);
        for (int i = 0; i < p.CrewEvents.Count; i++) yield return new(PlacementKind.CrewEvent, i);
        for (int i = 0; i < p.Assists.Count; i++) yield return new(PlacementKind.Assist, i);
        for (int i = 0; i < p.ScatterZones.Count; i++) yield return new(PlacementKind.ScatterZone, i);
        if (p.Checkpoints.Midway is not null) yield return new(PlacementKind.Midway);
        if (p.Checkpoints.PreBoss is not null) yield return new(PlacementKind.PreBoss);
        yield return new(PlacementKind.Goal);
    }

    /// <summary>True if the reference still points at something.</summary>
    public static bool Exists(LevelFile level, PlacementRef item)
    {
        PlacementsData p = level.Placements;
        return item.Kind switch
        {
            PlacementKind.Prop => item.Index < p.Props.Count,
            PlacementKind.Wave => item.Index < p.Waves.Count,
            PlacementKind.Tail => item.Index < p.Tails.Count,
            PlacementKind.CrewEvent => item.Index < p.CrewEvents.Count,
            PlacementKind.Assist => item.Index < p.Assists.Count,
            PlacementKind.ScatterZone => item.Index < p.ScatterZones.Count,
            PlacementKind.Midway => p.Checkpoints.Midway is not null,
            PlacementKind.PreBoss => p.Checkpoints.PreBoss is not null,
            _ => true,
        } && item.Index >= 0;
    }

    /// <summary>The item's rail distance.</summary>
    public static float GetAt(LevelFile level, PlacementRef item)
    {
        PlacementsData p = level.Placements;
        return item.Kind switch
        {
            PlacementKind.Prop => p.Props[item.Index].At,
            PlacementKind.Wave => p.Waves[item.Index].At,
            PlacementKind.Tail => p.Tails[item.Index].At,
            PlacementKind.CrewEvent => p.CrewEvents[item.Index].At,
            PlacementKind.Assist => p.Assists[item.Index].At,
            PlacementKind.ScatterZone => p.ScatterZones[item.Index].At,
            PlacementKind.Midway => p.Checkpoints.Midway ?? 0f,
            PlacementKind.PreBoss => p.Checkpoints.PreBoss ?? 0f,
            _ => p.Checkpoints.Goal,
        };
    }

    /// <summary>Moves the item to rail distance <paramref name="at"/> (never below 0).</summary>
    public static void SetAt(LevelFile level, PlacementRef item, float at)
    {
        at = MathF.Max(0f, at);
        PlacementsData p = level.Placements;
        switch (item.Kind)
        {
            case PlacementKind.Prop: p.Props[item.Index].At = at; break;
            case PlacementKind.Wave: p.Waves[item.Index].At = at; break;
            case PlacementKind.Tail: p.Tails[item.Index].At = at; break;
            case PlacementKind.CrewEvent: p.CrewEvents[item.Index].At = at; break;
            case PlacementKind.Assist: p.Assists[item.Index].At = at; break;
            case PlacementKind.ScatterZone: p.ScatterZones[item.Index].At = at; break;
            case PlacementKind.Midway: p.Checkpoints.Midway = at; break;
            case PlacementKind.PreBoss: p.Checkpoints.PreBoss = at; break;
            case PlacementKind.Goal: p.Checkpoints.Goal = MathF.Max(1f, at); break;
        }
    }

    /// <summary>The item's place in the screen box, for items that have one.</summary>
    public static Vector2? GetBox(LevelFile level, PlacementRef item)
    {
        PlacementsData p = level.Placements;
        return item.Kind switch
        {
            PlacementKind.Prop => new Vector2(p.Props[item.Index].X, p.Props[item.Index].Y),
            PlacementKind.Wave => p.Waves[item.Index].Offset.ToVector2(),
            PlacementKind.Tail => p.Tails[item.Index].Offset.ToVector2(),
            _ => null,
        };
    }

    /// <summary>Moves the item within the screen box (no effect on items without a box position).</summary>
    public static void SetBox(LevelFile level, PlacementRef item, Vector2 box)
    {
        PlacementsData p = level.Placements;
        switch (item.Kind)
        {
            case PlacementKind.Prop:
                p.Props[item.Index].X = box.X;
                p.Props[item.Index].Y = box.Y;
                break;
            case PlacementKind.Wave:
                p.Waves[item.Index].Offset = Vec2.From(box);
                break;
            case PlacementKind.Tail:
                p.Tails[item.Index].Offset = Vec2.From(box);
                break;
        }
    }

    /// <summary>A short description for lists and tooltips.</summary>
    public static string Label(LevelFile level, PlacementRef item)
    {
        PlacementsData p = level.Placements;
        return item.Kind switch
        {
            PlacementKind.Prop => $"{p.Props[item.Index].Kind}",
            PlacementKind.Wave => $"{p.Waves[item.Index].Kind} x{p.Waves[item.Index].Count}",
            PlacementKind.Tail => $"Tail x{p.Tails[item.Index].Count}",
            PlacementKind.CrewEvent => $"{p.CrewEvents[item.Index].Kind} ({p.CrewEvents[item.Index].Who})",
            PlacementKind.Assist => $"Assist ({p.Assists[item.Index].Who ?? "any"})",
            PlacementKind.ScatterZone => ZoneLabel(p.ScatterZones[item.Index]),
            PlacementKind.Midway => "Midway ring",
            PlacementKind.PreBoss => "Pre-boss ring",
            _ => "Goal",
        };
    }

    /// <summary>
    /// Places a new item at <paramref name="at"/>, mid-box. Checkpoints move rather than duplicate.
    /// Returns a reference to it.
    /// </summary>
    public static PlacementRef Add(LevelFile level, PaletteItem item, float at)
    {
        at = MathF.Max(0f, at);
        PlacementsData p = level.Placements;
        switch (item.Kind)
        {
            case PlacementKind.Prop:
                p.Props.Add(new PropPlacement { Kind = item.Prop, At = at, Y = item.Prop is PropPlacementKind.Gate or PropPlacementKind.CrossBar or PropPlacementKind.Asteroid ? MidBoxY : 0f });
                return new(PlacementKind.Prop, p.Props.Count - 1);

            case PlacementKind.Wave:
                p.Waves.Add(new WavePlacement { Kind = item.Enemy, At = at, Offset = new Vec2(0f, MidBoxY) });
                return new(PlacementKind.Wave, p.Waves.Count - 1);

            case PlacementKind.Tail:
                p.Tails.Add(new TailPlacement { At = at });
                return new(PlacementKind.Tail, p.Tails.Count - 1);

            case PlacementKind.CrewEvent:
                p.CrewEvents.Add(new CrewEventPlacement { At = at, Kind = item.CrewEvent });
                return new(PlacementKind.CrewEvent, p.CrewEvents.Count - 1);

            case PlacementKind.Assist:
                p.Assists.Add(new AssistPlacement { At = at });
                return new(PlacementKind.Assist, p.Assists.Count - 1);

            case PlacementKind.ScatterZone:
                p.ScatterZones.Add(new ScatterZone { At = at, Seed = 1 + p.ScatterZones.Count });
                return new(PlacementKind.ScatterZone, p.ScatterZones.Count - 1);

            default:
                var checkpoint = new PlacementRef(item.Kind);
                SetAt(level, checkpoint, at);
                return checkpoint;
        }
    }

    /// <summary>
    /// Deletes the items. Rings are removed; the goal can't be deleted (a level must end somewhere).
    /// Returns how many were removed.
    /// </summary>
    public static int Delete(LevelFile level, IEnumerable<PlacementRef> items)
    {
        PlacementsData p = level.Placements;
        int removed = 0;

        // Highest index first in each list, so earlier indices stay valid while removing.
        foreach (PlacementRef item in items.Distinct().Where(i => Exists(level, i)).OrderByDescending(i => i.Index))
        {
            switch (item.Kind)
            {
                case PlacementKind.Prop: p.Props.RemoveAt(item.Index); break;
                case PlacementKind.Wave: p.Waves.RemoveAt(item.Index); break;
                case PlacementKind.Tail: p.Tails.RemoveAt(item.Index); break;
                case PlacementKind.CrewEvent: p.CrewEvents.RemoveAt(item.Index); break;
                case PlacementKind.Assist: p.Assists.RemoveAt(item.Index); break;
                case PlacementKind.ScatterZone: p.ScatterZones.RemoveAt(item.Index); break;
                case PlacementKind.Midway: p.Checkpoints.Midway = null; break;
                case PlacementKind.PreBoss: p.Checkpoints.PreBoss = null; break;
                default: continue;
            }

            removed++;
        }

        return removed;
    }

    /// <summary>Copies the items, shifted <paramref name="offset"/> along the rail. Checkpoints aren't copied. Returns the copies.</summary>
    public static List<PlacementRef> Duplicate(LevelFile level, IEnumerable<PlacementRef> items, float offset)
    {
        PlacementsData p = level.Placements;
        var copies = new List<PlacementRef>();
        foreach (PlacementRef item in items.Distinct().Where(i => Exists(level, i)).ToList())
        {
            switch (item.Kind)
            {
                case PlacementKind.Prop:
                    p.Props.Add(p.Props[item.Index] with { At = p.Props[item.Index].At + offset });
                    copies.Add(new(item.Kind, p.Props.Count - 1));
                    break;
                case PlacementKind.Wave:
                    p.Waves.Add(p.Waves[item.Index] with { At = p.Waves[item.Index].At + offset });
                    copies.Add(new(item.Kind, p.Waves.Count - 1));
                    break;
                case PlacementKind.Tail:
                    p.Tails.Add(p.Tails[item.Index] with { At = p.Tails[item.Index].At + offset });
                    copies.Add(new(item.Kind, p.Tails.Count - 1));
                    break;
                case PlacementKind.CrewEvent:
                    p.CrewEvents.Add(p.CrewEvents[item.Index] with { At = p.CrewEvents[item.Index].At + offset });
                    copies.Add(new(item.Kind, p.CrewEvents.Count - 1));
                    break;
                case PlacementKind.Assist:
                    p.Assists.Add(p.Assists[item.Index] with { At = p.Assists[item.Index].At + offset });
                    copies.Add(new(item.Kind, p.Assists.Count - 1));
                    break;
                case PlacementKind.ScatterZone:
                    p.ScatterZones.Add(p.ScatterZones[item.Index] with { At = p.ScatterZones[item.Index].At + offset, Kinds = [.. p.ScatterZones[item.Index].Kinds] });
                    copies.Add(new(item.Kind, p.ScatterZones.Count - 1));
                    break;
            }
        }

        return copies;
    }

    /// <summary>A scatter zone's list label: its span and what it puts down.</summary>
    public static string ZoneLabel(ScatterZone zone)
    {
        string span = zone.WholeLevel ? "whole level" : $"{zone.Length:0}";
        string kinds = zone.Kinds.Count == 0 ? "empty" : string.Join(", ", zone.Kinds);
        return $"Zone ({span}): {kinds}";
    }

    /// <summary>Rounds <paramref name="at"/> to the placement grid.</summary>
    public static float Snap(float at, float grid = 10f) => MathF.Round(at / grid) * grid;
}
