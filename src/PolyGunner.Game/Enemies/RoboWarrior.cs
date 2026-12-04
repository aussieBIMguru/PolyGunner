using System.Numerics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;

namespace PolyGunner.Game.Enemies;

/// <summary>What the Robo Warrior is doing.</summary>
public enum WarriorState
{
    /// <summary>Striding in from ahead.</summary>
    Arriving,

    /// <summary>Swinging its katana: each swing sends a slash wave down the path at the blade's angle.</summary>
    Katana,

    /// <summary>Launching missiles while its visor glows: the visor can be hurt.</summary>
    Missiles,
}

/// <summary>
/// The Robo Warrior, the finale's boss: a towering angular samurai mech wading through the sea ahead. It opens with
/// four katana swings, each sending a line of energy at the player at the angle of the blade. Then it launches
/// missiles, more each salvo, while its eye visor glows: the visor is its weak point. Every quarter of its health
/// knocked off, it goes back to four katana swings, then back to missiles; in its third and fourth missile phases it
/// also throws plasma rings. Destroy the visor and it falls.
/// </summary>
public sealed class RoboWarrior : BossEnemy
{
    /// <summary>The id levels use to ask for this boss.</summary>
    public const string Id = "robo-warrior";

    /// <summary>How far ahead it stands.</summary>
    public const float StationDistance = 75f;

    /// <summary>Hits on the visor to bring it down (four quarters).</summary>
    public const int VisorHealth = 48;

    /// <summary>Swings in each katana phase.</summary>
    public const int SwingsPerPhase = 4;

    /// <summary>Pose frames: guard, raised, follow-through.</summary>
    public const int PoseFrames = 3;

    private const float ArrivalDistance = 260f;
    private const float WindUpSeconds = 0.75f;
    private const float RecoverSeconds = 0.65f;
    private const float SalvoInterval = 3.4f;
    private const float RingInterval = 4.2f;
    private const float CentreAboveGround = 14f;

    /// <summary>Slash angles (degrees from horizontal) it works through, so swings vary.</summary>
    private static readonly float[] SlashAngles = [35f, -35f, 0f, 90f, 60f, -60f, -20f, 20f];

    private WarriorVisor? _visor;
    private bool _built;
    private float _stateTime;
    private int _swingsLeft;
    private int _swingIndex;
    private bool _swung;
    private float _salvoTimer;
    private int _salvos;
    private float _ringTimer;
    private int _quarters;

    /// <summary>Creates the mech well ahead of <paramref name="playerPosition"/>.</summary>
    public RoboWarrior(Vector3 playerPosition)
        : base(EnemyKind.RoboWarrior, playerPosition + new Vector3(0f, 2f, ArrivalDistance), health: 1, radius: 6f)
    {
    }

    /// <summary>What it's doing now.</summary>
    public WarriorState State { get; private set; } = WarriorState.Arriving;

    /// <summary>Its weak point, once built.</summary>
    public WarriorVisor? Visor => _visor;

    /// <summary>Quarters of its health knocked off so far (0–4).</summary>
    public int QuartersTaken => _quarters;

    /// <summary>The angle (degrees) of the swing in progress, for the pose.</summary>
    public float SwingAngle { get; private set; }

    /// <inheritdoc />
    public override string DisplayName => "ROBO WARRIOR";

    /// <inheritdoc />
    public override float HealthFraction => _visor is null ? 1f : _visor.IsActive ? _visor.Health / (float)VisorHealth : 0f;

    /// <inheritdoc />
    public override bool IsVulnerableNow => _visor is { IsOpen: true };

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override float ExplosionSize => 8f;

    /// <inheritdoc />
    public override float ContactDamage => 25f;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        if (!_built)
        {
            _built = true;
            _visor = new WarriorVisor();
            _visor.AttachTo(this, new Vector3(0f, 8.2f, -2.6f));
            context.Spawn(_visor);
        }

        _stateTime += deltaSeconds;
        float ahead = context.AheadOfPlayer(Position);
        float ground = context.GroundY(Position.Z, spaceFloor: -12f);

        // Wade along ahead, swaying from foot to foot, drifting across to keep the player in front of it.
        float targetX = (context.PlayerPosition.X * 0.25f) + (4f * MathF.Sin(Age * 0.3f));
        float targetY = ground + CentreAboveGround + (0.6f * MathF.Sin(Age * 2.2f));
        float closing = Math.Clamp((ahead - StationDistance) * 0.9f, -20f, 70f);
        Velocity = new Vector3(
            Math.Clamp((targetX - Position.X) * 0.7f, -5f, 5f),
            Math.Clamp((targetY - Position.Y) * 2f, -8f, 8f),
            context.PlayerSpeed - closing);

        if (_visor is { IsActive: false } visor)
        {
            Destroy(visor.LastHitByPlayer);
            return;
        }

        switch (State)
        {
            case WarriorState.Arriving:
                Frame = 0;
                Roll = 0.05f * MathF.Sin(Age * 1.1f);
                if (ahead < StationDistance + 25f)
                {
                    StartKatana(context);
                }

                break;

            case WarriorState.Katana:
                UpdateKatana(deltaSeconds, context);
                break;

            case WarriorState.Missiles:
                UpdateMissiles(deltaSeconds, context);
                break;
        }
    }

    /// <inheritdoc />
    public override void OnDestroyed(EnemyContext context)
    {
        context.Play(Sfx.BossExplosion);
        for (int i = 0; i < 5; i++)
        {
            float angle = i * MathF.Tau / 5f;
            var drift = new Vector3(MathF.Cos(angle) * 6f, (MathF.Sin(angle) * 5f) + 3f, context.PlayerSpeed * 0.75f);
            context.Spawn(new Wreckage(EnemyKind.RoboWarrior, Position + (drift * 0.3f), drift, 0, new Vector3(0.3f),
                sinkRate: 12f, lifetime: 2.4f + (i * 0.25f), spin: new Vector3(1.4f, 0.9f, 2.1f) * (i % 2 == 0 ? 1f : -1f)));
        }
    }

    private void StartKatana(EnemyContext context)
    {
        State = WarriorState.Katana;
        _stateTime = 0f;
        _swingsLeft = SwingsPerPhase;
        _swung = false;
        _visor?.Close();
        SwingAngle = SlashAngles[_swingIndex % SlashAngles.Length];
        context.Play(Sfx.HatchOpen, 0.9f, 0.6f);
    }

    /// <summary>Wind up (raised), slash (a wave flies out), recover; four times, then missiles.</summary>
    private void UpdateKatana(float deltaSeconds, EnemyContext context)
    {
        float tilt = -SwingAngle * MathF.PI / 180f * 0.25f;
        if (!_swung)
        {
            Frame = 1;
            Roll = Approach(Roll, tilt, 6f, deltaSeconds);
            if (_stateTime >= WindUpSeconds)
            {
                _swung = true;
                _stateTime = 0f;
                Slash(context);
            }

            return;
        }

        Frame = 2;
        Roll = Approach(Roll, -tilt, 10f, deltaSeconds);
        if (_stateTime < RecoverSeconds)
        {
            return;
        }

        _swingsLeft--;
        _swingIndex++;
        _swung = false;
        _stateTime = 0f;
        SwingAngle = SlashAngles[_swingIndex % SlashAngles.Length];
        if (_swingsLeft <= 0)
        {
            StartMissiles(context);
        }
    }

    /// <summary>Sends a slash wave at the player along the blade's angle, through about where they are now.</summary>
    private void Slash(EnemyContext context)
    {
        float angle = SwingAngle * MathF.PI / 180f;
        var through = new Vector2(context.PlayerPosition.X, context.PlayerPosition.Y);
        Vector3 start = new(through.X, through.Y, Position.Z - 6f);
        context.Spawn(new SlashWave(start, angle, closingSpeed: 40f));
        context.Play(Sfx.Slash);
        context.Effects.Spark(Position + new Vector3(0f, 4f, -4f), Velocity, 3f);
    }

    private void StartMissiles(EnemyContext context)
    {
        State = WarriorState.Missiles;
        _stateTime = 0f;
        _salvoTimer = 1.2f;
        _ringTimer = 2.5f;
        _salvos = 0;
        Frame = 0;
        _visor?.Open(float.MaxValue);
        context.Play(Sfx.HatchOpen, 1f, 1.1f);
        Callout(_quarters >= 2 ? "WARNING  VISOR EXPOSED" : "VISOR EXPOSED - FIRE!", _quarters >= 2 ? 1 : 0);
    }

    /// <summary>Salvos of missiles, growing each time; plasma rings too in the last two phases.</summary>
    private void UpdateMissiles(float deltaSeconds, EnemyContext context)
    {
        Frame = 0;
        Roll = Approach(Roll, 0.04f * MathF.Sin(Age), 3f, deltaSeconds);

        // A quarter of its health gone: back to the sword.
        int quarters = _visor is null ? 0 : (VisorHealth - _visor.Health) / (VisorHealth / 4);
        if (quarters > _quarters)
        {
            _quarters = Math.Min(quarters, 4);
            if (_quarters < 4)
            {
                Callout(_quarters >= 2 ? "WARNING  IT'S ENRAGED" : "WARNING  KATANA", 1);
                StartKatana(context);
                return;
            }
        }

        _salvoTimer -= deltaSeconds;
        if (_salvoTimer <= 0f)
        {
            _salvos++;
            _salvoTimer = SalvoInterval - (_quarters * 0.3f);
            int count = Math.Min(1 + _salvos + _quarters, 6);
            for (int i = 0; i < count; i++)
            {
                float side = (i & 1) == 0 ? -1f : 1f;
                float spread = (i / 2) * 0.35f;
                Vector3 pod = Position + new Vector3(side * 6.5f, 7f, -1f);
                Vector3 relative = Vector3.Normalize(new Vector3(side * (0.5f + spread), 0.7f, -1f)) * context.Tuning.MissileSpeed;
                context.Spawn(new Missile(pod, relative, context.Tuning));
            }

            context.Play(Sfx.MissileLaunch);
        }

        if (_quarters < 2)
        {
            return;
        }

        _ringTimer -= deltaSeconds;
        if (_ringTimer <= 0f)
        {
            _ringTimer = RingInterval - ((_quarters - 2) * 0.8f);
            context.FirePlasmaRing(Position + new Vector3(0f, 5f, -4f), count: 12, spreadSpeed: 7f, closingSpeed: 26f, phase: Age);
        }
    }
}

/// <summary>The Robo Warrior's eye visor: armoured while it fights with the sword, glowing (and vulnerable) while it fires missiles.</summary>
public sealed class WarriorVisor : VulnerablePart
{
    /// <summary>Creates the visor (attach it to the mech's head).</summary>
    public WarriorVisor()
        : base(EnemyKind.WarriorVisor, RoboWarrior.VisorHealth, radius: 2.2f)
    {
    }

    /// <inheritdoc />
    public override float ExplosionSize => 3f;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        UpdateOpen(deltaSeconds);
        Roll = Parent?.Roll ?? 0f;
        Frame = IsOpen ? 1 + ((int)(Age * 6f) & 1) : 0;
    }
}

/// <summary>
/// A katana slash: a long, thin line of energy at the blade's angle, flying at the player. Shots go straight
/// through it; move out of its line (or over/under a level one) before it arrives.
/// </summary>
public sealed class SlashWave : Enemy
{
    /// <summary>Half the length of the line.</summary>
    public const float HalfLength = 30f;

    /// <summary>Half its thickness.</summary>
    public const float HalfThickness = 0.7f;

    private readonly float _closingSpeed;
    private readonly Vector2 _along;

    /// <summary>Creates a slash centred at <paramref name="position"/>, at <paramref name="angle"/> radians from horizontal.</summary>
    public SlashWave(Vector3 position, float angle, float closingSpeed)
        : base(EnemyKind.SlashWave, position, health: 99, radius: HalfLength)
    {
        Angle = angle;
        _closingSpeed = closingSpeed;
        _along = new Vector2(MathF.Cos(angle), MathF.Sin(angle));

        // Drawn facing the player, which mirrors X: a line at rail angle a needs a roll of -a.
        Roll = -angle;
    }

    /// <summary>The line's angle in rail space (radians from horizontal).</summary>
    public float Angle { get; }

    /// <inheritdoc />
    public override bool StopsShots => false;

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override bool CountsAsHit => false;

    /// <inheritdoc />
    public override float ContactDamage => 22f;

    /// <inheritdoc />
    public override bool DiesOnContact => true;

    /// <inheritdoc />
    public override float DespawnDistance => 10f;

    /// <inheritdoc />
    public override float ExplosionSize => 1.5f;

    /// <inheritdoc />
    public override bool TouchesPlayer(Vector3 player, float radius)
    {
        if (MathF.Abs(player.Z - Position.Z) > radius + 1.2f)
        {
            return false;
        }

        var offset = new Vector2(player.X - Position.X, player.Y - Position.Y);
        float along = Math.Clamp(Vector2.Dot(offset, _along), -HalfLength, HalfLength);
        return Vector2.Distance(offset, _along * along) <= HalfThickness + radius;
    }

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        Velocity = new Vector3(0f, 0f, context.PlayerSpeed - _closingSpeed);
        Frame = ((int)(Age * 20f) & 1);
        if (Age > 8f)
        {
            Leave();
        }
    }
}
