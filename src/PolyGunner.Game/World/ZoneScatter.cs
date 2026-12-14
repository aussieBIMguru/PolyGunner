using System.Numerics;
using PolyGunner.Game.Flight;

namespace PolyGunner.Game.World;

/// <summary>
/// Procedural moving obstacles for a stretch of rail: rise towers, sets of sliding cross bars and asteroid belts.
/// Like <see cref="PropField.Scatter"/> it is pure and deterministic: the same seed lays out the same stretch.
/// Positions are in world space; obstacles are placed relative to the rail frame so they sit across the screen box
/// (x ±10, y -6.5..8 around the rail).
/// </summary>
public static class ZoneScatter
{
    /// <summary>
    /// Rows of rise towers across the flight line, each tower out of step with its neighbours so one of them is
    /// always down. On a level with no ground they rise from below the screen box instead.
    /// </summary>
    public static List<Prop> RiseTowers(RailPath rail, float from, float to, int seed, float density, bool hasGround)
    {
        var props = new List<Prop>();
        float spacing = 70f / Math.Clamp(density, 0.1f, 10f);
        int row = 0;
        for (float d = MathF.Max(from, 120f) + (spacing * 0.5f); d < MathF.Min(to, rail.Length - 60f); d += spacing, row++)
        {
            RailFrame frame = rail.Evaluate(d);
            float yaw = PropField.YawFacing(frame);
            Vector3 foot = hasGround ? new Vector3(frame.Position.X, 0f, frame.Position.Z) : frame.Position - new Vector3(0f, 14f, 0f);
            float reach = frame.Position.Y - foot.Y + 10f;
            int towers = 3;
            float period = 3.2f + (Hash.Unit(row, seed, 200) * 1.2f);
            float startPhase = Hash.Unit(row, seed, 201);
            float shift = (Hash.Unit(row, seed, 202) - 0.5f) * 4f;
            for (int i = 0; i < towers; i++)
            {
                float lateral = ((i - 1) * 7f) + shift;
                float width = 4.5f + (Hash.Unit(row, seed, 210 + i) * 1.5f);
                props.Add(new Prop(PropKind.RiseTower, d, foot + (frame.Right * lateral), yaw, new Vector3(width, reach, width))
                {
                    Period = period,
                    Phase = startPhase + (i / (float)towers),
                });
            }
        }

        return props;
    }

    /// <summary>
    /// Sets of two or three bars a short way apart, spanning the screen box and sliding across it: level bars bob up
    /// and down, upright ones sweep side to side. There is always a way between them.
    /// </summary>
    public static List<Prop> CrossBars(RailPath rail, float from, float to, int seed, float density)
    {
        var props = new List<Prop>();
        float spacing = 110f / Math.Clamp(density, 0.1f, 10f);
        int set = 0;
        for (float d = MathF.Max(from, 120f) + (spacing * 0.5f); d < MathF.Min(to, rail.Length - 60f); d += spacing, set++)
        {
            int bars = 2 + (int)(Hash.Unit(set, seed, 300) * 2f);
            float period = 2.6f + (Hash.Unit(set, seed, 301) * 1.4f);
            for (int i = 0; i < bars; i++)
            {
                float at = d + (i * 12f);
                if (at >= to)
                {
                    break;
                }

                RailFrame frame = rail.Evaluate(at);
                float yaw = PropField.YawFacing(frame);
                bool upright = Hash.Unit(set, seed, 310 + i) < 0.35f;
                float phase = (i * 0.37f) + Hash.Unit(set, seed, 320 + i);
                Prop bar = upright
                    ? new Prop(PropKind.CrossBar, at, frame.ToWorld(new Vector2(0f, 0.75f)), yaw, new Vector3(1.8f, 19f, 1.6f))
                    {
                        Travel = frame.Right * 7.5f,
                    }
                    : new Prop(PropKind.CrossBar, at, frame.ToWorld(new Vector2(0f, 0.75f)), yaw, new Vector3(26f, 1.8f, 1.6f))
                    {
                        Travel = frame.Up * 5.5f,
                    };
                props.Add(bar with { Period = period, Phase = phase });
            }
        }

        return props;
    }

    /// <summary>
    /// Clusters of tumbling rocks in and around the flight path, with big slow ones hanging off to the sides.
    /// Rocks in the screen box are kept small enough to slip between.
    /// </summary>
    public static List<Prop> Asteroids(RailPath rail, float from, float to, int seed, float density)
    {
        var props = new List<Prop>();
        float spacing = 32f / Math.Clamp(density, 0.1f, 10f);
        int cluster = 0;
        for (float d = MathF.Max(from, 100f); d < MathF.Min(to, rail.Length - 40f); d += spacing, cluster++)
        {
            int rocks = 2 + (int)(Hash.Unit(cluster, seed, 400) * 3f);
            for (int i = 0; i < rocks; i++)
            {
                float at = d + (Hash.Unit(cluster, seed, 410 + i) * spacing * 0.8f);
                RailFrame frame = rail.Evaluate(Math.Min(at, rail.Length));
                Vector2 box = new((Hash.Unit(cluster, seed, 420 + i) - 0.5f) * 28f, -7f + (Hash.Unit(cluster, seed, 430 + i) * 17f));
                float size = 2.2f + (Hash.Unit(cluster, seed, 440 + i) * 4.5f);
                props.Add(Rock(at, frame.ToWorld(box), size, cluster, seed, i));
            }

            // A big one off to one side now and then, for scale.
            if (Hash.Unit(cluster, seed, 450) < 0.35f)
            {
                RailFrame frame = rail.Evaluate(d);
                float side = Hash.Unit(cluster, seed, 451) < 0.5f ? -1f : 1f;
                Vector2 box = new(side * (24f + (Hash.Unit(cluster, seed, 452) * 30f)), (Hash.Unit(cluster, seed, 453) - 0.5f) * 30f);
                float size = 10f + (Hash.Unit(cluster, seed, 454) * 16f);
                props.Add(Rock(d, frame.ToWorld(box), size, cluster, seed, 9));
            }
        }

        return props;
    }

    /// <summary>
    /// Big boulders off to either side, every fourth row one in the flight path (off-centre, so one side is open), and
    /// now and then a wide hill to one side reaching into the path (round it or over it).
    /// </summary>
    public static List<Prop> Boulders(RailPath rail, float from, float to, int seed, float density, bool hasGround)
    {
        var props = new List<Prop>();
        float spacing = 48f / Math.Clamp(density, 0.1f, 10f);
        int row = 0;
        for (float d = MathF.Max(from, 140f); d < MathF.Min(to, rail.Length - 60f); d += spacing, row++)
        {
            RailFrame frame = rail.Evaluate(d);
            float yaw = PropField.YawFacing(frame) + (Hash.Unit(row, seed, 700) * MathF.Tau);
            Vector3 foot = hasGround ? new Vector3(frame.Position.X, 0f, frame.Position.Z) : frame.Position - new Vector3(0f, 14f, 0f);

            for (int i = 0; i < 2; i++)
            {
                // Side rocks: the inner face stays outside the screen box (collision half-width is 0.44 of the width).
                float side = i == 0 ? -1f : 1f;
                float width = 9f + (Hash.Unit(row, seed, 720 + i) * 10f);
                float lateral = side * (12f + (width * 0.5f) + (Hash.Unit(row, seed, 710 + i) * 26f));
                float height = width * (0.8f + (Hash.Unit(row, seed, 730 + i) * 0.6f));
                props.Add(new Prop(PropKind.Boulder, d, foot + (frame.Right * lateral), yaw, new Vector3(width, height, width)));
            }

            if (row % 4 == 3)
            {
                // The rock in the path sits off to one side, leaving a gap at least half the box wide on the other.
                float side = Hash.Unit(row, seed, 742) < 0.5f ? -1f : 1f;
                float width = 7.5f + (Hash.Unit(row, seed, 741) * 3f);
                float lateral = side * (4.5f + (Hash.Unit(row, seed, 740) * 2.5f));
                props.Add(new Prop(PropKind.Boulder, d + (spacing * 0.5f), foot + (frame.Right * lateral), yaw, new Vector3(width, 24f + (width * 0.4f), width)));
            }

            if (Hash.Unit(row, seed, 750) < 0.15f)
            {
                // A hill to one side: only its low base reaches into the box, so you can always go over it.
                float side = Hash.Unit(row, seed, 751) < 0.5f ? -1f : 1f;
                float width = 42f + (Hash.Unit(row, seed, 752) * 20f);
                props.Add(new Prop(PropKind.Hill, d, foot + (frame.Right * side * ((width * 0.42f) + 6f)), PropField.YawFacing(frame),
                    new Vector3(width, 13f + (Hash.Unit(row, seed, 753) * 9f), width * 0.7f)));
            }
        }

        return props;
    }

    /// <summary>
    /// A city: rows of wide skyscrapers of mixed heights either side, and every fourth row one standing in the flight
    /// path to swing round. (Windows light up in a dark level.)
    /// </summary>
    public static List<Prop> Skyscrapers(RailPath rail, float from, float to, int seed, float density, bool hasGround)
    {
        var props = new List<Prop>();
        float spacing = 34f / Math.Clamp(density, 0.1f, 10f);
        int row = 0;
        for (float d = MathF.Max(from, 140f); d < MathF.Min(to, rail.Length - 60f); d += spacing, row++)
        {
            RailFrame frame = rail.Evaluate(d);
            float yaw = PropField.YawFacing(frame);
            Vector3 foot = hasGround ? new Vector3(frame.Position.X, 0f, frame.Position.Z) : frame.Position - new Vector3(0f, 30f, 0f);

            for (int i = 0; i < 4; i++)
            {
                float side = (i & 1) == 0 ? -1f : 1f;
                float width = 10f + (Hash.Unit(row, seed, 810 + i) * 9f);
                float lateral = side * (12f + (width * 0.5f) + ((i >> 1) * 22f) + (Hash.Unit(row, seed, 800 + i) * 8f));
                float height = 28f + (Hash.Unit(row, seed, 820 + i) * 70f);
                props.Add(new Prop(PropKind.Skyscraper, d + (Hash.Unit(row, seed, 830 + i) * spacing * 0.5f), foot + (frame.Right * lateral), yaw,
                    new Vector3(width, height, width)) { Phase = Hash.Unit(row, seed, 840 + i) });
            }

            if (row % 4 == 3)
            {
                float side = Hash.Unit(row, seed, 854) < 0.5f ? -1f : 1f;
                float lateral = side * (4.5f + (Hash.Unit(row, seed, 850) * 2.5f));
                float width = 7f + (Hash.Unit(row, seed, 851) * 2.5f);
                props.Add(new Prop(PropKind.Skyscraper, d + (spacing * 0.5f), foot + (frame.Right * lateral), yaw,
                    new Vector3(width, 60f + (Hash.Unit(row, seed, 852) * 30f), width)) { Phase = Hash.Unit(row, seed, 853) });
            }
        }

        return props;
    }

    /// <summary>
    /// Just the canopy floor: rows of tree crowns either side of and under the path, <paramref name="rowSpacing"/> apart,
    /// <paramref name="reach"/> crowns out each side. A boss arena gets this (no tall trees), so a boss fought over the
    /// treetops has treetops under it.
    /// </summary>
    public static List<Prop> CanopyFloor(RailPath rail, float from, float to, int seed, float rowSpacing, int reach)
    {
        var props = new List<Prop>();
        int row = (int)(from / rowSpacing);
        for (float d = MathF.Max(from, 20f); d < MathF.Min(to, rail.Length - 20f); d += rowSpacing, row++)
        {
            RailFrame frame = rail.Evaluate(d);
            float yaw = PropField.YawFacing(frame);
            Vector3 foot = new(frame.Position.X, 0f, frame.Position.Z);
            float floorTop = MathF.Max(2f, frame.Position.Y - 6.2f);
            for (int i = -reach; i <= reach; i++)
            {
                float lateral = (i * 9f) + ((Hash.Unit(row, seed, 900 + i + 4) - 0.5f) * 5f) + ((row & 1) * 4.5f);
                float width = 9f + (Hash.Unit(row, seed, 910 + i + 4) * 4f) + ((rowSpacing - 9f) * 0.6f);
                float height = floorTop * (0.78f + (Hash.Unit(row, seed, 920 + i + 4) * 0.3f));
                float at = d + ((Hash.Unit(row, seed, 930 + i + 4) - 0.5f) * 4f);
                props.Add(new Prop(PropKind.Canopy, at, foot + (frame.Right * lateral), yaw + (Hash.Unit(row, seed, 940 + i + 4) * MathF.Tau),
                    new Vector3(width, height, width)) { Phase = Hash.Unit(row, seed, 950 + i + 4) });
            }
        }

        return props;
    }

    /// <summary>
    /// A jungle canopy: a floor of treetops just under the flight box (their crowns poke up into its bottom edge, so
    /// skimming low means weaving), with tall trees rising through it - some with their crowns above the box (round
    /// the trunk), some with their crowns in it (under or round them) - and more off to the sides.
    /// </summary>
    public static List<Prop> Canopy(RailPath rail, float from, float to, int seed, float density, bool hasGround)
    {
        var props = new List<Prop>();
        if (!hasGround)
        {
            return props;
        }

        // The floor: rows of crowns either side and under the path.
        props.AddRange(CanopyFloor(rail, from, to, seed, 9f, 4));

        // Tall trees: one in the path every so often, and more off to the sides.
        float spacing = 55f / Math.Clamp(density, 0.1f, 10f);
        int tree = 0;
        for (float d = MathF.Max(from, 140f); d < MathF.Min(to, rail.Length - 60f); d += spacing, tree++)
        {
            RailFrame frame = rail.Evaluate(d);
            float yaw = PropField.YawFacing(frame) + (Hash.Unit(tree, seed, 960) * MathF.Tau);
            Vector3 foot = new(frame.Position.X, 0f, frame.Position.Z);
            float side = Hash.Unit(tree, seed, 961) < 0.5f ? -1f : 1f;
            float lateral = side * (1.5f + (Hash.Unit(tree, seed, 962) * 6.5f));
            bool lowCrown = Hash.Unit(tree, seed, 963) < 0.35f;
            float height = lowCrown ? frame.Position.Y + 10f : frame.Position.Y + 18f + (Hash.Unit(tree, seed, 964) * 8f);
            float crown = lowCrown ? 11f : 9f + (Hash.Unit(tree, seed, 965) * 4f);
            props.Add(new Prop(PropKind.TallTree, d, foot + (frame.Right * lateral), yaw, new Vector3(crown, height, crown))
            {
                Phase = Hash.Unit(tree, seed, 966),
            });

            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f;
                float out1 = s * (16f + (Hash.Unit(tree, seed, 970 + i) * 30f));
                float h = frame.Position.Y + 12f + (Hash.Unit(tree, seed, 972 + i) * 20f);
                float w = 10f + (Hash.Unit(tree, seed, 974 + i) * 6f);
                props.Add(new Prop(PropKind.TallTree, d + (spacing * 0.5f), foot + (frame.Right * out1), yaw + i, new Vector3(w, h, w))
                {
                    Phase = Hash.Unit(tree, seed, 976 + i),
                });
            }
        }

        return props;
    }

    private static Prop Rock(float at, Vector3 position, float size, int cluster, int seed, int i) =>
        new(PropKind.Asteroid, at, position, 0f, new Vector3(size))
        {
            Period = 5f + (Hash.Unit(cluster, seed, 460 + i) * 9f) + (size * 0.5f),
            Phase = Hash.Unit(cluster, seed, 470 + i),
        };
}
