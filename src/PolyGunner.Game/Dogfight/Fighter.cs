using System.Numerics;
using PolyGunner.Game.Crew;

namespace PolyGunner.Game.Dogfight;

/// <summary>Which side a fighter flies for. Shots only hurt the other side.</summary>
public enum FighterSide
{
    /// <summary>The player's squad.</summary>
    Squad,

    /// <summary>The rival aces.</summary>
    Rivals,
}

/// <summary>Whether a fighter is in the fight, going down, or gone.</summary>
public enum FighterState
{
    Flying,

    /// <summary>Shot down: falling and trailing fire.</summary>
    Falling,

    /// <summary>Blown up (or the player's wreck waiting to respawn).</summary>
    Destroyed,
}

/// <summary>How a fighter handles: turn and pitch rates, and how quickly the stick and speed respond.</summary>
/// <param name="TurnRate">Heading change at full turn input (radians per second).</param>
/// <param name="PitchRate">Pitch change at full climb input (radians per second).</param>
/// <param name="MaxPitch">Steepest climb or dive.</param>
/// <param name="TurnBank">Visual bank at full turn.</param>
/// <param name="StickResponse">How quickly inputs ease in (per second).</param>
/// <param name="SpeedResponse">How quickly speed eases toward its target (per second).</param>
/// <param name="AutoLevel">With no climb input, the nose drifts back to level this fast (0 = holds its pitch).</param>
public readonly record struct FighterHandling(
    float TurnRate,
    float PitchRate,
    float MaxPitch,
    float TurnBank,
    float StickResponse = 7f,
    float SpeedResponse = 2.5f,
    float AutoLevel = 0f);

/// <summary>One step of steering for a fighter, from the player's stick or an AI.</summary>
/// <param name="Turn">-1 hard left to +1 hard right.</param>
/// <param name="Climb">-1 nose down to +1 nose up.</param>
/// <param name="TargetSpeed">Speed to ease toward.</param>
/// <param name="RateScale">Multiplies the turn and pitch rates (banking hard, the turn-around autopilot).</param>
/// <param name="Bank">Visual bank to hold instead of the turn's own (radians, right = negative), or null.</param>
public readonly record struct FighterInput(float Turn, float Climb, float TargetSpeed, float RateScale = 1f, float? Bank = null);

/// <summary>
/// A ship in a dogfight: the player, a wingmate or a rival ace. Flies in world space with a heading and pitch (no
/// loops, so the horizon stays put) and a visual bank. Pure simulation.
/// </summary>
public sealed class Fighter
{
    private float _turn;
    private float _climb;
    private Vector3 _fallVelocity;

    /// <summary>Creates a fighter.</summary>
    /// <param name="side">Squad or rivals.</param>
    /// <param name="pilot">Who flies it.</param>
    /// <param name="handling">How it handles.</param>
    /// <param name="maxHealth">Hits it can take (the player's shield lives elsewhere; give it 1).</param>
    /// <param name="isPlayer">True for the player's ship.</param>
    public Fighter(FighterSide side, PilotId pilot, FighterHandling handling, int maxHealth, bool isPlayer = false)
    {
        Side = side;
        Pilot = pilot;
        Handling = handling;
        MaxHealth = Math.Max(1, maxHealth);
        Health = MaxHealth;
        IsPlayer = isPlayer;
    }

    public FighterSide Side { get; }

    public PilotId Pilot { get; }

    /// <summary>True for a station drone: a nameless rival with no lines on the radio.</summary>
    public bool IsDrone { get; init; }

    public FighterHandling Handling { get; set; }

    public bool IsPlayer { get; }

    public int MaxHealth { get; }

    /// <summary>Hits left. The player's is unused (the shield is on the player's status).</summary>
    public int Health { get; private set; }

    public FighterState State { get; private set; }

    /// <summary>True while in the fight (can steer, shoot and be shot).</summary>
    public bool IsFlying => State == FighterState.Flying;

    public Vector3 Position { get; set; }

    /// <summary>Heading in radians: 0 flies toward -Z, positive turns left (System.Numerics yaw).</summary>
    public float Heading { get; private set; }

    /// <summary>Pitch in radians, positive nose up.</summary>
    public float Pitch { get; private set; }

    /// <summary>Visual bank (radians, right = negative).</summary>
    public float BankRoll { get; private set; }

    /// <summary>Extra roll on top of the bank: a barrel roll or a falling tumble.</summary>
    public float ExtraRoll { get; set; }

    /// <summary>Total visual roll.</summary>
    public float Roll => BankRoll + ExtraRoll;

    public float Speed { get; private set; }

    /// <summary>Unit vector along the nose.</summary>
    public Vector3 Forward => DirectionOf(Heading, Pitch);

    /// <summary>World velocity (the fall, while going down).</summary>
    public Vector3 Velocity => State == FighterState.Falling ? _fallVelocity : Forward * Speed;

    /// <summary>The current turn input after easing (-1..1), for the AI's and camera's use.</summary>
    public float TurnInput => _turn;

    /// <summary>1 on a hit, fading to 0 (the scene flashes the ship white).</summary>
    public float HitFlash { get; private set; }

    /// <summary>Seconds since it started falling.</summary>
    public float FallTime { get; private set; }

    /// <summary>Kills this fight.</summary>
    public int Kills { get; set; }

    /// <summary>Who last hit it (kill credit).</summary>
    public Fighter? LastAttacker { get; private set; }

    /// <summary>Seconds until its guns can fire again.</summary>
    public float GunCooldown { get; set; }

    /// <summary>Unit vector for a heading and pitch (heading 0, pitch 0 is -Z).</summary>
    public static Vector3 DirectionOf(float heading, float pitch)
    {
        float cosPitch = MathF.Cos(pitch);
        return new Vector3(-MathF.Sin(heading) * cosPitch, MathF.Sin(pitch), -MathF.Cos(heading) * cosPitch);
    }

    /// <summary>Heading and pitch that point along <paramref name="direction"/>.</summary>
    public static (float Heading, float Pitch) AnglesOf(Vector3 direction)
    {
        if (direction.LengthSquared() < 1e-10f)
        {
            return (0f, 0f);
        }

        direction = Vector3.Normalize(direction);
        return (MathF.Atan2(-direction.X, -direction.Z), MathF.Asin(Math.Clamp(direction.Y, -1f, 1f)));
    }

    /// <summary>Wraps an angle into -π..π.</summary>
    public static float WrapAngle(float angle)
    {
        angle %= MathF.Tau;
        if (angle > MathF.PI)
        {
            angle -= MathF.Tau;
        }
        else if (angle < -MathF.PI)
        {
            angle += MathF.Tau;
        }

        return angle;
    }

    /// <summary>The model matrix for drawing (meshes point down -Z).</summary>
    public Matrix4x4 Model(float scale = 1f) =>
        Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromYawPitchRoll(Heading, Pitch, Roll) * Matrix4x4.CreateTranslation(Position);

    /// <summary>Puts the fighter in the fight at <paramref name="position"/>, flying along the given heading.</summary>
    public void Place(Vector3 position, float heading, float pitch, float speed)
    {
        Position = position;
        Heading = WrapAngle(heading);
        Pitch = pitch;
        Speed = speed;
        BankRoll = 0f;
        ExtraRoll = 0f;
        _turn = 0f;
        _climb = 0f;
        State = FighterState.Flying;
        FallTime = 0f;
        HitFlash = 0f;
    }

    /// <summary>Steers and moves one step. Does nothing unless flying.</summary>
    public void Fly(float deltaSeconds, in FighterInput input)
    {
        HitFlash = MathF.Max(0f, HitFlash - (deltaSeconds * 4f));
        GunCooldown = MathF.Max(0f, GunCooldown - deltaSeconds);
        if (State != FighterState.Flying)
        {
            return;
        }

        FighterHandling h = Handling;
        float stick = Ease(h.StickResponse, deltaSeconds);
        _turn += (Math.Clamp(input.Turn, -1f, 1f) - _turn) * stick;
        _climb += (Math.Clamp(input.Climb, -1f, 1f) - _climb) * stick;

        Heading = WrapAngle(Heading - (_turn * h.TurnRate * input.RateScale * deltaSeconds));
        Pitch += _climb * h.PitchRate * input.RateScale * deltaSeconds;
        if (h.AutoLevel > 0f && MathF.Abs(input.Climb) < 0.1f)
        {
            Pitch -= MathF.Sign(Pitch) * MathF.Min(MathF.Abs(Pitch), h.AutoLevel * deltaSeconds);
        }

        Pitch = Math.Clamp(Pitch, -h.MaxPitch, h.MaxPitch);

        float bank = input.Bank ?? (-_turn * h.TurnBank);
        BankRoll += (bank - BankRoll) * Ease(8f, deltaSeconds);
        Speed += (input.TargetSpeed - Speed) * Ease(h.SpeedResponse, deltaSeconds);
        Position += Forward * Speed * deltaSeconds;
    }

    private float _damageCarry;

    /// <summary>
    /// Seconds a rival has sat on this fighter's tail (squad wingmates only; drains away once they shake it). Hits on a
    /// wingmate don't land until it passes <see cref="DogfightTuning.ChaseGraceSeconds"/>.
    /// </summary>
    public float TailedSeconds { get; set; }

    /// <summary>True once the fight is won: hits no longer land.</summary>
    public bool IsInvulnerable { get; set; }

    /// <summary>
    /// Takes <paramref name="damage"/> hits from <paramref name="attacker"/>. Returns true if that shot it down (it
    /// starts falling). Ignored unless flying.
    /// </summary>
    public bool TakeHit(float damage, Fighter? attacker)
    {
        if (State != FighterState.Flying || IsInvulnerable)
        {
            return false;
        }

        HitFlash = 1f;
        LastAttacker = attacker ?? LastAttacker;

        // Half-point hits (the twin laser) carry over: whole points come off as they add up.
        _damageCarry += MathF.Max(0f, damage);
        int whole = (int)MathF.Floor(_damageCarry + 1e-4f);
        _damageCarry -= whole;
        Health = Math.Max(0, Health - whole);
        if (Health > 0)
        {
            return false;
        }

        BeginFall();
        return true;
    }

    /// <summary>Starts going down: keeps its momentum, then gravity takes over.</summary>
    public void BeginFall()
    {
        if (State != FighterState.Flying)
        {
            return;
        }

        State = FighterState.Falling;
        FallTime = 0f;
        _fallVelocity = (Forward * Speed) + new Vector3(0f, 4f, 0f);
    }

    /// <summary>
    /// Advances a fall: gravity, drag, a nose-down tumble. Returns true on the step it blows up, after
    /// <paramref name="maxSeconds"/> or on reaching <paramref name="floorY"/>.
    /// </summary>
    public bool UpdateFall(float deltaSeconds, float gravity, float maxSeconds, float floorY)
    {
        if (State != FighterState.Falling)
        {
            return false;
        }

        FallTime += deltaSeconds;
        float drag = MathF.Exp(-0.5f * deltaSeconds);
        _fallVelocity = new Vector3(_fallVelocity.X * drag, (_fallVelocity.Y * drag) - (gravity * deltaSeconds), _fallVelocity.Z * drag);
        Position += _fallVelocity * deltaSeconds;
        Pitch += (-0.9f - Pitch) * Ease(2f, deltaSeconds);
        ExtraRoll += 7f * deltaSeconds;

        if (FallTime >= maxSeconds || Position.Y <= floorY)
        {
            Destroy();
            return true;
        }

        return false;
    }

    /// <summary>Gone from the fight (blown up).</summary>
    public void Destroy()
    {
        State = FighterState.Destroyed;
        _fallVelocity = Vector3.Zero;
    }

    /// <summary>Pushes the nose up off the ground (a scrape) without other changes.</summary>
    public void PullUp(float groundY, float clearance)
    {
        Position = Position with { Y = MathF.Max(Position.Y, groundY + clearance) };
        Pitch = MathF.Max(Pitch, 0.35f);
    }

    /// <summary>Restores full health (a restart).</summary>
    public void Heal() => Health = MaxHealth;

    /// <summary>Frame-rate independent exponential ease factor.</summary>
    internal static float Ease(float rate, float deltaSeconds) => 1f - MathF.Exp(-rate * deltaSeconds);
}
