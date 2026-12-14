using System.Numerics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Data;

namespace PolyGunner.Game.Enemies;

/// <summary>What the squid is doing.</summary>
public enum SquidState
{
    /// <summary>Looming out of the murk.</summary>
    Arriving,

    /// <summary>Firing nautiloid missiles that strike the screen's quarters one after another; then its eye opens.</summary>
    Nautiloids,

    /// <summary>Lashing tentacles along lines across the screen; a lashing tentacle can be shot.</summary>
    Lash,

    /// <summary>Squirting ink (the murk thickens), loosing fish ships and plasma rings.</summary>
    Ink,
}

/// <summary>
/// The squid, Brine Nebula's boss: a huge robot squid hanging in the green murk ahead. Its nautiloid missiles strike the
/// four quarters of the screen in turn, each marked first; when the volley's done its great eye opens - that's the weak
/// point. Then it lashes its tentacles along marked lines (shoot a tentacle while it's out to sever it), and squirts ink
/// that thickens the murk and lets loose a school of fish ships.
/// </summary>
public sealed class Squid : BossEnemy
{
    /// <summary>The id levels use to ask for this boss.</summary>
    public const string Id = "squid";

    /// <summary>Hits the eye takes.</summary>
    public const int EyeHealth = 80;

    /// <summary>Hits each tentacle takes.</summary>
    public const int TentacleHealth = 10;

    /// <summary>How far ahead it hangs.</summary>
    public const float StationDistance = 80f;

    private const float ArrivalDistance = 260f;
    private const float EyeOpenSeconds = 5.5f;

    private static readonly FogZone Murk = new() { Colour = "#164A38", Visibility = 130f, Darken = 0.15f };
    private static readonly FogZone InkMurk = new() { Colour = "#0A2A20", Visibility = 100f, Darken = 0.35f };

    private readonly WeakPoint?[] _tentacles = new WeakPoint?[4];
    private readonly Random _random = new(21);
    private WeakPoint? _eye;
    private bool _built;
    private float _stateTime;
    private int _count;
    private float _timer;
    private float _inkWeight;

    /// <summary>Creates the squid well ahead of <paramref name="playerPosition"/>.</summary>
    public Squid(Vector3 playerPosition)
        : base(EnemyKind.Squid, playerPosition + new Vector3(0f, 3f, ArrivalDistance), health: 1, radius: 8f)
    {
    }

    /// <summary>What it's doing now.</summary>
    public SquidState State { get; private set; } = SquidState.Arriving;

    /// <summary>Its eye (null until built).</summary>
    public WeakPoint? Eye => _eye;

    /// <summary>Tentacles still attached.</summary>
    public int TentaclesLeft => _tentacles.Count(t => t is { IsActive: true });

    /// <inheritdoc />
    public override string DisplayName => "ABYSSAL SQUID";

    /// <inheritdoc />
    public override float HealthFraction => _eye is null ? 1f : _eye.IsActive ? _eye.Health / (float)EyeHealth : 0f;

    /// <inheritdoc />
    public override bool IsVulnerableNow => _eye is { IsOpen: true } || _tentacles.Any(t => t is { IsActive: true, IsOpen: true });

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override float ExplosionSize => 10f;

    /// <inheritdoc />
    public override float ContactDamage => 25f;

    /// <inheritdoc />
    public override FogZone? FogOverride => _inkWeight > 0.5f ? InkMurk : Murk;

    /// <inheritdoc />
    public override float FogOverrideWeight => 1f;

    /// <inheritdoc />
    public override Vector4? Light => new Vector4(0.3f, 1f, 0.7f, 16f);

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        if (!_built)
        {
            Build(context);
        }

        if (_eye is { IsActive: false } eye)
        {
            Destroy(eye.LastHitByPlayer);
            return;
        }

        _stateTime += deltaSeconds;
        _inkWeight = MathF.Max(0f, _inkWeight - (deltaSeconds * 0.12f));
        float ahead = context.AheadOfPlayer(Position);
        float closing = Math.Clamp((ahead - StationDistance) * 0.8f, -20f, 70f);
        float targetX = (context.PlayerPosition.X * 0.3f) + (5f * MathF.Sin(Age * 0.35f));
        float targetY = 3f + (2.5f * MathF.Sin(Age * 0.8f));
        Velocity = new Vector3((targetX - Position.X) * 0.8f, (targetY - Position.Y) * 1.2f, context.PlayerSpeed - closing);
        Frame = (int)(Age * 2.5f) % 3;
        for (int i = 0; i < _tentacles.Length; i++)
        {
            if (_tentacles[i] is { } tentacle && !tentacle.IsOpen)
            {
                tentacle.ExtraRoll = 0.25f * MathF.Sin((Age * 1.7f) + i);
            }
        }

        switch (State)
        {
            case SquidState.Arriving:
                if (ahead < StationDistance + 30f)
                {
                    Callout("WARNING  ABYSSAL SQUID", 2);
                    Begin(SquidState.Nautiloids, context);
                }

                break;

            case SquidState.Nautiloids:
                UpdateNautiloids(deltaSeconds, context);
                break;

            case SquidState.Lash:
                UpdateLash(deltaSeconds, context);
                break;

            case SquidState.Ink:
                UpdateInk(deltaSeconds, context);
                break;
        }
    }

    /// <inheritdoc />
    public override void OnDestroyed(EnemyContext context)
    {
        context.Play(Sfx.BossExplosion);
        for (int i = 0; i < 6; i++)
        {
            float angle = i * MathF.Tau / 6f;
            var drift = new Vector3(MathF.Cos(angle) * 6f, MathF.Sin(angle) * 6f, context.PlayerSpeed * 0.8f);
            context.Spawn(new Wreckage(EnemyKind.Squid, Position + (drift * 0.3f), drift, 0, new Vector3(0.25f),
                sinkRate: 4f, lifetime: 2.4f + (i * 0.2f), spin: new Vector3(1.1f, 0.7f, 1.6f) * (i % 2 == 0 ? 1f : -1f)));
        }
    }

    private void Build(EnemyContext context)
    {
        _built = true;
        _eye = new WeakPoint(EnemyKind.SquidEye, EyeHealth, radius: 2.6f, look: 0, explosionSize: 5f);
        _eye.AttachTo(this, new Vector3(0f, 1.5f, -6f));
        context.Spawn(_eye);
        Vector3[] roots = [new(-5f, -5f, -2f), new(-1.8f, -6f, -3f), new(1.8f, -6f, -3f), new(5f, -5f, -2f)];
        for (int i = 0; i < _tentacles.Length; i++)
        {
            var tentacle = new WeakPoint(EnemyKind.SquidTentacle, TentacleHealth, radius: 2f, look: 0, explosionSize: 2.5f) { FollowsAttitude = false };
            tentacle.AttachTo(this, roots[i]);
            _tentacles[i] = tentacle;
            context.Spawn(tentacle);
        }
    }

    private void Begin(SquidState state, EnemyContext context)
    {
        State = state;
        _stateTime = 0f;
        _count = 0;
        _timer = 0.6f;
        switch (state)
        {
            case SquidState.Lash when TentaclesLeft > 0:
                Callout("WARNING  TENTACLES", 1);
                break;
            case SquidState.Ink:
                Callout("WARNING  INK", 1);
                _inkWeight = 1f;
                context.Play(Sfx.Phase, 1f, 0.5f);
                break;
            case SquidState.Nautiloids:
                Callout("WARNING  NAUTILOIDS", 1);
                break;
        }
    }

    /// <summary>Four nautiloids, one per quarter in a shuffled order, each landing a beat after the last; then the eye opens.</summary>
    private void UpdateNautiloids(float deltaSeconds, EnemyContext context)
    {
        if (_count == 0)
        {
            _count = 1;
            int[] order = [0, 1, 3, 2];
            int shift = _random.Next(4);
            bool hurried = HealthFraction < 0.5f;
            for (int i = 0; i < 4; i++)
            {
                int quadrant = order[(i + shift) % 4];
                float warn = 1.5f + (i * (hurried ? 0.6f : 0.8f));
                context.Spawn(Telegraph.Quadrant(quadrant, warn, strikeSeconds: 0.5f, damage: 22f, lead: 50f));
                var centre = new Vector2((quadrant & 1) == 0 ? -5.75f : 5.75f, quadrant < 2 ? 4.9f : -3.4f);
                var shell = new FlyingProp(PropLook.Nautiloid, new Vector3(Position.X, Position.Y, context.AheadOfPlayer(Position) - 4f),
                    new Vector3(centre, 0.5f), warn, relativeToPlayer: true, scale: new Vector3(1.4f), spin: new Vector3(0f, 0f, 4f), arc: 6f, explodes: true);
                context.Spawn(shell);
            }

            context.Play(Sfx.MissileLaunch, 1f, 0.7f);
        }

        if (_count == 1 && _stateTime > 4.6f)
        {
            _count = 2;
            _eye?.Open(EyeOpenSeconds);
            context.Play(Sfx.HatchOpen, 1f, 0.6f);
            Callout("EYE OPEN - FIRE!");
        }

        if (_count == 2 && _stateTime > 4.6f + EyeOpenSeconds)
        {
            Begin(TentaclesLeft > 0 ? SquidState.Lash : SquidState.Ink, context);
        }
    }

    /// <summary>Three lashes, each from a live tentacle along a marked line; the lashing tentacle can be cut.</summary>
    private void UpdateLash(float deltaSeconds, EnemyContext context)
    {
        _timer -= deltaSeconds;
        if (_timer <= 0f && _count < 3)
        {
            WeakPoint? tentacle = _tentacles.Where(t => t is { IsActive: true }).Skip(_count % Math.Max(1, TentaclesLeft)).FirstOrDefault();
            if (tentacle is null)
            {
                Begin(SquidState.Ink, context);
                return;
            }

            _timer = 2.4f;
            float angle = ((_random.NextSingle() * 140f) - 70f) * MathF.PI / 180f;
            var through = new Vector2(context.PlayerPosition.X, context.PlayerPosition.Y);
            context.Spawn(Telegraph.Line(through, angle, halfThickness: 1.4f, warnSeconds: 1.3f, strikeSeconds: 0.4f, damage: 22f, lead: 40f));
            tentacle.Open(2.6f);
            tentacle.ExtraRoll = (MathF.PI * 0.5f) - angle;
            context.Play(Sfx.Slash, 0.9f, 0.6f);
            _count++;
        }

        if (_count >= 3 && _timer <= 0f)
        {
            Begin(SquidState.Ink, context);
        }
    }

    /// <summary>The murk thickens, a school of fish ships comes out of it, and rings of plasma pulse from the squid.</summary>
    private void UpdateInk(float deltaSeconds, EnemyContext context)
    {
        if (_count == 0)
        {
            _count = 1;
            for (int i = 0; i < 4; i++)
            {
                var fish = new FishShip(Position + new Vector3((i - 1.5f) * 4f, -3f + (i % 2 * 3f), -8f), phase: i * 0.6f);
                context.Spawn(fish);
            }
        }

        _timer -= deltaSeconds;
        if (_timer <= 0f)
        {
            _timer = 1.8f;
            context.FirePlasmaRing(Position + new Vector3(0f, 0f, -6f), 12, 6f, 24f, phase: Age);
        }

        if (_stateTime > 6.5f)
        {
            Begin(SquidState.Nautiloids, context);
        }
    }
}
