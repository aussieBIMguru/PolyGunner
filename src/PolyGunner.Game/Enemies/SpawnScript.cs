using System.Numerics;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Flight;

namespace PolyGunner.Game.Enemies;

/// <summary>
/// One entry in a level's spawn table: when the player reaches <see cref="At"/> along the rail,
/// <see cref="Count"/> enemies of <see cref="Kind"/> appear ahead.
/// </summary>
/// <param name="At">Player rail distance that triggers the wave.</param>
/// <param name="Kind">Enemy type.</param>
public sealed record Wave(float At, EnemyKind Kind)
{
    public int Count { get; init; } = 1;

    /// <summary>Screen-box offset (x right, y up) of the first member. Turrets ignore Y and sit on the ground.</summary>
    public Vector2 Offset { get; init; }

    /// <summary>Offset added for each following member (formation shape).</summary>
    public Vector2 Step { get; init; }

    /// <summary>How far ahead of the player the first member appears (negative for chasers, which come from behind).</summary>
    public float Ahead { get; init; } = 130f;

    /// <summary>Extra distance ahead added per member (a trailing line).</summary>
    public float AheadStep { get; init; }

    /// <summary>Darts: +1 sweep left-to-right, -1 right-to-left.</summary>
    public float Direction { get; init; } = 1f;

    /// <summary>Dropped by the last member if the player shoots down the whole wave.</summary>
    public PickupKind? Bonus { get; init; }

    /// <summary>Build seed for procedurally built enemies (capital ships).</summary>
    public int Seed { get; init; } = 1;

    /// <summary>Size for things built to measure (obstacles: the opening's half-width and half-height, and depth).</summary>
    public Vector3 Size { get; init; } = Vector3.One;

    /// <summary>A kind-specific option (a shutter's arrow direction, an obstacle's look).</summary>
    public int Variant { get; init; }
}

/// <summary>Tracks a spawned wave so a full shoot-down can pay out its <see cref="Wave.Bonus"/>.</summary>
public sealed class WaveGroup
{
    public WaveGroup(Wave wave)
    {
        Wave = wave;
        Remaining = wave.Count;
    }

    public Wave Wave { get; }

    /// <summary>Members still in play.</summary>
    public int Remaining { get; private set; }

    /// <summary>Members the player destroyed.</summary>
    public int Destroyed { get; private set; }

    /// <summary>Records a member leaving play. Returns true when that completes a full shoot-down.</summary>
    public bool MemberGone(bool destroyedByPlayer)
    {
        Remaining--;
        if (destroyedByPlayer)
        {
            Destroyed++;
        }

        return Remaining == 0 && Destroyed == Wave.Count;
    }
}

/// <summary>
/// A spawn table sorted by trigger distance, read with a cursor as the player advances
/// (the same keyed-by-rail-distance pattern as props).
/// </summary>
public sealed class SpawnScript
{
    private readonly Wave[] _waves;
    private readonly List<Wave> _due = [];
    private int _next;

    /// <summary>Creates a script from waves in any order.</summary>
    public SpawnScript(IEnumerable<Wave> waves)
    {
        _waves = [.. waves.OrderBy(w => w.At)];
    }

    /// <summary>All waves in trigger order.</summary>
    public IReadOnlyList<Wave> Waves => _waves;

    /// <summary>Index of the next wave to trigger.</summary>
    public int NextIndex => _next;

    /// <summary>
    /// Returns the waves whose trigger distance the player has now reached, each exactly once.
    /// The returned list is reused on the next call.
    /// </summary>
    public IReadOnlyList<Wave> Advance(float playerDistance)
    {
        _due.Clear();
        while (_next < _waves.Length && _waves[_next].At <= playerDistance)
        {
            _due.Add(_waves[_next]);
            _next++;
        }

        return _due;
    }

    /// <summary>Rewinds to the first wave at or after <paramref name="playerDistance"/>.</summary>
    public void Reset(float playerDistance = 0f)
    {
        _next = 0;
        while (_next < _waves.Length && _waves[_next].At < playerDistance)
        {
            _next++;
        }
    }

    /// <summary>Builds the enemies for a wave, placed relative to the player.</summary>
    /// <param name="wave">Wave to spawn.</param>
    /// <param name="playerDistance">Player's rail distance now.</param>
    /// <param name="rail">Rail, for ground height under turrets.</param>
    public static IEnumerable<Enemy> CreateMembers(Wave wave, float playerDistance, RailPath rail)
    {
        for (int i = 0; i < wave.Count; i++)
        {
            Vector2 offset = wave.Offset + (wave.Step * i);
            float z = playerDistance + wave.Ahead + (wave.AheadStep * i);
            var position = new Vector3(offset.X, offset.Y, z);

            yield return wave.Kind switch
            {
                EnemyKind.Dart => new Dart(position, wave.Direction, gunner: i % 2 == 1),
                EnemyKind.Chaser => new Chaser(position, slot: offset),
                EnemyKind.Weaver => new Weaver(position, phase: i * 0.9f),
                EnemyKind.Turret => new Turret(position with { Y = RailSpace.GroundY(rail, z) + Turret.CentreHeight }, firstShotDelay: 0.8f + (i * 0.6f)),
                EnemyKind.Spinner => new Spinner(position),
                EnemyKind.Gunship => new Gunship(position),
                EnemyKind.PlasmaBaller => new PlasmaBaller(position),
                EnemyKind.MissileLauncher => new MissileLauncher(position with { Y = RailSpace.GroundY(rail, z) + MissileLauncher.CentreHeight }, firstLaunchDelay: 1.2f + (i * 0.9f)),
                EnemyKind.Splitter => new Splitter(position),
                EnemyKind.Robot => new Robot(position with { Y = RailSpace.GroundY(rail, z) + Robot.BodyHeight, X = wave.Direction >= 0f ? -28f + offset.X : 28f + offset.X }, wave.Direction),
                EnemyKind.Kamikaze => new Kamikaze(position),
                EnemyKind.PlasmaBomb => new PlasmaBomb(position),
                EnemyKind.Phoenix => new Phoenix(position),
                EnemyKind.CapitalShip => new CapitalShip(position, wave.Seed + (i * 7919)),
                _ => Round7Enemies.Create(wave, i, position, rail) ?? Round8Enemies.Create(wave, i, position, rail)
                    ?? Obstacles.Create(wave, position, rail) ?? new DummyEnemy(position),
            };
        }
    }
}

/// <summary>The spawn table for the test course: every enemy type, ramping up along the ~12 km rail.</summary>
public static class TestCourseWaves
{
    public static IReadOnlyList<Wave> Create() =>
    [
        // ---- Warm-up: fodder sweeps ---------------------------------------------------
        new(400f, EnemyKind.Dart) { Count = 5, Offset = new(-30f, 2f), Step = new(-4f, 0.6f), AheadStep = 3f, Direction = 1f, Bonus = PickupKind.SmallShield },
        new(900f, EnemyKind.Dart) { Count = 5, Offset = new(30f, -1f), Step = new(4f, 0.6f), AheadStep = 3f, Direction = -1f },
        new(1400f, EnemyKind.Weaver) { Count = 3, Offset = new(-8f, 2f), Step = new(8f, 0f), AheadStep = 15f },

        // ---- First tail-chaser: the crew talk you through braking to shake it -------------------
        new(1700f, EnemyKind.Chaser) { Ahead = -45f },
        new(2000f, EnemyKind.Turret) { Count = 2, Offset = new(-7f, 0f), Step = new(14f, 0f), Ahead = 150f, AheadStep = 40f },
        new(2500f, EnemyKind.Spinner) { Count = 3, Offset = new(-6f, 0f), Step = new(6f, 1.5f), Ahead = 150f, AheadStep = 25f },
        new(3100f, EnemyKind.Dart) { Count = 6, Offset = new(-30f, 5f), Step = new(-3f, -1.2f), AheadStep = 2f, Direction = 1f, Bonus = PickupKind.LargeShield },

        // ---- First gunship: shoot it down for twin lasers ------------------------------------
        new(3600f, EnemyKind.Gunship) { Offset = new(0f, 4f), Ahead = 160f },
        new(4300f, EnemyKind.Chaser) { Ahead = -45f, Offset = new(-2f, 0f) },
        new(4600f, EnemyKind.Weaver) { Count = 4, Offset = new(-9f, 0f), Step = new(6f, 1.5f), AheadStep = 12f },
        new(4900f, EnemyKind.Turret) { Count = 3, Offset = new(8f, 0f), Step = new(-8f, 0f), Ahead = 150f, AheadStep = 35f },
        new(5400f, EnemyKind.Dart) { Count = 5, Offset = new(30f, 3f), Step = new(4f, -0.8f), AheadStep = 3f, Direction = -1f },
        new(5500f, EnemyKind.Dart) { Count = 5, Offset = new(-30f, -2f), Step = new(-4f, 0.8f), AheadStep = 3f, Direction = 1f, Bonus = PickupKind.SmallShield },
        new(6000f, EnemyKind.Spinner) { Count = 4, Offset = new(-8f, 3f), Step = new(5.5f, -2f), Ahead = 150f, AheadStep = 20f },

        // ---- Second gunship with an escort -------------------------------------------------
        new(6600f, EnemyKind.Gunship) { Offset = new(-4f, 3f), Ahead = 160f },
        new(6700f, EnemyKind.Weaver) { Count = 3, Offset = new(-10f, -2f), Step = new(10f, 2f), AheadStep = 10f },
        new(7300f, EnemyKind.Turret) { Count = 4, Offset = new(-9f, 0f), Step = new(6f, 0f), Ahead = 150f, AheadStep = 30f },
        new(7500f, EnemyKind.Chaser) { Count = 2, Ahead = -45f, AheadStep = -6f, Offset = new(-3f, 0f), Step = new(6f, 0f) },
        new(7800f, EnemyKind.Dart) { Count = 8, Offset = new(-30f, 6f), Step = new(-3f, -1.5f), AheadStep = 2f, Direction = 1f, Bonus = PickupKind.LargeShield },
        new(8400f, EnemyKind.Spinner) { Count = 5, Offset = new(-10f, 0f), Step = new(5f, 1f), Ahead = 160f, AheadStep = 18f },
        new(9000f, EnemyKind.Weaver) { Count = 5, Offset = new(-10f, 3f), Step = new(5f, -1.5f), AheadStep = 10f },

        // ---- Finale: everything at once --------------------------------------------------
        new(9600f, EnemyKind.Gunship) { Offset = new(4f, 4f), Ahead = 160f },
        new(10200f, EnemyKind.Dart) { Count = 6, Offset = new(30f, 0f), Step = new(3.5f, 1f), AheadStep = 2f, Direction = -1f, Bonus = PickupKind.SmallShield },
        new(10250f, EnemyKind.Turret) { Count = 3, Offset = new(-6f, 0f), Step = new(6f, 0f), Ahead = 160f, AheadStep = 25f },
        new(10500f, EnemyKind.Chaser) { Count = 2, Ahead = -45f, AheadStep = -6f, Offset = new(3f, 0f), Step = new(-6f, 1f) },
        new(10800f, EnemyKind.Spinner) { Count = 3, Offset = new(-6f, 2f), Step = new(6f, 0f), Ahead = 150f, AheadStep = 15f },
        new(10850f, EnemyKind.Weaver) { Count = 3, Offset = new(-8f, -2f), Step = new(8f, 2f), AheadStep = 12f },
        new(11300f, EnemyKind.Gunship) { Count = 2, Offset = new(-8f, 3f), Step = new(16f, 0f), Ahead = 160f, AheadStep = 20f },
    ];
}
