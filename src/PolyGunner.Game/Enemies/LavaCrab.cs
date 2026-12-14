using System.Numerics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;

namespace PolyGunner.Game.Enemies;

/// <summary>What the lava crab is doing.</summary>
public enum CrabState
{
    /// <summary>Wading in through the lava.</summary>
    Arriving,

    /// <summary>Flinging burning rocks from one claw; the other claw is raised, and open.</summary>
    Lash,

    /// <summary>Spouting globs of lava at you; with its claws gone, its head is open after.</summary>
    Spout,

    /// <summary>Sending waves of lava rolling down each half of the screen.</summary>
    Waves,
}

/// <summary>
/// The lava crab, Ignus's boss: a vast armoured crab half sunk in the lava ahead. It flings burning rocks with one claw
/// at where you are while the other claw is raised - and open to fire. With one claw left, that claw is open for a while
/// after it throws. With both gone its head comes up out of the lava, open after each spout. All the while it spouts
/// lava at you and sends low waves of it rolling at you (go over them).
/// </summary>
public sealed class LavaCrab : BossEnemy
{
    /// <summary>The id levels use to ask for this boss.</summary>
    public const string Id = "lava-crab";

    /// <summary>Hits each claw and the head take.</summary>
    public const int ClawHealth = 24, HeadHealth = 40;

    /// <summary>How far ahead it wades.</summary>
    public const float StationDistance = 72f;

    private const float ArrivalDistance = 260f;

    private readonly WeakPoint?[] _claws = new WeakPoint?[2];
    private WeakPoint? _head;
    private bool _built;
    private float _stateTime;
    private int _count;
    private int _lashing;
    private float _timer;

    /// <summary>Creates the crab well ahead of <paramref name="playerPosition"/>.</summary>
    public LavaCrab(Vector3 playerPosition)
        : base(EnemyKind.LavaCrab, playerPosition + new Vector3(0f, -4f, ArrivalDistance), health: 1, radius: 8f)
    {
    }

    /// <summary>What it's doing now.</summary>
    public CrabState State { get; private set; } = CrabState.Arriving;

    /// <summary>Claws still on.</summary>
    public int ClawsLeft => _claws.Count(c => c is { IsActive: true });

    /// <summary>Its claws (index 0 is on the player's left) and head (null until built).</summary>
    public IReadOnlyList<WeakPoint?> Claws => _claws;

    /// <summary>Its head (null until built).</summary>
    public WeakPoint? Head => _head;

    /// <inheritdoc />
    public override string DisplayName => "MAGMA CRAB";

    /// <inheritdoc />
    public override float HealthFraction => !_built ? 1f
        : (_claws.Sum(c => c is { IsActive: true } ? c.Health : 0) + (_head is { IsActive: true } ? _head.Health : 0)) / (float)((ClawHealth * 2) + HeadHealth);

    /// <inheritdoc />
    public override bool IsVulnerableNow => _claws.Any(c => c is { IsActive: true, IsOpen: true }) || _head is { IsOpen: true };

    /// <inheritdoc />
    public override string? Objective => !_built ? null : ClawsLeft > 0 ? $"CLAWS {ClawsLeft}" : "HEAD";

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override float ExplosionSize => 10f;

    /// <inheritdoc />
    public override float ContactDamage => 25f;

    /// <inheritdoc />
    public override Vector4? Light => new Vector4(1f, 0.45f, 0.1f, 18f);

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        if (!_built)
        {
            Build(context);
        }

        if (_head is { IsActive: false } head)
        {
            Destroy(head.LastHitByPlayer);
            return;
        }

        _stateTime += deltaSeconds;
        float ahead = context.AheadOfPlayer(Position);
        float ground = context.GroundY(Position.Z, spaceFloor: -12f);
        float closing = Math.Clamp((ahead - StationDistance) * 0.8f, -20f, 70f);
        float targetX = (context.PlayerPosition.X * 0.25f) + (3f * MathF.Sin(Age * 0.3f));

        // Half sunk: the shell's top stands a little above the lava; the head rises once the claws are gone.
        float targetY = ground + (ClawsLeft == 0 ? 5f : 3f) + (0.4f * MathF.Sin(Age * 1.3f));
        Velocity = new Vector3((targetX - Position.X) * 0.6f, (targetY - Position.Y) * 1.5f, context.PlayerSpeed - closing);
        Frame = ClawsLeft == 0 ? 1 : 0;
        if (_head is not null)
        {
            _head.Mount = new Vector3(0f, ClawsLeft == 0 ? 4.6f : 2.2f, -5f);
        }

        switch (State)
        {
            case CrabState.Arriving:
                if (ahead < StationDistance + 30f)
                {
                    Callout("WARNING  MAGMA CRAB", 2);
                    Begin(CrabState.Lash, context);
                }

                break;

            case CrabState.Lash:
                UpdateLash(deltaSeconds, context);
                break;

            case CrabState.Spout:
                UpdateSpout(deltaSeconds, context);
                break;

            case CrabState.Waves:
                UpdateWaves(deltaSeconds, context, ground);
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
            var drift = new Vector3(MathF.Cos(angle) * 7f, (MathF.Sin(angle) * 4f) + 5f, context.PlayerSpeed * 0.8f);
            context.Spawn(new Wreckage(EnemyKind.LavaCrab, Position + (drift * 0.3f), drift, 0, new Vector3(0.25f),
                sinkRate: 14f, lifetime: 2.2f + (i * 0.2f), spin: new Vector3(1.3f, 0.6f, 1.7f) * (i % 2 == 0 ? 1f : -1f)));
        }
    }

    private void Build(EnemyContext context)
    {
        _built = true;
        for (int i = 0; i < 2; i++)
        {
            // Claw 0 is on the player's left (rail -x), which is the mesh's +x side.
            // Shots meet the pincer at the end of the arm (where the glow is), not the shoulder it pivots on.
            float meshSide = i == 0 ? 1f : -1f;
            var claw = new WeakPoint(EnemyKind.CrabClaw, ClawHealth, radius: 3.8f, look: i, explosionSize: 4f)
            {
                FollowsAttitude = false,
                HitOffset = new Vector3(meshSide * 5.8f, 7.4f, -4f),
            };
            claw.AttachTo(this, new Vector3(i == 0 ? -9f : 9f, 2f, -5f));
            _claws[i] = claw;
            context.Spawn(claw);
        }

        _head = new WeakPoint(EnemyKind.CrabHead, HeadHealth, radius: 2.8f, look: 0, explosionSize: 5f);
        _head.AttachTo(this, new Vector3(0f, 2.2f, -5f));
        context.Spawn(_head);
    }

    private void Begin(CrabState state, EnemyContext context)
    {
        State = state;
        _stateTime = 0f;
        _count = 0;
        _timer = 0.5f;
        if (state == CrabState.Waves)
        {
            Callout("WARNING  LAVA WAVES", 1);
        }
    }

    /// <summary>
    /// Two claw throws. Each: the throwing claw rears and flings a burning rock at where you are (a ring marks where it
    /// lands; move out of it); the other claw, if any, is raised and open meanwhile. A lone claw is open for a good while
    /// after it throws.
    /// </summary>
    private void UpdateLash(float deltaSeconds, EnemyContext context)
    {
        const float warn = 1.4f, strike = 0.35f, after = 3.6f, blastRadius = 3.8f;
        foreach (WeakPoint? claw in _claws)
        {
            if (claw is { IsActive: true } && !claw.IsOpen)
            {
                claw.ExtraRoll = Approach(claw.ExtraRoll, 0f, 3f, deltaSeconds);
            }
        }

        if (ClawsLeft == 0)
        {
            Begin(CrabState.Spout, context);
            return;
        }

        _timer -= deltaSeconds;
        if (_timer <= 0f && _count < 2)
        {
            int pick = _claws[(_lashing + 1) % 2] is { IsActive: true } ? (_lashing + 1) % 2 : _lashing;
            if (_claws[pick] is not { IsActive: true })
            {
                pick = 1 - pick;
            }

            _lashing = pick;
            WeakPoint lasher = _claws[pick]!;
            WeakPoint? other = _claws[1 - pick];
            var target = new Vector2(context.PlayerPosition.X, context.PlayerPosition.Y);
            context.Spawn(Telegraph.Disc(target, blastRadius, warn, strike, damage: 24f, lead: 40f));
            Vector3 hand = lasher.Position - new Vector3(0f, 0f, context.PlayerPosition.Z);
            context.Spawn(new FlyingProp(PropLook.CometRock, hand, new Vector3(target, 0.5f), warn, scale: new Vector3(1.6f),
                spin: new Vector3(3f, 2f, 4f), arc: 8f, explodes: true));
            lasher.ExtraRoll = pick == 0 ? -0.9f : 0.9f;
            context.Play(Sfx.Slash, 1f, 0.5f);
            if (other is { IsActive: true })
            {
                other.Open(warn + strike + 2.4f);
                other.ExtraRoll = pick == 0 ? -0.5f : 0.5f;
                Callout("CLAW OPEN - FIRE!");
            }

            _timer = warn + strike + (other is { IsActive: true } ? 2.4f : after + 0.4f);
            _count++;
        }

        // A lone claw: open just after its lash lands.
        if (ClawsLeft == 1 && _claws[_lashing] is { IsActive: true } lone && !lone.IsOpen && _timer > 0f && _timer < after && _count > 0)
        {
            lone.Open(_timer);
        }

        if (_count >= 2 && _timer <= 0f)
        {
            Begin(CrabState.Spout, context);
        }
    }

    /// <summary>Three spouts of lava globs at you; with its claws gone the head opens after.</summary>
    private void UpdateSpout(float deltaSeconds, EnemyContext context)
    {
        _timer -= deltaSeconds;
        if (_timer <= 0f && _count < 3)
        {
            _timer = 1.2f;
            _count++;
            for (int i = 0; i < 5; i++)
            {
                context.FireLavaAtPlayer(Position + new Vector3(0f, 4f, -4f), flightSeconds: 1.2f + (i * 0.08f),
                    spread: new Vector2((i - 2) * 2.4f, (i % 2) * 2f), playSound: i == 0);
            }

            context.Play(Sfx.LavaEruption, 0.9f, 0.8f);
        }

        if (_count >= 3 && _timer <= 0f)
        {
            if (ClawsLeft == 0 && _head is { IsOpen: false } && _stateTime < 12f)
            {
                _head.Open(6.5f);
                Callout("HEAD EXPOSED - FIRE!");
                _timer = 6.5f;
                _count = 4;
                return;
            }

            if (_head is not { IsOpen: true })
            {
                Begin(CrabState.Waves, context);
            }
        }
    }

    /// <summary>A wave down one half, then the other (and, late in the fight, one more).</summary>
    private void UpdateWaves(float deltaSeconds, EnemyContext context, float ground)
    {
        int waves = HealthFraction < 0.5f ? 3 : 2;
        _timer -= deltaSeconds;
        if (_timer <= 0f && _count < waves)
        {
            int side = (_count & 1) == 0 ? (context.PlayerPosition.X < 0f ? -1 : 1) : (context.PlayerPosition.X < 0f ? -1 : 1);
            context.Spawn(new LavaWave(new Vector3(0f, ground, Position.Z - 6f), side));
            _timer = 2.4f;
            _count++;
        }

        if (_count >= waves && _timer <= 0f)
        {
            Begin(ClawsLeft > 0 ? CrabState.Lash : CrabState.Spout, context);
        }
    }
}
