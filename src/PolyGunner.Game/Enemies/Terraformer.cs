using System.Numerics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Data;

namespace PolyGunner.Game.Enemies;

/// <summary>The four worlds the Terraformer makes, in the order it makes them.</summary>
public enum TerraPhase
{
    /// <summary>Ice: shards along marked lines, walls of ice dropping over half the screen.</summary>
    Ice,

    /// <summary>Magma: the ground turns to lava; globs, lava waves and firebirds.</summary>
    Magma,

    /// <summary>Water: an ocean; walls of water crashing over halves, schools of fish ships.</summary>
    Water,

    /// <summary>Green: grassland; vines lashing along lines, butterflies.</summary>
    Green,
}

/// <summary>
/// The Terraformer, Terra Nova's boss: a planet-shaping engine - a great ring round a glowing core - that remakes the
/// world around the fight four times: ice, then magma, then ocean, then grassland. Each world brings its own attacks and
/// its own creatures. Its core opens after each round of attacks; knock a quarter of its strength off and it reshapes
/// the world again.
/// </summary>
public sealed class Terraformer : BossEnemy
{
    /// <summary>The id levels use to ask for this boss.</summary>
    public const string Id = "terraformer";

    /// <summary>Hits per phase.</summary>
    public const int PhaseHealth = 24;

    /// <summary>How far ahead it hovers.</summary>
    public const float StationDistance = 85f;

    private const float ArrivalDistance = 280f;
    private const float CoreOpenSeconds = 5f;

    private readonly Random _random = new(17);
    private WeakPoint? _core;
    private float _stateTime;
    private int _attacks;
    private float _timer;
    private bool _arrived;
    private bool _coreWindow;
    private EnvironmentData? _world;

    /// <summary>Creates the Terraformer well ahead of <paramref name="playerPosition"/>.</summary>
    public Terraformer(Vector3 playerPosition)
        : base(EnemyKind.Terraformer, playerPosition + new Vector3(0f, 4f, ArrivalDistance), health: 1, radius: 9f)
    {
    }

    /// <summary>The world it's made right now.</summary>
    public TerraPhase Phase { get; private set; } = TerraPhase.Ice;

    /// <summary>Its current core (one per phase; null until built).</summary>
    public WeakPoint? Core => _core;

    /// <inheritdoc />
    public override string DisplayName => "TERRAFORMER";

    /// <inheritdoc />
    public override float HealthFraction =>
        ((3 - (int)Phase) * PhaseHealth + (_core is { IsActive: true } ? _core.Health : 0)) / (float)(PhaseHealth * 4);

    /// <inheritdoc />
    public override bool IsVulnerableNow => _core is { IsOpen: true };

    /// <inheritdoc />
    public override string? Objective => Phase.ToString().ToUpperInvariant();

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override float ExplosionSize => 11f;

    /// <inheritdoc />
    public override float ContactDamage => 25f;

    /// <inheritdoc />
    public override EnvironmentData? EnvironmentOverride => _world;

    /// <inheritdoc />
    public override Vector4? Light => Phase switch
    {
        TerraPhase.Ice => new Vector4(0.6f, 0.85f, 1f, 16f),
        TerraPhase.Magma => new Vector4(1f, 0.45f, 0.1f, 18f),
        TerraPhase.Water => new Vector4(0.3f, 0.6f, 1f, 16f),
        _ => new Vector4(0.5f, 1f, 0.4f, 16f),
    };

    /// <summary>The world each phase makes (the ice phase keeps the level's own snow).</summary>
    public static EnvironmentData? WorldFor(TerraPhase phase)
    {
        EnvironmentData? world = phase switch
        {
            TerraPhase.Magma => EnvironmentPresets.Create(EnvironmentPreset.MoltenWorld),
            TerraPhase.Water => EnvironmentPresets.Create(EnvironmentPreset.Ocean),
            TerraPhase.Green => EnvironmentPresets.Create(EnvironmentPreset.GrasslandDay) with
            {
                Clouds = new CloudsData { Height = 50f, Density = 0.35f, Layer = CloudLayer.Above },
            },
            _ => null,
        };

        if (world is not null)
        {
            world.Music = MusicTracks.BossThemeFor(Id) ?? world.Music;
        }

        return world;
    }

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        if (_core is null)
        {
            NewCore(context);
        }

        _stateTime += deltaSeconds;
        float ahead = context.AheadOfPlayer(Position);
        float closing = Math.Clamp((ahead - StationDistance) * 0.8f, -20f, 70f);
        float targetX = (context.PlayerPosition.X * 0.25f) + (5f * MathF.Sin(Age * 0.3f));
        float targetY = 4f + (1.5f * MathF.Sin(Age * 0.7f));
        Velocity = new Vector3((targetX - Position.X) * 0.7f, (targetY - Position.Y) * 1.2f, context.PlayerSpeed - closing);
        Roll += deltaSeconds * (0.4f + (_coreWindow ? 1.2f : 0f));
        Frame = (int)Phase;

        if (!_arrived)
        {
            if (ahead < StationDistance + 30f)
            {
                _arrived = true;
                Callout("WARNING  TERRAFORMER", 2);
                _stateTime = 0f;
                _timer = 1f;
            }

            return;
        }

        if (_core is { IsActive: false } core)
        {
            if (Phase == TerraPhase.Green)
            {
                Destroy(core.LastHitByPlayer);
                return;
            }

            // Reshape the world and come again.
            Phase++;
            _world = WorldFor(Phase);
            EnvironmentVersion++;
            context.Play(Sfx.Thunder, 1f, 0.7f);
            Callout($"WARNING  {Phase.ToString().ToUpperInvariant()} WORLD", 2);
            NewCore(context);
            _attacks = 0;
            _coreWindow = false;
            _stateTime = 0f;
            _timer = 1.6f;
            return;
        }

        if (_coreWindow)
        {
            if (_core is not { IsOpen: true })
            {
                _coreWindow = false;
                _timer = 0.8f;
            }

            return;
        }

        _timer -= deltaSeconds;
        if (_timer > 0f)
        {
            return;
        }

        if (_attacks >= 3)
        {
            _attacks = 0;
            _coreWindow = true;
            _core?.Open(CoreOpenSeconds);
            context.Play(Sfx.HatchOpen, 1f, 0.7f);
            Callout("CORE OPEN - FIRE!");
            return;
        }

        _timer = Attack(context);
        _attacks++;
    }

    /// <inheritdoc />
    public override void OnDestroyed(EnemyContext context)
    {
        context.Play(Sfx.BossExplosion);
        for (int i = 0; i < 6; i++)
        {
            float angle = i * MathF.Tau / 6f;
            var drift = new Vector3(MathF.Cos(angle) * 8f, MathF.Sin(angle) * 6f, context.PlayerSpeed * 0.8f);
            context.Spawn(new Wreckage(EnemyKind.Terraformer, Position + (drift * 0.3f), drift, i % 4, new Vector3(0.25f),
                sinkRate: 5f, lifetime: 2.4f + (i * 0.2f), spin: new Vector3(1.2f, 0.9f, 1.4f) * (i % 2 == 0 ? 1f : -1f)));
        }
    }

    private void NewCore(EnemyContext context)
    {
        _core = new WeakPoint(EnemyKind.TerraformerCore, PhaseHealth, radius: 3f, look: (int)Phase, explosionSize: 5f) { FollowsAttitude = false };
        _core.AttachTo(this, new Vector3(0f, 0f, -2.5f));
        context.Spawn(_core);
    }

    /// <summary>One attack from the current world; returns the seconds until the next.</summary>
    private float Attack(EnemyContext context)
    {
        var player = new Vector2(context.PlayerPosition.X, context.PlayerPosition.Y);
        switch (Phase)
        {
            case TerraPhase.Ice when _attacks == 1:
            {
                // A slab of ice swinging in across the screen at your height: climb or dive out of its way.
                float y = Math.Clamp(player.Y, Telegraph.Bottom + 2.2f, Telegraph.Top - 2.2f);
                context.Spawn(Telegraph.Line(new Vector2(0f, y), 0f, 2.2f, 1.6f, 0.6f, damage: 24f, lead: 50f).As(TelegraphStyle.Hidden));
                var drop = new Vector3(0f, y, 0.5f);
                context.Spawn(new FlyingProp(PropLook.IceWall, drop + new Vector3(0f, y >= 0.75f ? 12f : -12f, 50f), drop, 1.6f, scale: new Vector3(11.5f, 2.2f, 1f)));
                context.Play(Sfx.Thunder, 0.6f, 1.4f);
                return 2.6f;
            }

            case TerraPhase.Ice:
            {
                // Three shards along marked lines.
                for (int i = 0; i < 3; i++)
                {
                    float angle = ((_random.NextSingle() * 160f) - 80f) * MathF.PI / 180f;
                    Vector2 through = player + new Vector2((i - 1) * 4f, 0f);
                    float warn = 1.3f + (i * 0.35f);
                    context.Spawn(Telegraph.Line(through, angle, 1.1f, warn, 0.35f, damage: 20f, lead: 45f));
                    var shard = new FlyingProp(PropLook.IceShard, new Vector3(Position.X, Position.Y, context.AheadOfPlayer(Position)),
                        new Vector3(through, 0.5f), warn, scale: new Vector3(1.6f));
                    shard.SetAttitude(0f, 0f, (MathF.PI * 0.5f) - angle);
                    context.Spawn(shard);
                }

                context.Play(Sfx.Slash, 0.8f, 1.5f);
                return 2.4f;
            }

            case TerraPhase.Magma when _attacks == 1:
                for (int i = 0; i < 2; i++)
                {
                    context.Spawn(new Firebird(Position + new Vector3((i * 2 - 1) * 8f, -10f, -6f), context.GroundY(Position.Z, -12f), phase: i * 1.1f));
                }

                context.Spawn(new LavaWave(new Vector3(0f, context.GroundY(Position.Z, -12f), Position.Z - 6f), player.X < 0f ? -1 : 1));
                return 3f;

            case TerraPhase.Magma:
                for (int i = 0; i < 6; i++)
                {
                    context.FireLavaAtPlayer(Position + new Vector3(0f, -2f, -3f), flightSeconds: 1.1f + (i * 0.06f),
                        spread: new Vector2((i - 2.5f) * 2f, (i % 3) * 1.5f), playSound: i == 0);
                }

                return 2.2f;

            case TerraPhase.Water when _attacks == 1:
                for (int i = 0; i < 4; i++)
                {
                    context.Spawn(new FishShip(Position + new Vector3((i - 1.5f) * 4f, -2f + ((i & 1) * 4f), -8f), phase: i * 0.5f));
                }

                context.FirePlasmaRing(Position + new Vector3(0f, 0f, -4f), 12, 6f, 24f, phase: Age);
                return 3f;

            case TerraPhase.Water:
            {
                // A column of water crashing down where you are: slip left or right out of it.
                float x = Math.Clamp(player.X, Telegraph.Left + 3f, Telegraph.Right - 3f);
                context.Spawn(Telegraph.Line(new Vector2(x, 0.75f), MathF.PI * 0.5f, 3f, 1.5f, 0.7f, damage: 24f, lead: 50f).As(TelegraphStyle.Hidden));
                var at = new Vector3(x, 0.75f, 0.5f);
                context.Spawn(new FlyingProp(PropLook.WaterWall, at + new Vector3(0f, 16f, 50f), at, 1.5f, scale: new Vector3(3f, 8.25f, 1f)));
                context.Play(Sfx.Thunder, 0.7f, 0.6f);
                return 2.6f;
            }

            case TerraPhase.Green when _attacks == 1:
                for (int i = 0; i < 2; i++)
                {
                    context.Spawn(new Butterfly(Position + new Vector3((i * 2 - 1) * 6f, 0f, -6f), phase: i * 1.3f));
                }

                return 2.4f;

            default:
            {
                // Vines whipping along two crossing lines.
                float a = ((_random.NextSingle() * 60f) + 20f) * MathF.PI / 180f;
                for (int i = 0; i < 2; i++)
                {
                    float angle = i == 0 ? a : -a;
                    context.Spawn(Telegraph.Line(player, angle, 1.2f, 1.4f + (i * 0.5f), 0.4f, damage: 22f, lead: 45f).As(TelegraphStyle.Hidden));
                    var vine = new FlyingProp(PropLook.Vine, new Vector3(player, 40f), new Vector3(player, 0.5f), 1.4f + (i * 0.5f), scale: new Vector3(1.2f, 14f, 1.2f));
                    vine.SetAttitude(0f, 0f, (MathF.PI * 0.5f) - angle);
                    context.Spawn(vine);
                }

                context.Play(Sfx.Slash, 0.9f, 0.8f);
                return 2.6f;
            }
        }
    }
}
