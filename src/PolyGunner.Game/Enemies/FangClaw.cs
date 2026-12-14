using System.Numerics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;

namespace PolyGunner.Game.Enemies;

/// <summary>What the Fang Claw is doing.</summary>
public enum FangClawState
{
    /// <summary>Powering in from ahead.</summary>
    Arriving,

    /// <summary>Swinging round to a new face.</summary>
    Turning,

    /// <summary>Nose on: its turrets open up, and are open to fire while they shoot.</summary>
    Turrets,

    /// <summary>Broadside: its flank launchers open and fire missiles; drones launch.</summary>
    Broadside,

    /// <summary>Stern on: the warp beam sweeps half the screen at a time, and the drive core opens while it fires.</summary>
    WarpBeam,
}

/// <summary>
/// The Fang Claw, Warlord Kragg's flagship and the campaign's last fight. It turns to fight with each face in turn: nose
/// on, its three turrets open up and can be hit while they fire; broadside, its two launchers fire missiles (and drones
/// spill out of its hangar); stern on, its warp drive fires a beam over half the screen at a time while the drive core
/// lies open. Knock out every turret, launcher and the core to bring it down.
/// </summary>
public sealed class FangClaw : BossEnemy
{
    /// <summary>The id levels use to ask for this boss.</summary>
    public const string Id = "fang-claw";

    /// <summary>How far ahead it holds.</summary>
    public const float StationDistance = 95f;

    /// <summary>Hits per turret, launcher and the core.</summary>
    public const int TurretHealth = 12, LauncherHealth = 18, CoreHealth = 40;

    /// <summary>Total hits to bring it down.</summary>
    public const int TotalHealth = (TurretHealth * 3) + (LauncherHealth * 2) + CoreHealth;

    private const float ArrivalDistance = 320f;
    private const float TurnSeconds = 2.2f;

    private static readonly Vector3[] TurretMounts = [new(0f, 3.4f, -14f), new(-4.2f, 2.6f, -8f), new(4.2f, 2.6f, -8f)];
    // On the flank that faces you broadside on (+x turns toward the player at a quarter turn), standing out from the hull.
    private static readonly Vector3[] LauncherMounts = [new(9.2f, 1.2f, -3f), new(9.2f, 1.2f, 6f)];
    private static readonly Vector3 CoreMount = new(0f, 0.8f, 20f);

    private readonly WeakPoint?[] _turrets = new WeakPoint?[3];
    private readonly WeakPoint?[] _launchers = new WeakPoint?[2];
    private WeakPoint? _core;
    private bool _built;
    private float _stateTime;
    private float _turnFrom;
    private float _turnTo;
    private FangClawState _after;
    private float _timer;
    private int _count;
    private Vector2 _beamAt;
    private float _beamFireIn;

    /// <summary>Creates the warship well ahead of <paramref name="playerPosition"/>.</summary>
    public FangClaw(Vector3 playerPosition)
        : base(EnemyKind.FangClaw, playerPosition + new Vector3(0f, 2f, ArrivalDistance), health: 1, radius: 10f)
    {
    }

    /// <summary>What it's doing now.</summary>
    public FangClawState State { get; private set; } = FangClawState.Arriving;

    /// <summary>Its turrets, launchers and core (null until built).</summary>
    public IEnumerable<WeakPoint?> Parts => _turrets.Concat(_launchers).Append(_core);

    /// <inheritdoc />
    public override string DisplayName => "FANG CLAW";

    /// <inheritdoc />
    public override float HealthFraction => !_built ? 1f : Parts.Sum(p => p is { IsActive: true } ? p.Health : 0) / (float)TotalHealth;

    /// <inheritdoc />
    public override bool IsVulnerableNow => Parts.Any(p => p is { IsActive: true, IsOpen: true });

    /// <inheritdoc />
    public override string? Objective => !_built ? null : State switch
    {
        FangClawState.Turrets => $"TURRETS {Alive(_turrets)}",
        FangClawState.Broadside => $"LAUNCHERS {Alive(_launchers)}",
        FangClawState.WarpBeam => "DRIVE CORE",
        _ => null,
    };

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override float ExplosionSize => 12f;

    /// <inheritdoc />
    public override float ContactDamage => 30f;

    /// <inheritdoc />
    public override Vector4? Light => new Vector4(1f, 0.25f, 0.2f, 16f);

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        if (!_built)
        {
            Build(context);
        }

        if (Parts.All(p => p is not { IsActive: true }))
        {
            Destroy(_core?.LastHitByPlayer ?? true);
            return;
        }

        _stateTime += deltaSeconds;
        float ahead = context.AheadOfPlayer(Position);
        float closing = Math.Clamp((ahead - StationDistance) * 0.8f, -20f, 90f);
        float targetX = (context.PlayerPosition.X * 0.2f) + (3f * MathF.Sin(Age * 0.25f));
        float targetY = 2f + (1.2f * MathF.Sin(Age * 0.4f));
        Velocity = new Vector3((targetX - Position.X) * 0.6f, (targetY - Position.Y) * 1f, context.PlayerSpeed - closing);
        Roll = 0.04f * MathF.Sin(Age * 0.5f);
        Frame = State == FangClawState.WarpBeam && _timer < 1.8f ? 1 : 0;
        PlaceParts();

        switch (State)
        {
            case FangClawState.Arriving:
                if (ahead < StationDistance + 30f)
                {
                    Callout("WARNING  FANG CLAW", 3);
                    NextFace(context);
                }

                break;

            case FangClawState.Turning:
                float t = Math.Clamp(_stateTime / TurnSeconds, 0f, 1f);
                Yaw = _turnFrom + ((_turnTo - _turnFrom) * t * t * (3f - (2f * t)));
                if (t >= 1f)
                {
                    Begin(_after, context);
                }

                break;

            case FangClawState.Turrets:
                UpdateTurrets(deltaSeconds, context);
                break;

            case FangClawState.Broadside:
                UpdateBroadside(deltaSeconds, context);
                break;

            case FangClawState.WarpBeam:
                UpdateWarpBeam(deltaSeconds, context);
                break;
        }
    }

    /// <inheritdoc />
    public override void OnDestroyed(EnemyContext context)
    {
        context.Play(Sfx.BossExplosion);
        for (int i = 0; i < 8; i++)
        {
            float angle = i * MathF.Tau / 8f;
            var drift = new Vector3(MathF.Cos(angle) * 9f, (MathF.Sin(angle) * 6f) + 2f, context.PlayerSpeed * 0.8f);
            context.Spawn(new Wreckage(EnemyKind.FangClaw, Position + (drift * 0.4f), drift, 0, new Vector3(0.2f + (i * 0.02f)),
                sinkRate: 6f, lifetime: 2.6f + (i * 0.2f), spin: new Vector3(0.6f, 1.1f, 0.9f) * (i % 2 == 0 ? 1f : -1f)));
        }
    }

    private static int Alive(WeakPoint?[] parts) => parts.Count(p => p is { IsActive: true });

    private void Build(EnemyContext context)
    {
        _built = true;
        for (int i = 0; i < _turrets.Length; i++)
        {
            _turrets[i] = new WeakPoint(EnemyKind.FangClawPart, TurretHealth, radius: 2f, look: 0);
        }

        for (int i = 0; i < _launchers.Length; i++)
        {
            _launchers[i] = new WeakPoint(EnemyKind.FangClawPart, LauncherHealth, radius: 3.4f, look: 1) { HitOffset = new Vector3(-1.2f, 0f, 0f) };
        }

        _core = new WeakPoint(EnemyKind.FangClawPart, CoreHealth, radius: 3f, look: 2, explosionSize: 5f);
        foreach (WeakPoint? part in Parts)
        {
            part!.AttachTo(this, Vector3.Zero);
            context.Spawn(part);
        }

        PlaceParts();
    }

    /// <summary>Keeps each part on its spot on the hull as the ship turns (local x is mirrored in rail space).</summary>
    private void PlaceParts()
    {
        Matrix4x4 turn = Matrix4x4.CreateRotationY(Yaw);
        Vector3 Mount(Vector3 local)
        {
            Vector3 r = Vector3.Transform(local, turn);
            return new Vector3(-r.X, r.Y, r.Z);
        }

        for (int i = 0; i < _turrets.Length; i++)
        {
            if (_turrets[i] is { } turret)
            {
                turret.Mount = Mount(TurretMounts[i]);
            }
        }

        for (int i = 0; i < _launchers.Length; i++)
        {
            if (_launchers[i] is { } launcher)
            {
                launcher.Mount = Mount(LauncherMounts[i]);
            }
        }

        if (_core is not null)
        {
            _core.Mount = Mount(CoreMount);
        }
    }

    /// <summary>Picks the next face that still has something to fight with, and turns to it.</summary>
    private void NextFace(EnemyContext context)
    {
        FangClawState[] order = [FangClawState.Turrets, FangClawState.Broadside, FangClawState.WarpBeam];
        int from = State switch
        {
            FangClawState.Turrets => 0,
            FangClawState.Broadside => 1,
            FangClawState.WarpBeam => 2,
            _ => -1,
        };

        for (int step = 1; step <= 3; step++)
        {
            FangClawState next = order[(from + step + 3) % 3];
            bool armed = next switch
            {
                FangClawState.Turrets => Alive(_turrets) > 0,
                FangClawState.Broadside => Alive(_launchers) > 0,
                _ => _core is { IsActive: true },
            };

            if (armed)
            {
                TurnTo(next, context);
                return;
            }
        }
    }

    private void TurnTo(FangClawState next, EnemyContext context)
    {
        float yaw = next switch
        {
            FangClawState.Broadside => MathF.PI * 0.5f,
            FangClawState.WarpBeam => MathF.PI,
            _ => 0f,
        };

        // Always swing the short way round.
        float from = Yaw % MathF.Tau;
        float delta = yaw - from;
        delta -= MathF.Tau * MathF.Round(delta / MathF.Tau);
        _turnFrom = from;
        _turnTo = from + delta;
        _after = next;
        State = FangClawState.Turning;
        _stateTime = 0f;
        context.Play(Sfx.Rotor, 0.6f, 0.5f);
        Callout(next switch
        {
            FangClawState.Broadside => "WARNING  BROADSIDE",
            FangClawState.WarpBeam => "WARNING  WARP DRIVE CHARGING",
            _ => "WARNING  TURRETS",
        }, 1);
    }

    private void Begin(FangClawState state, EnemyContext context)
    {
        State = state;
        _stateTime = 0f;
        _timer = 0.8f;
        _count = 0;
        if (state == FangClawState.Broadside)
        {
            foreach (WeakPoint? launcher in _launchers)
            {
                launcher?.Open(11f);
            }

            context.Play(Sfx.HatchOpen, 1f, 0.8f);
        }
    }

    /// <summary>Each turret in turn opens, fires a burst (and can be hit while it does), and shuts.</summary>
    private void UpdateTurrets(float deltaSeconds, EnemyContext context)
    {
        _timer -= deltaSeconds;
        if (_timer <= 0f)
        {
            WeakPoint? turret = null;
            for (int i = 0; i < _turrets.Length && turret is null; i++)
            {
                WeakPoint? candidate = _turrets[(_count + i) % _turrets.Length];
                if (candidate is { IsActive: true })
                {
                    turret = candidate;
                    _count += i;
                }
            }

            _count++;
            _timer = 1.6f;
            if (turret is not null)
            {
                turret.Open(2.2f);
                for (int s = 0; s < 3; s++)
                {
                    context.FireAtPlayer(turret.Position + new Vector3(0f, 0f, -1.5f), speedScale: 1f, spreadX: (s - 1) * 1.6f, lead: 0.3f);
                }
            }
        }

        if (_stateTime > 11f || Alive(_turrets) == 0)
        {
            NextFace(context);
        }
    }

    /// <summary>Launchers open the whole time, firing salvos; two drones out of the hangar.</summary>
    private void UpdateBroadside(float deltaSeconds, EnemyContext context)
    {
        _timer -= deltaSeconds;
        if (_timer <= 0f)
        {
            _timer = 2.4f;
            foreach (WeakPoint? launcher in _launchers)
            {
                if (launcher is not { IsActive: true })
                {
                    continue;
                }

                for (int m = 0; m < 2; m++)
                {
                    Vector3 relative = Vector3.Normalize(new Vector3((m - 0.5f) * 1.4f, 0.9f, -1f)) * context.Tuning.MissileSpeed;
                    context.Spawn(new Missile(launcher.Position + new Vector3(0f, 1f, -1f), relative, context.Tuning));
                }
            }

            context.Play(Sfx.MissileLaunch);
        }

        if (_count == 0 && _stateTime > 2f)
        {
            _count = 1;
            for (int i = 0; i < 2; i++)
            {
                context.Spawn(new Drone(Position + new Vector3((i * 2 - 1) * 4f, -2f, -6f), seed: 11 + (i * 5)));
            }
        }

        if (_stateTime > 11f || Alive(_launchers) == 0)
        {
            foreach (WeakPoint? launcher in _launchers)
            {
                launcher?.Close();
            }

            NextFace(context);
        }
    }

    /// <summary>
    /// Three warp beams, each aimed at where you are (a ring marks it while the drive charges; move out of it), the drive
    /// core open while each charges and fires.
    /// </summary>
    private void UpdateWarpBeam(float deltaSeconds, EnemyContext context)
    {
        const float warn = 1.5f, strike = 1.1f, gap = 1.2f, radius = 3.4f;
        _timer -= deltaSeconds;
        if (_timer <= 0f && _count < 3)
        {
            _timer = warn + strike + gap;
            _beamAt = new Vector2(context.PlayerPosition.X, context.PlayerPosition.Y);
            _beamFireIn = warn;
            context.Spawn(Telegraph.Disc(_beamAt, radius, warn, strike, damage: 30f, lead: 60f).As(TelegraphStyle.Beam));
            context.Play(Sfx.ChargeUp, 1f, 0.6f);
            _core?.Open(warn + strike + 1.2f);
            _count++;
        }

        if (_beamFireIn > 0f)
        {
            _beamFireIn -= deltaSeconds;
            if (_beamFireIn <= 0f)
            {
                // The beam itself: from the drive, through the marked ring, past the ship.
                float ahead = context.AheadOfPlayer(Position);
                var from = new Vector3(_beamAt, -10f);
                var beam = new FlyingProp(PropLook.Beam, from, from, strike, scale: new Vector3(radius * 0.35f, radius * 0.35f, ahead + 4f));
                (float yaw, float pitch) = FlyingProp.AimAlong(new Vector3(Position.X - _beamAt.X, Position.Y - _beamAt.Y, ahead + 10f));
                beam.SetAttitude(yaw, pitch, 0f);
                context.Spawn(beam);
                context.Play(Sfx.BeamFire, 1f, 0.6f);
            }
        }

        if (_count >= 3 && _timer <= 0f)
        {
            NextFace(context);
        }
        else if (_core is not { IsActive: true })
        {
            NextFace(context);
        }
    }
}
