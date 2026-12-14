using System.Numerics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Flight;

namespace PolyGunner.Game.Enemies;

/// <summary>
/// Builds the Round 8 enemies and hazards from a wave: canopy lurkers and jump mines (Arborea), fish ships, the whale
/// and the shark (Aquas), black holes and derelicts (Dark Space), comets (Lunar), fire rings, lava waves, firebirds and
/// lava leapers (Ignus), drones and station reactors (the Fang Blockade).
/// </summary>
public static class Round8Enemies
{
    /// <summary>
    /// Builds member <paramref name="index"/> of <paramref name="wave"/> at <paramref name="position"/> (rail space) if
    /// the wave's kind is a Round 8 enemy; null otherwise.
    /// </summary>
    public static Enemy? Create(Wave wave, int index, Vector3 position, RailPath rail)
    {
        float ground = RailSpace.GroundY(rail, position.Z);
        float side = wave.Direction < 0f ? -1f : 1f;
        int seed = wave.Seed + (index * 37);
        return wave.Kind switch
        {
            EnemyKind.CanopyLurker => new CanopyLurker(position, ground, charges: ((index + wave.Variant) & 1) == 0, delay: index * 0.45f),
            EnemyKind.JumpMine => new JumpMine(position, ground, seed),
            EnemyKind.FishShip => new FishShip(position, phase: index * 0.6f),
            EnemyKind.SpaceWhale => new SpaceWhale(position, side),
            EnemyKind.SpaceShark => new SpaceShark(position, side),
            EnemyKind.BlackHole => new BlackHole(position),
            EnemyKind.Derelict => new Derelict(position, seed),
            EnemyKind.Comet => new Comet(position with { Y = ground }, side),
            EnemyKind.FireRing => new FireRing(position),
            EnemyKind.LavaWave => new LavaWave(position with { Y = ground }, side < 0f ? -1 : 1),
            EnemyKind.Firebird => new Firebird(position, ground, phase: index * 0.9f),
            EnemyKind.LavaLeaper => new LavaLeaper(position, ground, side: ((index & 1) == 0 ? 1f : -1f) * side, delay: index * 0.6f),
            EnemyKind.Drone => new Drone(position, seed),
            EnemyKind.Reactor => new Reactor(position),
            _ => null,
        };
    }
}

/// <summary>
/// A ship hiding in the treetops. As you come up on it, it bursts out of the canopy in a shower of leaves, then either
/// charges straight at you (firing once on the way) or holds station ahead and shoots before dropping back into the trees.
/// </summary>
public sealed class CanopyLurker : Enemy
{
    private float _playerSpeed;

    /// <inheritdoc />
    public override Vector3 Heading => Velocity - new Vector3(0f, 0f, _playerSpeed);

    /// <summary>How close (ahead) the player gets before it bursts out.</summary>
    public const float EmergeAhead = 62f;

    private readonly float _hideY;
    private readonly float _slotY;
    private readonly bool _charges;
    private readonly float _delay;
    private float _stateTime;
    private int _shots;

    /// <summary>Creates a lurker under the canopy at <paramref name="position"/> (its X; Y is where it climbs to).</summary>
    public CanopyLurker(Vector3 position, float ground, bool charges, float delay = 0f)
        : base(EnemyKind.CanopyLurker, position with { Y = ground + MathF.Max(2f, -ground - 9f) }, health: 3, radius: 1.6f)
    {
        _hideY = Position.Y;
        _slotY = Math.Clamp(position.Y, -3f, 6f);
        _charges = charges;
        _delay = delay;
    }

    /// <summary>What it's doing: 0 hiding, 1 bursting out, 2 attacking, 3 diving back.</summary>
    public int State { get; private set; }

    /// <inheritdoc />
    public override bool IsVisible => State > 0;

    /// <inheritdoc />
    public override bool IsShielded => State == 0;

    /// <inheritdoc />
    public override bool StopsShots => State > 0;

    /// <inheritdoc />
    public override bool TouchesPlayer(Vector3 player, float radius) => State > 0 && base.TouchesPlayer(player, radius);

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => (PickupKind.SmallShield, 0.25f);

    /// <inheritdoc />
    public override bool FacesTravel => State == 2 && _charges;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        _playerSpeed = context.PlayerSpeed;
        _stateTime += deltaSeconds;
        float ahead = context.AheadOfPlayer(Position);
        Frame = (int)(Age * 10f) & 1;
        switch (State)
        {
            case 0:
                Velocity = Vector3.Zero;
                if (ahead < EmergeAhead && _stateTime > _delay)
                {
                    State = 1;
                    _stateTime = 0f;
                    context.Play(Sfx.HatchOpen, 0.7f, 1.3f);
                    var at = new Vector3(Position.X, _hideY + 4f, Position.Z);
                    context.Spawn(new FlyingProp(PropLook.LeafBurst, at, at + new Vector3(0f, 5f, 0f), 0.7f, relativeToPlayer: false,
                        scale: new Vector3(2.2f), spin: new Vector3(0f, 3f, 0f)));
                }

                break;

            case 1:
                // Up out of the trees, keeping its distance.
                Velocity = new Vector3(0f, Math.Clamp((_slotY - Position.Y) * 4f, 6f, 30f), context.PlayerSpeed - 4f);
                Pitch = -0.6f;
                if (Position.Y >= _slotY - 0.3f || _stateTime > 1.4f)
                {
                    State = 2;
                    _stateTime = 0f;
                    Pitch = 0f;
                }

                break;

            case 2 when _charges:
                // Straight at the player, one shot on the way.
                Vector3 to = context.PlayerPosition - Position;
                Velocity = new Vector3(Math.Clamp(to.X * 1.4f, -16f, 16f), Math.Clamp(to.Y * 1.4f, -12f, 12f), context.PlayerSpeed - 42f);
                Roll = -Math.Clamp(Velocity.X / 16f, -1f, 1f) * 0.6f;
                if (_shots == 0 && ahead < 42f && ahead > 18f)
                {
                    _shots++;
                    context.FireAtPlayer(Position + new Vector3(0f, 0f, -1.5f), speedScale: 1f, lead: 0.4f);
                }

                break;

            case 2:
                // Hold station ahead and shoot, then drop back into the canopy.
                UpdateEvasion(deltaSeconds, context, strength: 7f, cooldown: 2.2f);
                float closing = Math.Clamp((ahead - 42f) * 1.2f, -20f, 30f);
                Velocity = new Vector3(EvadeVelocity.X, Math.Clamp((_slotY - Position.Y) * 2f, -6f, 6f) + EvadeVelocity.Y, context.PlayerSpeed - closing);
                if (_stateTime > 0.6f + (_shots * 1.1f) && _shots < 3)
                {
                    _shots++;
                    context.FireAtPlayer(Position + new Vector3(0f, 0f, -1.5f), speedScale: 0.95f, lead: 0.3f);
                }

                if (_stateTime > 4.6f)
                {
                    State = 3;
                }

                break;

            default:
                Velocity = new Vector3(0f, -18f, context.PlayerSpeed - 6f);
                Pitch = 0.6f;
                if (Position.Y < _hideY)
                {
                    Leave();
                }

                break;
        }
    }
}

/// <summary>
/// A mine lurking in the treetops: all you see is a rustle of leaves and a blinking light, and not exactly where it is.
/// Come near and it springs up to your height and blows. Shoot it in the air, or don't be there.
/// </summary>
public sealed class JumpMine : Enemy
{
    /// <summary>Blast reach once it's up.</summary>
    public const float BlastRadius = 2.6f;

    private const float Gravity = 34f;
    private readonly Vector3 _marker;
    private readonly float _ground;
    private bool _jumped;

    /// <summary>Creates a mine hidden at <paramref name="position"/>'s X; its marker shows within a few units of it.</summary>
    public JumpMine(Vector3 position, float ground, int seed)
        : base(EnemyKind.JumpMine, position with { Y = MathF.Max(ground + 2f, ground + (-ground - 8f)) }, health: 1, radius: 1.1f)
    {
        _ground = ground;
        var random = new Random(seed);
        _marker = new Vector3(Position.X + ((float)random.NextDouble() - 0.5f) * 6f, Position.Y + 1.5f, Position.Z + ((float)random.NextDouble() - 0.5f) * 8f);
    }

    /// <summary>Where its rough lurk marker sits (rail space).</summary>
    public Vector3 Marker => _marker;

    /// <summary>True once it has sprung.</summary>
    public bool HasJumped => _jumped;

    /// <inheritdoc />
    public override bool IsShielded => !_jumped;

    /// <inheritdoc />
    public override bool StopsShots => _jumped;

    /// <inheritdoc />
    public override float ContactDamage => 18f;

    /// <inheritdoc />
    public override bool DiesOnContact => true;

    /// <inheritdoc />
    public override bool ExplodesWhenLeaving => _jumped;

    /// <inheritdoc />
    public override float ExplosionSize => 3f;

    /// <inheritdoc />
    public override bool TouchesPlayer(Vector3 player, float radius) =>
        _jumped && Vector3.Distance(Position, player) <= BlastRadius + radius;

    /// <inheritdoc />
    public override Vector4? Light => (((int)(Age * (_jumped ? 12f : 3f))) & 1) == 0 ? new Vector4(1f, 0.15f, 0.1f, _jumped ? 8f : 4f) : null;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        Frame = _jumped ? 2 + ((int)(Age * 12f) & 1) : ((int)(Age * 3f) & 1);
        if (!_jumped)
        {
            Velocity = Vector3.Zero;
            float ahead = context.AheadOfPlayer(Position);
            float across = MathF.Abs(context.PlayerPosition.X - Position.X);
            if (ahead < 24f && ahead > 4f && across < 9f)
            {
                // Up to where the player will be, arriving about as they do.
                _jumped = true;
                float rise = MathF.Max(2f, context.PlayerPosition.Y - Position.Y + 0.5f);
                float up = MathF.Sqrt(2f * Gravity * rise);
                Velocity = new Vector3((context.PlayerPosition.X - Position.X) * 0.8f, up, 0f);
                context.Play(Sfx.HatchOpen, 0.8f, 1.6f);
                var at = new Vector3(Position.X, Position.Y + 1f, Position.Z);
                context.Spawn(new FlyingProp(PropLook.LeafBurst, at, at + new Vector3(0f, 3f, 0f), 0.5f, relativeToPlayer: false, scale: new Vector3(1.4f)));
            }

            return;
        }

        Velocity += new Vector3(0f, -Gravity * deltaSeconds, 0f);
        Roll += deltaSeconds * 6f;
        if (Position.Y < _ground && Velocity.Y < 0f)
        {
            Leave();
        }
    }
}

/// <summary>A little fish-shaped ship swimming in a school: a sinuous weave toward you, the odd shot from its mouth.</summary>
public sealed class FishShip : Enemy
{
    private float _playerSpeed;

    /// <inheritdoc />
    public override Vector3 Heading => Velocity - new Vector3(0f, 0f, _playerSpeed);

    private readonly float _phase;
    private readonly float _baseX;
    private readonly float _baseY;
    private float _cooldown;

    /// <summary>Creates a fish ship; <paramref name="phase"/> puts it along the school's weave.</summary>
    public FishShip(Vector3 position, float phase)
        : base(EnemyKind.FishShip, position, health: 2, radius: 1.3f)
    {
        _phase = phase;
        _baseX = position.X;
        _baseY = position.Y;
        _cooldown = 1.5f + phase;
    }

    /// <inheritdoc />
    public override bool FacesTravel => true;

    /// <inheritdoc />
    public override Vector4? Light => new Vector4(0.3f, 1f, 0.8f, 5f);

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        _playerSpeed = context.PlayerSpeed;
        float t = Age + _phase;
        Frame = (int)(t * 8f) % 3;
        float ahead = context.AheadOfPlayer(Position);
        float targetX = _baseX + (7f * MathF.Sin(t * 1.6f));
        float targetY = _baseY + (2.5f * MathF.Sin(t * 2.3f));
        float closing = ahead > 50f ? 26f : 14f;
        Velocity = new Vector3((targetX - Position.X) * 3f, (targetY - Position.Y) * 3f, context.PlayerSpeed - closing);
        _cooldown -= deltaSeconds;
        if (_cooldown <= 0f && ahead > 25f)
        {
            _cooldown = 2.6f;
            context.FirePlasmaAtPlayer(Position + new Vector3(0f, 0f, -1.2f), speedScale: 0.75f);
        }
    }
}

/// <summary>
/// A space whale: vast, slow and harmless, gliding across the screen ahead and swallowing your shots as it goes.
/// It can't be hurt and doesn't hurt you; it's just in the way.
/// </summary>
public sealed class SpaceWhale : Enemy
{
    /// <summary>Seconds it takes to cross.</summary>
    public const float CrossSeconds = 16f;

    private readonly float _side;
    private readonly float _ahead;

    /// <summary>Creates a whale that crosses from <paramref name="side"/> (-1 left, 1 right), at the wave's distance ahead.</summary>
    public SpaceWhale(Vector3 position, float side)
        : base(EnemyKind.SpaceWhale, position with { X = side * 40f }, health: 999, radius: 7f)
    {
        _side = side;
        _ahead = 0f;
        Yaw = side > 0f ? -MathF.PI * 0.5f : MathF.PI * 0.5f;
    }

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override bool CountsAsHit => false;

    /// <inheritdoc />
    public override float DespawnDistance => 200f;

    /// <inheritdoc />
    public override bool TouchesPlayer(Vector3 player, float radius) => false;

    /// <inheritdoc />
    public override Vector4? Light => new Vector4(0.5f, 0.9f, 1f, 10f);

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        Frame = (int)(Age * 2f) % 3;
        float ahead = context.AheadOfPlayer(Position);
        float hold = ahead > 70f ? -12f : (ahead < 55f ? 10f : 0f);
        Velocity = new Vector3(-_side * (80f / CrossSeconds), MathF.Sin(Age * 0.5f) * 0.8f, context.PlayerSpeed + hold + _ahead);
        Roll = MathF.Sin(Age * 0.4f) * 0.1f;
        if (Age > CrossSeconds + 2f)
        {
            Leave();
        }
    }
}

/// <summary>
/// A space shark: it lurks at the edge of the murk ahead, circling, then turns with its mouth gaping and charges
/// straight through where you are. Once it's past it's gone. Shoot it, or get out of its line.
/// </summary>
public sealed class SpaceShark : Enemy
{
    private float _playerSpeed;

    /// <inheritdoc />
    public override Vector3 Heading => Velocity - new Vector3(0f, 0f, _playerSpeed);

    /// <summary>Seconds it circles before charging.</summary>
    public const float LurkSeconds = 2.8f;

    private readonly float _side;
    private Vector2 _aim;
    private bool _charging;

    /// <summary>Creates a shark lurking off to <paramref name="side"/>.</summary>
    public SpaceShark(Vector3 position, float side)
        : base(EnemyKind.SpaceShark, position with { X = side * 15f }, health: 8, radius: 2.2f)
    {
        _side = side;
    }

    /// <summary>True once it has turned to charge (mouth open).</summary>
    public bool IsCharging => _charging;

    /// <inheritdoc />
    public override float ContactDamage => 24f;

    /// <inheritdoc />
    public override bool FacesTravel => _charging;

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => (PickupKind.SmallShield, 0.6f);

    /// <inheritdoc />
    public override Vector4? Light => _charging ? new Vector4(1f, 0.2f, 0.15f, 8f) : null;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        _playerSpeed = context.PlayerSpeed;
        float ahead = context.AheadOfPlayer(Position);
        if (!_charging)
        {
            Frame = 0;
            float t = Age * 1.6f;
            var target = new Vector2(_side * (13f + (3f * MathF.Cos(t))), 2f + (4f * MathF.Sin(t)));
            float hold = Math.Clamp((ahead - 70f) * 1.5f, -20f, 30f);
            Velocity = new Vector3((target.X - Position.X) * 2.5f, (target.Y - Position.Y) * 2.5f, context.PlayerSpeed - hold);
            Yaw = MathF.Atan2(-Velocity.X, 6f);
            if (Age >= LurkSeconds && ahead > 30f)
            {
                _charging = true;
                _aim = new Vector2(context.PlayerPosition.X, context.PlayerPosition.Y);
                context.Play(Sfx.Roar, 0.8f, 1.4f);
            }

            return;
        }

        Frame = 1;
        var to = new Vector2(_aim.X - Position.X, _aim.Y - Position.Y);
        Velocity = new Vector3(Math.Clamp(to.X * 2f, -20f, 20f), Math.Clamp(to.Y * 2f, -14f, 14f), context.PlayerSpeed - 75f);
    }
}

/// <summary>A firebird: it bursts out of the lava, climbs into the sky and flutters ahead, dropping globs of lava on you.</summary>
public sealed class Firebird : Enemy
{
    /// <summary>Wing frames in its flap.</summary>
    public const int FlapFrames = 4;

    private readonly float _phase;
    private readonly float _ground;
    private float _cooldown = 1.6f;

    /// <summary>Creates a firebird under the lava at <paramref name="position"/>'s X; it climbs to the wave's height.</summary>
    public Firebird(Vector3 position, float ground, float phase)
        : base(EnemyKind.Firebird, position with { Y = ground - 1f }, health: 3, radius: 1.8f)
    {
        _phase = phase;
        _ground = ground;
        SlotY = Math.Clamp(position.Y, -2f, 7f);
    }

    private float SlotY { get; }

    /// <inheritdoc />
    public override Vector4? Light => new Vector4(1f, 0.55f, 0.15f, 10f);

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => (PickupKind.SmallShield, 0.3f);

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        float t = Age + _phase;
        Frame = (int)(t * 7f) % FlapFrames;
        float ahead = context.AheadOfPlayer(Position);
        if (Age < 0.05f)
        {
            context.Spawn(new FlyingProp(PropLook.LavaSplash, Position with { Y = _ground }, Position with { Y = _ground + 3f }, 0.6f,
                relativeToPlayer: false, scale: new Vector3(1.6f)));
        }

        if (Age > 16f)
        {
            Velocity = new Vector3(Velocity.X * 0.98f, 12f, context.PlayerSpeed + 35f);
            if (ahead > 220f)
            {
                Leave();
            }

            return;
        }

        float targetX = (context.PlayerPosition.X * 0.35f) + (9f * MathF.Sin(t * 0.8f));
        float targetY = SlotY + (2f * MathF.Sin(t * 1.4f));
        float closing = Math.Clamp((ahead - 48f) * 1.2f, -20f, 40f);
        Velocity = new Vector3(
            Math.Clamp((targetX - Position.X) * 1.8f, -15f, 15f),
            Math.Clamp((targetY - Position.Y) * 2.2f, -10f, 18f),
            context.PlayerSpeed - closing);
        Roll = -Math.Clamp(Velocity.X / 15f, -1f, 1f) * 0.5f;
        _cooldown -= deltaSeconds;
        if (_cooldown <= 0f && ahead > 25f && Position.Y > _ground + 4f)
        {
            _cooldown = 2.2f;
            context.FireLavaAtPlayer(Position + new Vector3(0f, -0.8f, -0.8f), flightSeconds: 1.2f);
        }
    }
}

/// <summary>A ship that leaps from the lava: a ballistic arc across the path ahead, a fan of shots at the top, and back under.</summary>
public sealed class LavaLeaper : Enemy
{
    private float _playerSpeed;

    /// <inheritdoc />
    public override Vector3 Heading => Velocity - new Vector3(0f, 0f, _playerSpeed);

    private const float Gravity = 22f;
    private readonly float _ground;
    private readonly float _side;
    private readonly float _delay;
    private bool _launched;
    private bool _fired;

    /// <summary>Creates a leaper under the lava, leaping across from <paramref name="side"/> after <paramref name="delay"/>.</summary>
    public LavaLeaper(Vector3 position, float ground, float side, float delay)
        : base(EnemyKind.LavaLeaper, position with { X = side * 11f, Y = ground - 2f }, health: 3, radius: 1.7f)
    {
        _ground = ground;
        _side = side;
        _delay = delay;
    }

    /// <inheritdoc />
    public override bool IsVisible => _launched;

    /// <inheritdoc />
    public override bool IsShielded => !_launched;

    /// <inheritdoc />
    public override bool StopsShots => _launched;

    /// <inheritdoc />
    public override bool TouchesPlayer(Vector3 player, float radius) => _launched && base.TouchesPlayer(player, radius);

    /// <inheritdoc />
    public override bool FacesTravel => true;

    /// <inheritdoc />
    public override Vector4? Light => _launched ? new Vector4(1f, 0.5f, 0.15f, 8f) : null;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        _playerSpeed = context.PlayerSpeed;
        float ahead = context.AheadOfPlayer(Position);
        if (!_launched)
        {
            Velocity = new Vector3(0f, 0f, context.PlayerSpeed - (ahead > 55f ? 30f : 0f));
            if (ahead <= 56f && Age > _delay)
            {
                // Up from the lava to the top of the box and across.
                _launched = true;
                float rise = 6f - Position.Y;
                float up = MathF.Sqrt(2f * Gravity * MathF.Max(4f, rise));
                Velocity = new Vector3(-_side * 9f, up, context.PlayerSpeed - 8f);
                context.Play(Sfx.LavaEruption, 0.6f, 1.4f);
                context.Spawn(new FlyingProp(PropLook.LavaSplash, Position with { Y = _ground }, Position with { Y = _ground + 4f }, 0.7f,
                    relativeToPlayer: false, scale: new Vector3(2f)));
            }

            return;
        }

        Velocity += new Vector3(0f, -Gravity * deltaSeconds, 0f);
        Velocity = Velocity with { Z = context.PlayerSpeed - 8f };
        if (!_fired && Velocity.Y < 0f)
        {
            _fired = true;
            for (int i = -1; i <= 1; i++)
            {
                context.FirePlasmaAtPlayer(Position + new Vector3(0f, 0f, -1f), speedScale: 0.8f, spreadX: i * 2.5f, playSound: i == 0);
            }
        }

        if (Position.Y < _ground - 2f && Velocity.Y < 0f)
        {
            Leave();
        }
    }
}

/// <summary>A small, quick Fang drone: swoops in from ahead, weaves, fires short bursts, and peels away.</summary>
public sealed class Drone : Enemy
{
    private float _playerSpeed;

    /// <inheritdoc />
    public override Vector3 Heading => Velocity - new Vector3(0f, 0f, _playerSpeed);

    private readonly float _phase;
    private float _cooldown;

    /// <summary>Creates a drone; <paramref name="seed"/> varies its weave.</summary>
    public Drone(Vector3 position, int seed)
        : base(EnemyKind.Drone, position, health: 1, radius: 1.1f)
    {
        _phase = (seed % 97) * 0.13f;
        _cooldown = 1f + ((seed % 7) * 0.15f);
    }

    /// <inheritdoc />
    public override bool FacesTravel => true;

    /// <inheritdoc />
    public override Vector4? Light => new Vector4(1f, 0.3f, 0.2f, 4f);

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        _playerSpeed = context.PlayerSpeed;
        float t = Age + _phase;
        float ahead = context.AheadOfPlayer(Position);
        Frame = (int)(t * 10f) & 1;
        if (Age > 12f)
        {
            Velocity = new Vector3(Velocity.X, 14f, context.PlayerSpeed - 60f);
            return;
        }

        UpdateEvasion(deltaSeconds, context, strength: 10f, cooldown: 1.5f);
        float targetX = (context.PlayerPosition.X * 0.5f) + (8f * MathF.Sin(t * 1.9f));
        float targetY = (context.PlayerPosition.Y * 0.5f) + (3f * MathF.Cos(t * 1.4f));
        float closing = Math.Clamp((ahead - 35f) * 1.5f, -20f, 45f);
        Velocity = new Vector3(
            Math.Clamp(((targetX - Position.X) * 2.5f) + EvadeVelocity.X, -20f, 20f),
            Math.Clamp(((targetY - Position.Y) * 2.5f) + EvadeVelocity.Y, -14f, 14f),
            context.PlayerSpeed - closing);
        Roll = -Math.Clamp(Velocity.X / 20f, -1f, 1f) * 0.8f;
        _cooldown -= deltaSeconds;
        if (_cooldown <= 0f && ahead > 18f)
        {
            _cooldown = 1.6f;
            context.FireAtPlayer(Position + new Vector3(0f, 0f, -1f), speedScale: 1.05f);
        }
    }
}

/// <summary>
/// A station's reactor: a glowing core across the tunnel, shielded by a spinning cage that throws rings of plasma.
/// Destroy it and the station starts to go - get out down the escape run. Reach it with it still standing and you
/// fly straight into it: it blows, and takes a big bite out of your shield.
/// </summary>
public sealed class Reactor : Enemy
{
    /// <summary>Hits it takes.</summary>
    public const int Strength = 40;

    /// <summary>What ramming it costs.</summary>
    public const float RamDamage = 45f;

    private float _cooldown = 1.2f;
    private bool _breached;

    /// <summary>Creates a reactor at <paramref name="position"/> (the tunnel's centre).</summary>
    public Reactor(Vector3 position)
        : base(EnemyKind.Reactor, position, health: Strength, radius: 4.5f)
    {
    }

    /// <inheritdoc />
    public override float ContactDamage => RamDamage;

    /// <inheritdoc />
    public override bool DiesOnContact => true;

    /// <inheritdoc />
    public override bool ExplodesWhenLeaving => true;

    /// <inheritdoc />
    public override float ExplosionSize => 9f;

    /// <inheritdoc />
    public override bool IsTough => true;

    /// <inheritdoc />
    public override float DespawnDistance => 8f;

    /// <inheritdoc />
    public override Vector4? Light => new Vector4(0.4f, 1f, 0.6f, 24f + (HitFlash * 10f));

    /// <summary>It fills the tunnel: reaching it at all is ramming it.</summary>
    public override bool TouchesPlayer(Vector3 player, float radius) => MathF.Abs(Position.Z - player.Z) < 2.5f;

    /// <inheritdoc />
    public override void OnDestroyed(EnemyContext context)
    {
        context.Announce("REACTOR DOWN - GET OUT!");
        context.Play(Sfx.BossExplosion, 1f, 1.1f);
        for (int i = 0; i < 6; i++)
        {
            float a = i * MathF.Tau / 6f;
            context.Effects.Explode(Position + new Vector3(MathF.Cos(a) * 4f, MathF.Sin(a) * 4f, 0f), Vector3.Zero, 3.5f);
        }
    }

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        Velocity = Vector3.Zero;
        Roll += deltaSeconds * 0.8f;
        Frame = (int)(Age * 6f) & 1;
        float ahead = context.AheadOfPlayer(Position);
        if (!_breached && ahead < 3f)
        {
            _breached = true;
            context.Announce("REACTOR BREACH!");
            context.Play(Sfx.BossExplosion, 1f, 0.9f);
        }

        _cooldown -= deltaSeconds;
        if (_cooldown <= 0f && ahead > 22f && ahead < 140f)
        {
            _cooldown = 2.4f;
            context.FirePlasmaRing(Position + new Vector3(0f, 0f, -2f), 10, 6f, 24f, phase: Age);
        }
    }
}
