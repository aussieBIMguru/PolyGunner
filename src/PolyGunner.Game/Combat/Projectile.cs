using System.Numerics;

namespace PolyGunner.Game.Combat;

/// <summary>Who a projectile can hurt.</summary>
public enum ProjectileOwner
{
    /// <summary>Hurts enemies.</summary>
    Player,

    /// <summary>Hurts the player.</summary>
    Enemy,

    /// <summary>A wingmate's shot: hurts enemies, but kills don't count toward the player's hits.</summary>
    Ally,
}

/// <summary>What a projectile looks like (and how it was made).</summary>
public enum ProjectileKind
{
    Laser,
    PlasmaLaser,
    ChargeShot,
    EnemyBolt,

    /// <summary>An enemy bolt knocked back by a barrel roll; now hurts enemies.</summary>
    Deflected,

    /// <summary>A wingmate's laser.</summary>
    AllyLaser,

    /// <summary>A slow, heavy plasma ball (plasma ballers, plasma bombs, the Pirate Station).</summary>
    EnemyPlasma,

    /// <summary>A blob of a lava stream: arcs under gravity (see <see cref="ProjectilePool.LavaGravity"/>).</summary>
    EnemyLava,
}

/// <summary>A shot in flight, in rail space (see <see cref="RailSpace"/>).</summary>
public struct Projectile
{
    public ProjectileKind Kind;
    public ProjectileOwner Owner;

    /// <summary>Position at the end of the last step.</summary>
    public Vector3 Position;

    /// <summary>Position at the start of the last step, for swept hit tests.</summary>
    public Vector3 Previous;

    /// <summary>Rail-space velocity (Z includes the rail scroll).</summary>
    public Vector3 Velocity;

    public float Radius;

    /// <summary>Damage to enemies (player shots).</summary>
    public float Damage;

    /// <summary>Shield damage to the player (enemy shots).</summary>
    public float ShieldDamage;

    /// <summary>Seconds left before it fizzles.</summary>
    public float Life;

    /// <summary>Seconds since it was fired (for spin and flicker).</summary>
    public float Age;
}

/// <summary>
/// Fixed-capacity pool of live projectiles. No allocation after construction; removal swaps the last
/// item into the gap, so order is not preserved.
/// </summary>
public sealed class ProjectilePool
{
    private readonly Projectile[] _items;

    /// <summary>Creates a pool that holds at most <paramref name="capacity"/> shots.</summary>
    public ProjectilePool(int capacity = 256)
    {
        _items = new Projectile[capacity];
    }

    /// <summary>Live projectiles.</summary>
    public int Count { get; private set; }

    /// <summary>Maximum live projectiles; extra spawns are dropped.</summary>
    public int Capacity => _items.Length;

    /// <summary>Live projectiles, by reference.</summary>
    public Span<Projectile> Active => _items.AsSpan(0, Count);

    /// <summary>Access by index (0..Count-1), by reference.</summary>
    public ref Projectile this[int index] => ref _items[index];

    /// <summary>Adds a projectile. Returns false (and drops it) if the pool is full.</summary>
    public bool Spawn(in Projectile projectile)
    {
        if (Count >= _items.Length)
        {
            return false;
        }

        _items[Count] = projectile with { Previous = projectile.Position };
        Count++;
        return true;
    }

    /// <summary>Removes the projectile at <paramref name="index"/> by swapping in the last one.</summary>
    public void RemoveAt(int index)
    {
        Count--;
        _items[index] = _items[Count];
    }

    /// <summary>Downward pull on lava blobs, in units per second squared.</summary>
    public const float LavaGravity = 30f;

    /// <summary>Moves every projectile and removes the ones whose life has run out.</summary>
    public void Update(float deltaSeconds)
    {
        for (int i = Count - 1; i >= 0; i--)
        {
            ref Projectile p = ref _items[i];
            if (p.Kind == ProjectileKind.EnemyLava)
            {
                p.Velocity.Y -= LavaGravity * deltaSeconds;
            }

            p.Previous = p.Position;
            p.Position += p.Velocity * deltaSeconds;
            p.Life -= deltaSeconds;
            p.Age += deltaSeconds;

            if (p.Life <= 0f)
            {
                RemoveAt(i);
            }
        }
    }

    /// <summary>Removes everything.</summary>
    public void Clear() => Count = 0;
}
