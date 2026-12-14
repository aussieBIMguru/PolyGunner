using System.Numerics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;

namespace PolyGunner.Game.Enemies;

/// <summary>What Silverback is doing.</summary>
public enum SilverbackState
{
    /// <summary>Bounding in over the treetops.</summary>
    Arriving,

    /// <summary>A leap to a new spot across the canopy.</summary>
    Jumping,

    /// <summary>Firing its fists at you on their cables, and reeling them in.</summary>
    Fists,

    /// <summary>Tearing a tree out of the canopy and hurling it along a marked line.</summary>
    Trees,

    /// <summary>Squared up, shoulder launchers open, firing missiles: the launchers are its weak points.</summary>
    Missiles,
}

/// <summary>
/// Silverback, Arborea's boss: a grey and red gorilla mech piloted by Gorrak, crashing about on the treetops ahead. It leaps
/// from spot to spot, fires its fists at you (they reel back in), rips trees out of the canopy and hurls them along
/// lines projected across the screen, then squares up and opens its two shoulder missile launchers - its weak points.
/// Knock one launcher out and it roars and starts the whole round again; the second time, finish the other.
/// </summary>
public sealed class Silverback : BossEnemy
{
    /// <summary>The id levels use to ask for this boss.</summary>
    public const string Id = "silverback";

    /// <summary>Hits each launcher takes.</summary>
    public const int LauncherHealth = 26;

    /// <summary>How far ahead it fights.</summary>
    public const float StationDistance = 80f;

    /// <summary>Pose frames: idle, crouch, arms up (tree), fists out, roar.</summary>
    public const int PoseFrames = 5;

    private const float ArrivalDistance = 300f;
    private const float CentreAboveCanopy = 8f;
    private const float MissilePhaseSeconds = 10f;

    private readonly WeakPoint?[] _launchers = new WeakPoint?[2];
    private readonly Random _random = new(8);
    private bool _built;
    private float _stateTime;
    private int _step;
    private int _count;
    private float _jumpFromX;
    private float _jumpToX;
    private float _salvoTimer;
    private float _lineAngle;
    private bool _thrown;
    private int _launchersAtStart;
    private readonly List<ThrownFist> _fists = [];

    /// <summary>Creates the mech well ahead of <paramref name="playerPosition"/>.</summary>
    public Silverback(Vector3 playerPosition)
        : base(EnemyKind.Silverback, playerPosition + new Vector3(0f, 2f, ArrivalDistance), health: 1, radius: 7f)
    {
    }

    /// <summary>What it's doing now.</summary>
    public SilverbackState State { get; private set; } = SilverbackState.Arriving;

    /// <summary>Launchers still standing.</summary>
    public int LaunchersLeft => _launchers.Count(l => l is { IsActive: true });

    /// <summary>Missile rounds it has started.</summary>
    public int MissileRounds { get; private set; }

    /// <summary>Its launchers (null until built).</summary>
    public IReadOnlyList<WeakPoint?> Launchers => _launchers;

    /// <inheritdoc />
    public override string DisplayName => "SILVERBACK";

    /// <inheritdoc />
    public override float HealthFraction =>
        !_built ? 1f : _launchers.Sum(l => l is { IsActive: true } ? l.Health : 0) / (float)(LauncherHealth * 2);

    /// <inheritdoc />
    public override bool IsVulnerableNow => _launchers.Any(l => l is { IsActive: true, IsOpen: true });

    /// <inheritdoc />
    public override string? Objective => _built ? $"LAUNCHERS {LaunchersLeft}" : null;

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override float ExplosionSize => 9f;

    /// <inheritdoc />
    public override float ContactDamage => 25f;

    /// <inheritdoc />
    public override Vector4? Light => new Vector4(1f, 0.3f, 0.2f, 10f);

    /// <inheritdoc />
    public override Vector3 LightOffset => new(0f, 6f, -3f);

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        if (!_built)
        {
            _built = true;
            for (int i = 0; i < 2; i++)
            {
                // Shoulder pods; local ±x is mirrored in rail space.
                var launcher = new WeakPoint(EnemyKind.SilverbackLauncher, LauncherHealth, radius: 2.2f, look: 0);
                launcher.AttachTo(this, new Vector3(i == 0 ? 4.6f : -4.6f, 7.6f, -0.5f));
                _launchers[i] = launcher;
                context.Spawn(launcher);
            }
        }

        _fists.RemoveAll(f => !f.IsActive);
        if (LaunchersLeft == 0)
        {
            Destroy(_launchers.FirstOrDefault(l => l is not null)?.LastHitByPlayer ?? true);
            return;
        }

        _stateTime += deltaSeconds;
        float ahead = context.AheadOfPlayer(Position);
        float canopy = context.GroundY(Position.Z, spaceFloor: -12f) + MathF.Max(2f, -context.GroundY(Position.Z, spaceFloor: -12f) - 6.2f);
        float rest = canopy + CentreAboveCanopy;
        float closing = Math.Clamp((ahead - StationDistance) * 0.9f, -20f, 80f);
        Velocity = new Vector3(0f, 0f, context.PlayerSpeed - closing);

        switch (State)
        {
            case SilverbackState.Arriving:
                Frame = (int)(Age * 3f) % 2;
                Position = Position with { Y = rest + (MathF.Abs(MathF.Sin(Age * 3f)) * 6f) };
                if (ahead < StationDistance + 30f)
                {
                    Callout("WARNING  SILVERBACK", 2);
                    StartJump(context);
                }

                break;

            case SilverbackState.Jumping:
                UpdateJump(context, rest);
                break;

            case SilverbackState.Fists:
                UpdateFists(context, rest);
                break;

            case SilverbackState.Trees:
                UpdateTrees(context, rest);
                break;

            case SilverbackState.Missiles:
                UpdateMissiles(deltaSeconds, context, rest);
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
            var drift = new Vector3(MathF.Cos(angle) * 7f, (MathF.Sin(angle) * 5f) + 4f, context.PlayerSpeed * 0.75f);
            context.Spawn(new Wreckage(EnemyKind.Silverback, Position + (drift * 0.3f), drift, i % PoseFrames, new Vector3(0.25f),
                sinkRate: 14f, lifetime: 2.2f + (i * 0.2f), spin: new Vector3(1.2f, 0.8f, 1.9f) * (i % 2 == 0 ? 1f : -1f)));
        }
    }

    private void Enter(SilverbackState state)
    {
        State = state;
        _stateTime = 0f;
        _count = 0;
        _thrown = false;
    }

    private void StartJump(EnemyContext context)
    {
        Enter(SilverbackState.Jumping);
        _jumpFromX = Position.X;
        float side = Position.X > 0f ? -1f : 1f;
        _jumpToX = Math.Clamp((side * (4f + ((float)_random.NextDouble() * 6f))) + (context.PlayerPosition.X * 0.3f), -10f, 10f);
        context.Play(Sfx.Roar, 0.6f, 0.8f);
    }

    /// <summary>A crouch, a high leap across, a crash landing that throws a ring of plasma; then the next attack.</summary>
    private void UpdateJump(EnemyContext context, float rest)
    {
        const float crouch = 0.4f, flight = 1.3f;
        if (_stateTime < crouch)
        {
            Frame = 1;
            Position = Position with { Y = rest - 1.2f };
            return;
        }

        float t = Math.Clamp((_stateTime - crouch) / flight, 0f, 1f);
        Frame = t < 1f ? 1 : 0;
        Position = new Vector3(_jumpFromX + ((_jumpToX - _jumpFromX) * t), rest + (16f * t * (1f - t) * 4f * 0.5f), Position.Z);
        Roll = MathF.Sin(t * MathF.PI) * 0.15f * MathF.Sign(_jumpToX - _jumpFromX);
        if (t >= 1f && _count == 0)
        {
            _count = 1;
            Roll = 0f;
            context.Play(Sfx.Stomp, 1f, 0.7f);
            context.Effects.Smoke(Position + new Vector3(0f, -7f, 0f), Vector3.Zero, 4f);
            context.FirePlasmaRing(Position + new Vector3(0f, -2f, -3f), 10, 7f, 24f, phase: Age);
        }

        if (_stateTime >= crouch + flight + 0.5f)
        {
            // The round: fists, a leap, trees, missiles; then again.
            _step++;
            switch (_step % 4)
            {
                case 1:
                    Enter(SilverbackState.Fists);
                    Callout("WARNING  ROCKET FISTS", 1);
                    break;
                case 2:
                    StartJump(context);
                    break;
                case 3:
                    Enter(SilverbackState.Trees);
                    break;
                default:
                    StartMissiles(context);
                    break;
            }
        }
    }

    /// <summary>Three throws, alternating hands, each at where the player is with a marker at the landing spot.</summary>
    private void UpdateFists(EnemyContext context, float rest)
    {
        Position = Position with { Y = Approach(Position.Y, rest, 10f, 0.05f) };
        Frame = _fists.Count > 0 ? 3 : 0;
        if (_count < 3 && _stateTime > 0.6f + (_count * 1.5f))
        {
            float side = (_count & 1) == 0 ? 1f : -1f;
            var target = new Vector2(context.PlayerPosition.X, context.PlayerPosition.Y);
            var fist = new ThrownFist(EnemyKind.SilverbackFist, this, new Vector3(side * 6.5f, 1f, -3f), target, outSeconds: 1f);
            _fists.Add(fist);
            context.Spawn(fist);
            context.Spawn(Telegraph.Disc(target, 2.6f, warnSeconds: 1f, strikeSeconds: 0.2f, damage: 0f, lead: 40f));
            context.Play(Sfx.MissileLaunch, 0.9f, 0.6f);
            _count++;
        }

        if (_count >= 3 && _fists.Count == 0 && _stateTime > 2f)
        {
            StartJump(context);
        }
    }

    /// <summary>Two trees: rip one out of the canopy, project its line across the screen, hurl it down the line.</summary>
    private void UpdateTrees(EnemyContext context, float rest)
    {
        Position = Position with { Y = Approach(Position.Y, rest, 10f, 0.05f) };
        const float pull = 1.1f, warn = 1.5f, gap = 0.9f;
        float cycle = pull + warn + gap;
        float local = _stateTime - (_count * cycle);
        if (_count >= 2)
        {
            Frame = 0;
            if (local > 0.2f)
            {
                StartJump(context);
            }

            return;
        }

        if (local < pull)
        {
            Frame = 1;
            if (!_thrown)
            {
                // Up out of the treetops beside it.
                _thrown = true;
                Vector3 from = new(Position.X + 5f, Position.Y - 10f, Position.Z);
                var tree = new FlyingProp(PropLook.Tree, from, from + new Vector3(-5f, 18f, 0f), pull, relativeToPlayer: false, scale: new Vector3(0.6f));
                context.Spawn(tree);
                context.Play(Sfx.Stomp, 0.8f, 1.2f);
                context.Effects.Smoke(from, Vector3.Zero, 3f);
            }

            return;
        }

        Frame = 2;
        if (local < pull + warn)
        {
            if (_thrown)
            {
                // Mark the line, then the tree comes down it.
                _thrown = false;
                float[] angles = [20f, -35f, 60f, -10f, 90f, 40f];
                _lineAngle = angles[(_step + _count) % angles.Length] * MathF.PI / 180f;
                var through = new Vector2(context.PlayerPosition.X, context.PlayerPosition.Y);
                context.Spawn(Telegraph.Line(through, _lineAngle, halfThickness: 1.7f, warnSeconds: warn, strikeSeconds: 0.35f, damage: 24f, lead: 45f));
                var hurl = new FlyingProp(PropLook.Tree, new Vector3(Position.X, Position.Y + 9f, context.AheadOfPlayer(Position)),
                    new Vector3(through.X, through.Y - 0f, 0.5f), warn, relativeToPlayer: true, scale: new Vector3(0.6f, 0.8f, 0.6f));
                hurl.SetAttitude(0f, 0f, (MathF.PI * 0.5f) - _lineAngle);
                context.Spawn(hurl);
                context.Play(Sfx.Roar, 0.9f, 1f);
            }

            return;
        }

        Frame = 0;
        if (local >= cycle)
        {
            _count++;
            _thrown = false;
        }
    }

    private void StartMissiles(EnemyContext context)
    {
        Enter(SilverbackState.Missiles);
        MissileRounds++;
        _launchersAtStart = LaunchersLeft;
        _salvoTimer = 1.4f;
        foreach (WeakPoint? launcher in _launchers)
        {
            launcher?.Open(MissilePhaseSeconds);
        }

        context.Play(Sfx.HatchOpen, 1f, 0.8f);
        Callout("LAUNCHERS OPEN - FIRE!");
    }

    /// <summary>Squared up and roaring: salvos from each open launcher until time's up or one is knocked out.</summary>
    private void UpdateMissiles(float deltaSeconds, EnemyContext context, float rest)
    {
        Frame = 4;
        Position = Position with { Y = Approach(Position.Y, rest, 10f, 0.05f), X = Approach(Position.X, context.PlayerPosition.X * 0.4f, 3f, deltaSeconds) };
        int left = LaunchersLeft;
        if (left < _launchersAtStart)
        {
            // One down: it staggers back, roars, and starts the round again.
            foreach (WeakPoint? launcher in _launchers)
            {
                launcher?.Close();
            }

            Callout(left == 1 ? "LAUNCHER DOWN! ONE MORE!" : "LAUNCHER DOWN!");
            context.Play(Sfx.Roar, 1f, 0.7f);
            _step = 0;
            StartJump(context);
            return;
        }

        _salvoTimer -= deltaSeconds;
        if (_salvoTimer <= 0f)
        {
            _salvoTimer = 2.2f;
            for (int i = 0; i < _launchers.Length; i++)
            {
                if (_launchers[i] is not { IsActive: true, IsOpen: true } launcher)
                {
                    continue;
                }

                float side = launcher.Mount.X > 0f ? 1f : -1f;
                for (int m = 0; m < 2; m++)
                {
                    Vector3 relative = Vector3.Normalize(new Vector3(side * (0.6f + (m * 0.3f)), 0.8f, -1f)) * context.Tuning.MissileSpeed;
                    context.Spawn(new Missile(launcher.Position + new Vector3(0f, 1f, -1f), relative, context.Tuning));
                }
            }

            context.Play(Sfx.MissileLaunch);
        }

        if (_stateTime > MissilePhaseSeconds)
        {
            _step = 0;
            StartJump(context);
        }
    }
}
