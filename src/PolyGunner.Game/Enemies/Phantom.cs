using System.Numerics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Data;

namespace PolyGunner.Game.Enemies;

/// <summary>What the Phantom is doing.</summary>
public enum PhantomState
{
    /// <summary>Gliding in, the dark coming with it.</summary>
    Arriving,

    /// <summary>Cloaked in the dark, firing from wherever it is; your shots light it up.</summary>
    Stalk,

    /// <summary>Tearing black holes open in your path.</summary>
    Rift,

    /// <summary>Charging the nova laser at the centre of the screen; the core glows open while it charges.</summary>
    Nova,
}

/// <summary>
/// The Phantom, Dark Space's boss: a cloaked wraith of a ship that drags the dark in with it. It's invisible except
/// where your shots light it up. It fires from the dark, tears black holes open in your path, and charges a nova laser
/// at the centre of the screen - its core opens and glows while it charges, so that's the moment to hit it. The core
/// moves to a different spot on its hull for each quarter of its strength.
/// </summary>
public sealed class Phantom : BossEnemy
{
    /// <summary>The id levels use to ask for this boss.</summary>
    public const string Id = "phantom";

    /// <summary>Hits the core takes (a quarter per phase).</summary>
    public const int CoreHealth = 64;

    /// <summary>How far ahead it stalks.</summary>
    public const float StationDistance = 70f;

    /// <summary>How near (box distance) a shot has to pass to light it up.</summary>
    public const float RevealRange = 9f;

    private const float ArrivalDistance = 240f;

    private static readonly FogZone Dark = new() { Colour = "#000000", Visibility = 110f, Darken = 0.7f };

    private static readonly Vector3[] CoreSpots = [new(0f, 3f, -3f), new(-4.5f, 0f, -3f), new(4.5f, 0f, -3f), new(0f, -3f, -3f)];

    private WeakPoint? _core;
    private bool _built;
    private float _stateTime;
    private int _count;
    private float _timer;
    private float _reveal;
    private float _novaGlow;
    private readonly List<BlackHole> _holes = [];
    private Vector2 _novaAt;
    private int _phase;
    private Vector2 _drift;
    private readonly Random _random = new(13);

    /// <summary>Creates the Phantom well ahead of <paramref name="playerPosition"/>.</summary>
    public Phantom(Vector3 playerPosition)
        : base(EnemyKind.Phantom, playerPosition + new Vector3(0f, 2f, ArrivalDistance), health: 1, radius: 6f)
    {
    }

    /// <summary>What it's doing now.</summary>
    public PhantomState State { get; private set; } = PhantomState.Arriving;

    /// <summary>Which quarter of its strength it's on (0–3).</summary>
    public int PhaseIndex => _phase;

    /// <summary>0..1: how lit up it is (by your shots, or its own charging core).</summary>
    public float Revealed => _reveal;

    /// <summary>Its core (null until built).</summary>
    public WeakPoint? Core => _core;

    /// <inheritdoc />
    public override string DisplayName => "THE PHANTOM";

    /// <inheritdoc />
    public override float HealthFraction => _core is null ? 1f : _core.IsActive ? _core.Health / (float)CoreHealth : 0f;

    /// <inheritdoc />
    public override bool IsVulnerableNow => _core is { IsOpen: true };

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override bool IsVisible => _reveal > 0.05f || State == PhantomState.Arriving;

    /// <inheritdoc />
    public override float ExplosionSize => 9f;

    /// <inheritdoc />
    public override float ContactDamage => 25f;

    /// <inheritdoc />
    public override FogZone? FogOverride => Dark;

    /// <inheritdoc />
    public override float FogOverrideWeight => 1f - (0.6f * _novaGlow);

    /// <inheritdoc />
    public override float ScreenFlash => _novaGlow * 0.3f;

    /// <summary>0..1: the nova's glow, flaring as it fires and fading after.</summary>
    public float NovaGlow => _novaGlow;

    /// <inheritdoc />
    public override Vector4? Light => _novaGlow > 0.05f ? new Vector4(0.85f, 0.7f, 1f, 80f * _novaGlow)
        : _reveal > 0.05f ? new Vector4(0.6f, 0.4f, 1f, 12f * _reveal) : null;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        if (!_built)
        {
            _built = true;
            _core = new WeakPoint(EnemyKind.PhantomCore, CoreHealth, radius: 2.4f, look: 0, explosionSize: 5f) { ShowsShut = false };
            _core.AttachTo(this, CoreSpots[0]);
            context.Spawn(_core);
        }

        if (_core is { IsActive: false } core)
        {
            Destroy(core.LastHitByPlayer);
            return;
        }

        _stateTime += deltaSeconds;
        _novaGlow = MathF.Max(0f, _novaGlow - (deltaSeconds * 0.9f));
        float ahead = context.AheadOfPlayer(Position);

        // Shots passing near it light it up for a moment.
        _reveal = MathF.Max(0f, _reveal - (deltaSeconds * 2f));
        foreach (Vector3 shot in context.PlayerShotPositions)
        {
            if (MathF.Abs(shot.Z - Position.Z) < 14f && Vector2.Distance(new Vector2(shot.X, shot.Y), new Vector2(Position.X, Position.Y)) < RevealRange)
            {
                _reveal = 1f;
                break;
            }
        }

        if (_core is { IsOpen: true })
        {
            _reveal = MathF.Max(_reveal, 0.8f);
        }

        Frame = _reveal > 0.5f ? 1 : 0;

        // A quarter of its strength gone: the core moves, and it gets nastier.
        int phase = _core is null ? 0 : Math.Min(3, (CoreHealth - _core.Health) / (CoreHealth / 4));
        if (phase > _phase)
        {
            _phase = phase;
            _core?.Close();
            if (_core is not null)
            {
                _core.Mount = CoreSpots[_phase];
            }

            Callout(_phase == 3 ? "WARNING  LAST LIGHT" : "WARNING  IT'S SHIFTING", 1);
            context.Play(Sfx.Phase, 1f, 0.6f);
            Begin(PhantomState.Stalk);
        }

        // It drifts about the dark ahead (and sits dead centre for the nova).
        if (_stateTime < 0.05f || (int)(Age * 0.5f) != (int)((Age - deltaSeconds) * 0.5f))
        {
            _drift = new Vector2((_random.NextSingle() - 0.5f) * 16f, (_random.NextSingle() * 8f) - 2f);
        }

        Vector2 target = State == PhantomState.Nova ? new Vector2(0f, 0.75f) : _drift;
        float closing = Math.Clamp((ahead - StationDistance) * 0.8f, -20f, 70f);
        Velocity = new Vector3((target.X - Position.X) * 1.2f, (target.Y - Position.Y) * 1.2f, context.PlayerSpeed - closing);
        Roll = -Math.Clamp(Velocity.X / 12f, -1f, 1f) * 0.3f;

        switch (State)
        {
            case PhantomState.Arriving:
                if (ahead < StationDistance + 30f)
                {
                    Callout("WARNING  THE PHANTOM", 2);
                    context.Play(Sfx.Phase, 1f, 0.4f);
                    Begin(PhantomState.Stalk);
                }

                break;

            case PhantomState.Stalk:
                _timer -= deltaSeconds;
                if (_timer <= 0f)
                {
                    _timer = 1.4f - (_phase * 0.15f);
                    for (int i = -1; i <= 1; i++)
                    {
                        context.FirePlasmaAtPlayer(Position + new Vector3(0f, 0f, -2f), speedScale: 0.8f, spreadX: i * 2.2f, playSound: i == 0);
                    }
                }

                if (_stateTime > 5f)
                {
                    Begin(PhantomState.Rift);
                }

                break;

            case PhantomState.Rift:
                if (_count < 1 + (_phase / 2))
                {
                    _count++;
                    // Dropped from its hull, the hole drifts at you: get clear of its pull before it arrives.
                    float side = (_random.Next(2) * 2) - 1;
                    var at = Position + new Vector3(side * 3f, -1f, -4f);
                    var hole = new BlackHole(at, keepsPace: true, lifetime: 12f) { Seeks = true };
                    _holes.Add(hole);
                    context.Spawn(hole);
                    context.Play(Sfx.Phase, 1f, 0.3f);
                    Callout("WARNING  BLACK HOLE", 1);
                }

                // The nova waits until every hole has gone past: the two never overlap.
                _holes.RemoveAll(h => !h.IsActive);
                if (_stateTime > 3f && _holes.Count == 0)
                {
                    Begin(PhantomState.Nova);
                }

                break;

            case PhantomState.Nova:
            {
                // Like a warp beam: it fixes on where you are (a ring marks it), its core opening just before it fires;
                // the nova lances down through the ring, lighting up the dark, and the core stays open a moment after.
                const float charge = 2.4f, opensBefore = 1.3f, fires = 1f, staysOpen = 1.6f, radius = 3.6f;
                if (_count == 0)
                {
                    _count = 1;
                    _novaAt = new Vector2(context.PlayerPosition.X, context.PlayerPosition.Y);
                    context.Spawn(Telegraph.Disc(_novaAt, radius, charge, strikeSeconds: fires, damage: 34f, lead: 55f).As(TelegraphStyle.Beam));
                    context.Play(Sfx.ChargeUp, 1f, 0.5f);
                    Callout("WARNING  NOVA LASER", 2);
                }

                if (_count == 1 && _stateTime > charge - opensBefore)
                {
                    _count = 2;
                    _core?.Open(opensBefore + fires + staysOpen);
                    Callout("CORE OPEN - FIRE!");
                }

                if (_count == 2 && _stateTime > charge)
                {
                    _count = 3;
                    _novaGlow = 1f;
                    context.Play(Sfx.BeamFire, 1f, 0.5f);
                    var from = new Vector3(_novaAt, -10f);
                    var beam = new FlyingProp(PropLook.Beam, from, from, fires, scale: new Vector3(radius * 0.35f, radius * 0.35f, ahead + 4f));
                    (float yaw, float pitch) = FlyingProp.AimAlong(new Vector3(Position.X - _novaAt.X, Position.Y - _novaAt.Y, ahead + 10f));
                    beam.SetAttitude(yaw, pitch, 0f);
                    context.Spawn(beam);
                }

                if (_stateTime > charge + fires + staysOpen + 0.4f)
                {
                    Begin(PhantomState.Stalk);
                }

                break;
            }
        }
    }

    /// <inheritdoc />
    public override void OnDestroyed(EnemyContext context)
    {
        context.Play(Sfx.BossExplosion);
        for (int i = 0; i < 6; i++)
        {
            float angle = i * MathF.Tau / 6f;
            var drift = new Vector3(MathF.Cos(angle) * 7f, MathF.Sin(angle) * 7f, context.PlayerSpeed * 0.8f);
            context.Spawn(new Wreckage(EnemyKind.Phantom, Position + (drift * 0.3f), drift, 1, new Vector3(0.25f),
                sinkRate: 2f, lifetime: 2.2f + (i * 0.2f), spin: new Vector3(1.4f, 0.9f, 1.5f) * (i % 2 == 0 ? 1f : -1f)));
        }
    }

    private void Begin(PhantomState state)
    {
        State = state;
        _stateTime = 0f;
        _count = 0;
        _timer = 0.6f;
    }
}
