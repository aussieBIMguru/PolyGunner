using System.Numerics;

namespace PolyGunner.Game.Combat;

/// <summary>A tumbling flat-shaded shard of debris.</summary>
public struct Shard
{
    public Vector3 Position;
    public Vector3 Velocity;
    public Vector3 Axis;
    public float Angle;
    public float Spin;
    public float Size;
    public float Life;
    public float MaxLife;

    /// <summary>Glowing fire shard rather than dark hull debris.</summary>
    public bool Hot;

    /// <summary>Smoke: drifts without falling.</summary>
    public bool Floats;

    /// <summary>Scale multiplier: shards shrink away as they die.</summary>
    public readonly float Scale => Size * MathF.Max(0f, Life / MaxLife);
}

/// <summary>An expanding full-bright fireball (also used for small impact sparks).</summary>
public struct Flash
{
    public Vector3 Position;
    public Vector3 Velocity;
    public float Size;
    public float Age;
    public float Duration;

    /// <summary>Current radius: quick swell then shrink.</summary>
    public readonly float Radius
    {
        get
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);
            return Size * MathF.Sin(MathF.PI * MathF.Sqrt(t));
        }
    }
}

/// <summary>
/// Explosions as expanding flat-shaded shards plus a fireball, all in rail space. Pure simulation;
/// the scene draws <see cref="Shards"/> and <see cref="Flashes"/>.
/// </summary>
public sealed class ExplosionField
{
    private const float Gravity = 14f;
    private const float Drag = 1.2f;

    private readonly List<Shard> _shards = [];
    private readonly List<Flash> _flashes = [];
    private readonly Random _random;

    /// <summary>Creates a field with a deterministic random seed.</summary>
    public ExplosionField(int seed = 1)
    {
        _random = new Random(seed);
    }

    public IReadOnlyList<Shard> Shards => _shards;

    public IReadOnlyList<Flash> Flashes => _flashes;

    /// <summary>Spawns an explosion.</summary>
    /// <param name="position">Rail-space centre.</param>
    /// <param name="velocity">Velocity of what blew up; debris inherits most of it.</param>
    /// <param name="size">Roughly the radius of the thing that exploded.</param>
    public void Explode(Vector3 position, Vector3 velocity, float size)
    {
        int count = Math.Clamp((int)(6 + (size * 5f)), 6, 40);
        float speed = 6f + (size * 4f);

        for (int i = 0; i < count; i++)
        {
            Vector3 direction = RandomDirection();
            float life = 0.5f + (_random.NextSingle() * 0.6f) + (size * 0.08f);
            _shards.Add(new Shard
            {
                Position = position + (direction * size * 0.4f),
                Velocity = (velocity * 0.85f) + (direction * speed * (0.4f + _random.NextSingle())),
                Axis = RandomDirection(),
                Angle = _random.NextSingle() * MathF.Tau,
                Spin = 6f + (_random.NextSingle() * 14f),
                Size = (0.35f + (_random.NextSingle() * 0.5f)) * MathF.Max(1f, size * 0.6f),
                Life = life,
                MaxLife = life,
                Hot = (i & 1) == 0,
            });
        }

        _flashes.Add(new Flash { Position = position, Velocity = velocity * 0.9f, Size = size * 1.8f, Duration = 0.3f + (size * 0.05f) });
    }

    /// <summary>A small, short flash where a shot struck something.</summary>
    public void Spark(Vector3 position, Vector3 velocity, float size = 0.8f) =>
        _flashes.Add(new Flash { Position = position, Velocity = velocity, Size = size, Duration = 0.12f });

    /// <summary>A dark puff of smoke that drifts up and away (sinking ships, torpedo trails).</summary>
    /// <param name="position">Rail-space centre.</param>
    /// <param name="velocity">Drift velocity.</param>
    /// <param name="size">Puff size.</param>
    public void Smoke(Vector3 position, Vector3 velocity, float size = 1f)
    {
        float life = 0.8f + (_random.NextSingle() * 0.6f);
        _shards.Add(new Shard
        {
            Position = position + (RandomDirection() * size * 0.3f),
            Velocity = velocity + new Vector3(0f, 1.5f, 0f),
            Axis = RandomDirection(),
            Angle = _random.NextSingle() * MathF.Tau,
            Spin = 1f + (_random.NextSingle() * 2f),
            Size = size * (0.8f + (_random.NextSingle() * 0.5f)),
            Life = life,
            MaxLife = life,
            Floats = true,
        });
    }

    /// <summary>Advances all debris and removes the finished pieces.</summary>
    public void Update(float deltaSeconds)
    {
        float drag = MathF.Exp(-Drag * deltaSeconds);

        for (int i = _shards.Count - 1; i >= 0; i--)
        {
            Shard s = _shards[i];
            s.Life -= deltaSeconds;
            if (s.Life <= 0f)
            {
                _shards.RemoveAt(i);
                continue;
            }

            // Drag acts on the sideways motion; the forward drift keeps pace with what exploded.
            s.Velocity = new Vector3(s.Velocity.X * drag, (s.Velocity.Y * drag) - (s.Floats ? 0f : Gravity * deltaSeconds), s.Velocity.Z);
            s.Position += s.Velocity * deltaSeconds;
            s.Angle += s.Spin * deltaSeconds;
            _shards[i] = s;
        }

        for (int i = _flashes.Count - 1; i >= 0; i--)
        {
            Flash f = _flashes[i];
            f.Age += deltaSeconds;
            if (f.Age >= f.Duration)
            {
                _flashes.RemoveAt(i);
                continue;
            }

            f.Position += f.Velocity * deltaSeconds;
            _flashes[i] = f;
        }
    }

    /// <summary>Removes everything.</summary>
    public void Clear()
    {
        _shards.Clear();
        _flashes.Clear();
    }

    private Vector3 RandomDirection()
    {
        // Rejection sampling keeps the spread even.
        while (true)
        {
            var v = new Vector3((_random.NextSingle() * 2f) - 1f, (_random.NextSingle() * 2f) - 1f, (_random.NextSingle() * 2f) - 1f);
            float lengthSquared = v.LengthSquared();
            if (lengthSquared is > 0.01f and <= 1f)
            {
                return v / MathF.Sqrt(lengthSquared);
            }
        }
    }
}
