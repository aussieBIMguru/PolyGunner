using System.Numerics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;

namespace PolyGunner.Game.Enemies;

/// <summary>The five machines that combine, and how each fights alone.</summary>
public enum CombinerLook
{
    /// <summary>A leg: a hopping walker that stamps shock waves along the bottom of the screen.</summary>
    LeftLeg,

    /// <summary>The other leg.</summary>
    RightLeg,

    /// <summary>An arm: a gunship that fires its fist at you.</summary>
    LeftArm,

    /// <summary>The other arm.</summary>
    RightArm,

    /// <summary>The torso: a heavy gunship with missiles and an eye laser - and the head.</summary>
    Torso,
}

/// <summary>What the combiner fight is doing.</summary>
public enum CombinerState
{
    /// <summary>The parts fighting one wave at a time: legs, then arms, then the torso.</summary>
    Parts,

    /// <summary>The beaten parts flying together and locking into one giant robot.</summary>
    Merging,

    /// <summary>The giant robot: its four joints are its weak points.</summary>
    Giant,
}

/// <summary>
/// The Combiner, Lunar's boss: five war machines that fight you in waves - first the two legs, then the two arms, then
/// the torso. Each one you beat is knocked out, not destroyed: it drifts back, dark, and waits. When all five are down
/// they fly together and lock into one giant robot. Its shoulder and hip joints are its weak points, opening in pairs
/// after each round of its attacks.
/// </summary>
public sealed class Combiner : BossEnemy
{
    /// <summary>The id levels use to ask for this boss.</summary>
    public const string Id = "combiner";

    /// <summary>Hits a leg or arm takes, the torso, and each joint of the giant.</summary>
    public const int LimbHealth = 14, TorsoHealth = 24, JointHealth = 16;

    /// <summary>Total hits for the whole fight.</summary>
    public const int TotalHealth = (LimbHealth * 4) + TorsoHealth + (JointHealth * 4);

    /// <summary>How far ahead the giant stands.</summary>
    public const float StationDistance = 90f;

    /// <summary>Seconds the parts take to lock together.</summary>
    public const float MergeSeconds = 3.5f;

    private const float ArrivalDistance = 200f;

    private static readonly CombinerLook[][] Waves = [[CombinerLook.LeftLeg, CombinerLook.RightLeg], [CombinerLook.LeftArm, CombinerLook.RightArm], [CombinerLook.Torso]];

    /// <summary>Where each part locks onto the giant (rail-space offsets from its centre).</summary>
    private static readonly Vector3[] Slots = [new(-3f, -9f, 0f), new(3f, -9f, 0f), new(-8f, 3f, 0f), new(8f, 3f, 0f), new(0f, 3f, 0f)];

    private static readonly Vector3[] JointMounts = [new(-6f, 6f, -2.5f), new(6f, 6f, -2.5f), new(-3f, -3.5f, -2.5f), new(3f, -3.5f, -2.5f)];

    private readonly List<CombinerPart> _parts = [];
    private readonly List<CombinerPart> _shells = [];
    private readonly WeakPoint?[] _joints = new WeakPoint?[4];
    private readonly Random _random = new(31);
    private int _wave = -1;
    private float _stateTime;
    private float _timer;
    private int _attacks;
    private int _jointPair;
    private readonly int _startStage;

    /// <summary>Creates the fight ahead of <paramref name="playerPosition"/>; <paramref name="stage"/> 1 starts at the giant.</summary>
    public Combiner(Vector3 playerPosition, int stage = 0)
        : base(EnemyKind.Combiner, playerPosition + new Vector3(0f, 2f, ArrivalDistance), health: 1, radius: 10f)
    {
        _startStage = stage;
    }

    /// <summary>What the fight's doing now.</summary>
    public CombinerState State { get; private set; } = CombinerState.Parts;

    /// <summary>Parts still fighting in the current wave.</summary>
    public IReadOnlyList<CombinerPart> ActiveParts => _parts;

    /// <summary>The giant's joints (null until it forms).</summary>
    public IReadOnlyList<WeakPoint?> Joints => _joints;

    /// <summary>Which wave of parts is fighting (0 legs, 1 arms, 2 torso).</summary>
    public int WaveIndex => _wave;

    /// <inheritdoc />
    public override int Stage => State == CombinerState.Parts ? 0 : 1;

    /// <inheritdoc />
    public override string DisplayName => State == CombinerState.Giant ? "COMBINER" : "LUNAR CORPS";

    /// <inheritdoc />
    public override float HealthFraction
    {
        get
        {
            float parts = State == CombinerState.Parts
                ? PartsHealthLeft()
                : 0f;
            float joints = State == CombinerState.Parts ? JointHealth * 4 : _joints.Sum(j => j is { IsActive: true } ? j.Health : (j is null ? JointHealth : 0));
            return (parts + joints) / TotalHealth;
        }
    }

    /// <inheritdoc />
    public override bool IsVulnerableNow => State == CombinerState.Parts ? _parts.Count > 0 : _joints.Any(j => j is { IsActive: true, IsOpen: true });

    /// <inheritdoc />
    public override string? Objective => State switch
    {
        CombinerState.Parts => _wave switch { 0 => "LEGS", 1 => "ARMS", _ => "TORSO" },
        CombinerState.Giant => $"JOINTS {_joints.Count(j => j is { IsActive: true })}",
        _ => null,
    };

    /// <inheritdoc />
    public override bool IsVisible => State == CombinerState.Giant || (State == CombinerState.Merging && _stateTime > MergeSeconds * 0.85f);

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override bool StopsShots => IsVisible;

    /// <inheritdoc />
    public override bool TouchesPlayer(Vector3 player, float radius) => State == CombinerState.Giant && base.TouchesPlayer(player, radius);

    /// <inheritdoc />
    public override float ExplosionSize => 12f;

    /// <inheritdoc />
    public override float ContactDamage => 25f;

    /// <inheritdoc />
    public override Vector4? Light => IsVisible ? new Vector4(1f, 0.85f, 0.3f, 16f) : null;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        _stateTime += deltaSeconds;
        float ahead = context.AheadOfPlayer(Position);
        float closing = Math.Clamp((ahead - StationDistance) * 0.8f, -20f, 70f);
        float targetX = State == CombinerState.Giant ? (context.PlayerPosition.X * 0.25f) + (4f * MathF.Sin(Age * 0.3f)) : 0f;
        float targetY = 3f + (State == CombinerState.Giant ? 0.8f * MathF.Sin(Age * 1.8f) : 0f);
        Velocity = new Vector3((targetX - Position.X) * 0.7f, (targetY - Position.Y) * 1.5f, context.PlayerSpeed - closing);

        switch (State)
        {
            case CombinerState.Parts:
                if (_startStage >= 1)
                {
                    StartMerge(context, instant: true);
                    break;
                }

                UpdateParts(context);
                break;

            case CombinerState.Merging:
                UpdateMerge(context);
                break;

            case CombinerState.Giant:
                UpdateGiant(deltaSeconds, context);
                break;
        }
    }

    /// <inheritdoc />
    public override void OnDestroyed(EnemyContext context)
    {
        context.Play(Sfx.BossExplosion);
        for (int i = 0; i < 7; i++)
        {
            float angle = i * MathF.Tau / 7f;
            var drift = new Vector3(MathF.Cos(angle) * 8f, (MathF.Sin(angle) * 6f) + 3f, context.PlayerSpeed * 0.8f);
            context.Spawn(new Wreckage(EnemyKind.Combiner, Position + (drift * 0.3f), drift, 0, new Vector3(0.22f),
                sinkRate: 8f, lifetime: 2.4f + (i * 0.2f), spin: new Vector3(1.1f, 0.8f, 1.6f) * (i % 2 == 0 ? 1f : -1f)));
        }
    }

    private float PartsHealthLeft()
    {
        float left = 0f;
        for (int w = Math.Max(0, _wave); w < Waves.Length; w++)
        {
            foreach (CombinerLook look in Waves[w])
            {
                int full = look == CombinerLook.Torso ? TorsoHealth : LimbHealth;
                CombinerPart? live = _parts.FirstOrDefault(p => p.Look == look);
                left += w == _wave ? (live is { IsActive: true } ? live.Health : 0) : full;
            }
        }

        return _wave < 0 ? (LimbHealth * 4) + TorsoHealth : left;
    }

    private void UpdateParts(EnemyContext context)
    {
        foreach (CombinerPart part in _parts.Where(p => !p.IsActive).ToList())
        {
            // Knocked out: it comes back as a dark shell that drifts back and waits.
            _parts.Remove(part);
            var shell = new CombinerPart(part.Look, part.Position, shell: true) { Holding = Position + (Slots[(int)part.Look] * 1.6f) + new Vector3(0f, 6f, 40f) };
            _shells.Add(shell);
            context.Spawn(shell);
            context.Play(Sfx.Phase, 0.8f, 0.6f);
        }

        foreach (CombinerPart shell in _shells)
        {
            shell.Holding = Position + (Slots[(int)shell.Look] * 1.6f) + new Vector3(0f, 6f, 40f);
        }

        if (_parts.Count > 0)
        {
            return;
        }

        if (_wave + 1 >= Waves.Length)
        {
            StartMerge(context, instant: false);
            return;
        }

        if (_wave >= 0 && _stateTime < 1.5f)
        {
            return;
        }

        _wave++;
        _stateTime = 0f;
        foreach (CombinerLook look in Waves[_wave])
        {
            float side = look is CombinerLook.LeftLeg or CombinerLook.LeftArm ? -1f : look == CombinerLook.Torso ? 0f : 1f;
            var part = new CombinerPart(look, context.PlayerPosition + new Vector3(side * 9f, 14f, 160f), shell: false);
            _parts.Add(part);
            context.Spawn(part);
        }

        Callout(_wave switch
        {
            0 => "WARNING  LEG UNITS",
            1 => "WARNING  ARM UNITS",
            _ => "WARNING  COMMAND TORSO",
        }, 1);
    }

    private void StartMerge(EnemyContext context, bool instant)
    {
        State = CombinerState.Merging;
        _stateTime = instant ? MergeSeconds : 0f;
        foreach (CombinerPart shell in _shells)
        {
            shell.MergeInto(this, Slots[(int)shell.Look], MergeSeconds);
        }

        Callout("WARNING  THEY'RE COMBINING!", 3);
        context.Play(Sfx.BossWarning, 1f, 0.8f);
    }

    private void UpdateMerge(EnemyContext context)
    {
        if (_stateTime < MergeSeconds)
        {
            return;
        }

        foreach (CombinerPart shell in _shells)
        {
            shell.Leave();
        }

        _shells.Clear();
        State = CombinerState.Giant;
        _stateTime = 0f;
        _timer = 1.5f;
        for (int i = 0; i < _joints.Length; i++)
        {
            var joint = new WeakPoint(EnemyKind.CombinerJoint, JointHealth, radius: 2.2f, look: 0, explosionSize: 4f) { FollowsAttitude = false };
            joint.AttachTo(this, JointMounts[i]);
            _joints[i] = joint;
            context.Spawn(joint);
        }

        context.Play(Sfx.Stomp, 1f, 0.5f);
        context.Effects.Explode(Position, Velocity, 8f);
        Callout("JOINTS ARE THE WEAK POINTS!");
    }

    /// <summary>Rocket fists, the eye laser and a stamp; then a pair of joints opens. Repeat.</summary>
    private void UpdateGiant(float deltaSeconds, EnemyContext context)
    {
        if (_joints.All(j => j is not { IsActive: true }))
        {
            Destroy(_joints.FirstOrDefault(j => j is not null)?.LastHitByPlayer ?? true);
            return;
        }

        Frame = _joints.Any(j => j is { IsOpen: true }) ? 1 : 0;
        if (_joints.Any(j => j is { IsActive: true, IsOpen: true }))
        {
            return;
        }

        _timer -= deltaSeconds;
        if (_timer > 0f)
        {
            return;
        }

        var player = new Vector2(context.PlayerPosition.X, context.PlayerPosition.Y);
        switch (_attacks % 4)
        {
            case 0:
                for (int i = 0; i < 2; i++)
                {
                    float side = i == 0 ? -1f : 1f;
                    var target = player + new Vector2(side * 2f, 0f);
                    context.Spawn(new ThrownFist(EnemyKind.CombinerPart, this, new Vector3(side * 9f, 1f, -3f), target, outSeconds: 1.1f + (i * 0.4f),
                        frame: CombinerPart.FistFrame));
                    context.Spawn(Telegraph.Disc(target, 2.6f, 1.1f + (i * 0.4f), strikeSeconds: 0.2f, damage: 0f, lead: 45f));
                }

                context.Play(Sfx.MissileLaunch, 1f, 0.5f);
                _timer = 3f;
                break;

            case 1:
            {
                float angle = ((_random.NextSingle() * 120f) - 60f) * MathF.PI / 180f;
                context.Spawn(Telegraph.Line(player, angle, 1.4f, 1.4f, 0.5f, damage: 24f, lead: 50f).As(TelegraphStyle.Beam));
                context.Play(Sfx.ChargeUp, 1f, 0.8f);
                _timer = 2.4f;
                break;
            }

            case 2:
                // A stamp that sends two rings of plasma out.
                context.Play(Sfx.Stomp, 1f, 0.6f);
                context.FirePlasmaRing(Position + new Vector3(0f, 4f, -4f), 12, 7f, 24f, phase: Age);
                context.FirePlasmaRing(Position + new Vector3(0f, -2f, -4f), 10, 4f, 20f, phase: Age + 0.5f);
                _timer = 2.4f;
                break;

            default:
            {
                // A pair of joints opens: shoulders, then hips (whatever's left).
                List<WeakPoint> live = [.. _joints.Where(j => j is { IsActive: true }).Cast<WeakPoint>()];
                _jointPair++;
                IEnumerable<WeakPoint> pair = live.Count <= 2 ? live : live.Skip((_jointPair % 2) * 2).Take(2);
                if (!pair.Any())
                {
                    pair = live.Take(2);
                }

                foreach (WeakPoint joint in pair)
                {
                    joint.Open(4.5f);
                }

                context.Play(Sfx.HatchOpen, 1f, 0.7f);
                Callout("JOINTS OPEN - FIRE!");
                _timer = 0.8f;
                break;
            }
        }

        _attacks++;
    }
}

/// <summary>
/// One of the Combiner's five machines, fighting on its own until it's knocked out; or, as a shell, a knocked-out one
/// drifting dark in the background, waiting to lock into the giant.
/// </summary>
public sealed class CombinerPart : Enemy
{
    /// <summary>Looks; mesh frames are each look lit (0–4), then dark (5–9), then the rocket fist (10).</summary>
    public const int Looks = 5;

    /// <summary>The mesh frame of a thrown rocket fist.</summary>
    public const int FistFrame = Looks * 2;

    private readonly bool _shell;
    private Combiner? _mergeInto;
    private Vector3 _mergeFrom;
    private Vector3 _slot;
    private float _mergeSeconds;
    private float _mergeStart;
    private float _timer = 1.5f;
    private int _shots;

    /// <summary>Creates a part (or, with <paramref name="shell"/>, a knocked-out shell) at <paramref name="position"/>.</summary>
    public CombinerPart(CombinerLook look, Vector3 position, bool shell)
        : base(EnemyKind.CombinerPart, position, health: shell ? 999 : look == CombinerLook.Torso ? Combiner.TorsoHealth : Combiner.LimbHealth,
            radius: look == CombinerLook.Torso ? 3.6f : 2.8f)
    {
        Look = look;
        _shell = shell;
        Frame = (int)look + (shell ? Looks : 0);
    }

    /// <summary>Which machine it is.</summary>
    public CombinerLook Look { get; }

    /// <summary>True for a knocked-out shell.</summary>
    public bool IsShell => _shell;

    /// <summary>Where a shell waits.</summary>
    public Vector3 Holding { get; set; }

    /// <inheritdoc />
    public override bool IsShielded => _shell;

    /// <inheritdoc />
    public override bool StopsShots => !_shell;

    /// <inheritdoc />
    public override bool CountsAsHit => !_shell;

    /// <inheritdoc />
    public override bool IsTough => true;

    /// <inheritdoc />
    public override float DespawnDistance => 400f;

    /// <inheritdoc />
    public override bool TouchesPlayer(Vector3 player, float radius) => !_shell && base.TouchesPlayer(player, radius);

    /// <inheritdoc />
    public override float ExplosionSize => 4f;

    /// <inheritdoc />
    public override Vector4? Light => _shell ? null : new Vector4(1f, 0.85f, 0.3f, 8f);

    /// <summary>Flies the shell onto <paramref name="giant"/> at <paramref name="slot"/> over <paramref name="seconds"/>.</summary>
    public void MergeInto(Combiner giant, Vector3 slot, float seconds)
    {
        _mergeInto = giant;
        _mergeFrom = Position;
        _slot = slot;
        _mergeSeconds = seconds;
        _mergeStart = Age;
    }

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        if (_shell)
        {
            Frame = (int)Look + Looks;
            Roll = Approach(Roll, 0f, 1f, deltaSeconds);
            if (_mergeInto is { } giant)
            {
                float t = Math.Clamp((Age - _mergeStart) / _mergeSeconds, 0f, 1f);
                Vector3 at = Vector3.Lerp(_mergeFrom, giant.Position + _slot, t * t * (3f - (2f * t)));
                Velocity = (at - Position) / MathF.Max(deltaSeconds, 1e-4f);
                Position = at - (Velocity * deltaSeconds);
                _mergeFrom += new Vector3(0f, 0f, giant.Velocity.Z * deltaSeconds);
                return;
            }

            Vector3 to = Holding - Position;
            Velocity = new Vector3(to.X * 1.2f, to.Y * 1.2f, context.PlayerSpeed + (to.Z * 0.8f));
            return;
        }

        Frame = (int)Look;
        float ahead = context.AheadOfPlayer(Position);
        float t2 = Age;
        _timer -= deltaSeconds;
        UpdateEvasion(deltaSeconds, context, strength: 6f, cooldown: 2.5f, minAhead: 25f);
        switch (Look)
        {
            case CombinerLook.LeftLeg or CombinerLook.RightLeg:
            {
                // Hop about low down; stamp shock waves along the bottom.
                float side = Look == CombinerLook.LeftLeg ? -1f : 1f;
                float hop = MathF.Abs(MathF.Sin(t2 * 2.2f)) * 5f;
                var target = new Vector2((side * 6f) + (3f * MathF.Sin(t2 * 0.7f)), -3.5f + hop);
                Steer(target, ahead, 55f, context);
                if (_timer <= 0f)
                {
                    _timer = 3.4f;
                    if ((_shots++ & 1) == 0)
                    {
                        context.FirePlasmaRing(Position + new Vector3(0f, -1f, -2f), 8, 5f, 20f, phase: Age);
                        context.Play(Sfx.Stomp, 0.8f, 0.9f);
                    }
                    else
                    {
                        context.FirePlasmaAtPlayer(Position + new Vector3(0f, 1f, -2f), speedScale: 0.8f);
                    }
                }

                break;
            }

            case CombinerLook.LeftArm or CombinerLook.RightArm:
            {
                float side = Look == CombinerLook.LeftArm ? -1f : 1f;
                var target = new Vector2((side * 7f) + (2f * MathF.Sin(t2 * 0.9f)), 3f + (2f * MathF.Cos(t2 * 1.1f)));
                Steer(target, ahead, 50f, context);
                if (_timer <= 0f)
                {
                    _timer = 2.8f;
                    var aim = new Vector2(context.PlayerPosition.X, context.PlayerPosition.Y);
                    if ((_shots++ % 3) == 2)
                    {
                        context.Spawn(new ThrownFist(EnemyKind.CombinerPart, this, new Vector3(0f, 0f, -2f), aim, outSeconds: 1f, frame: FistFrame));
                        context.Spawn(Telegraph.Disc(aim, 2.4f, 1f, strikeSeconds: 0.2f, damage: 0f, lead: 40f));
                        context.Play(Sfx.MissileLaunch, 0.8f, 0.6f);
                    }
                    else
                    {
                        context.FireAtPlayer(Position + new Vector3(0f, 0f, -2f), speedScale: 1f, lead: 0.3f);
                    }
                }

                break;
            }

            default:
            {
                var target = new Vector2(3f * MathF.Sin(t2 * 0.5f), 3f);
                Steer(target, ahead, 65f, context);
                if (_timer <= 0f)
                {
                    _timer = 2.6f;
                    if ((_shots++ & 1) == 0)
                    {
                        for (int i = 0; i < 2; i++)
                        {
                            Vector3 relative = Vector3.Normalize(new Vector3((i * 2 - 1) * 0.8f, 0.8f, -1f)) * context.Tuning.MissileSpeed;
                            context.Spawn(new Missile(Position + new Vector3(0f, 2f, -1f), relative, context.Tuning));
                        }

                        context.Play(Sfx.MissileLaunch);
                    }
                    else
                    {
                        float angle = ((Age * 47f) % 120f - 60f) * MathF.PI / 180f;
                        context.Spawn(Telegraph.Line(new Vector2(context.PlayerPosition.X, context.PlayerPosition.Y), angle, 1.2f, 1.3f, 0.4f, damage: 20f, lead: 40f).As(TelegraphStyle.Beam));
                        context.Play(Sfx.ChargeUp, 0.8f, 1f);
                    }
                }

                break;
            }
        }
    }

    private void Steer(Vector2 target, float ahead, float station, EnemyContext context)
    {
        float closing = Math.Clamp((ahead - station) * 1.1f, -20f, 60f);
        Velocity = new Vector3(
            Math.Clamp(((target.X - Position.X) * 1.6f) + EvadeVelocity.X, -14f, 14f),
            Math.Clamp(((target.Y - Position.Y) * 2f) + EvadeVelocity.Y, -14f, 14f),
            context.PlayerSpeed - closing);
        Roll = -Math.Clamp(Velocity.X / 14f, -1f, 1f) * 0.4f;
    }
}
