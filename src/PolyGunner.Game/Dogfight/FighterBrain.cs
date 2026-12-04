using System.Numerics;

namespace PolyGunner.Game.Dogfight;

/// <summary>What an AI fighter is doing right now (for the HUD, comms and tests).</summary>
public enum BrainMode
{
    /// <summary>Nobody left to fight: circling the middle.</summary>
    Idle,

    /// <summary>Chasing its target to get on its tail.</summary>
    Pursue,

    /// <summary>Something is on its tail: breaking hard to shake it.</summary>
    Evade,

    /// <summary>Too near the edge, floor or ceiling: heading back in.</summary>
    ReturnToArena,
}

/// <summary>
/// The shared dogfight AI, flown by wingmates and rival aces alike: pick a target on the other side, chase it onto its
/// tail, fire when lined up and in range, break hard when something sits on its own tail, and keep inside the arena.
/// Aces favour the player (up to a limit), so the lead is always under some pressure. Pure; one per AI fighter.
/// </summary>
public sealed class FighterBrain
{
    private readonly DogfightTuning _tuning;
    private readonly Random _random;
    private float _retargetTimer;
    private float _evadeTime;
    private float _evadeCooldown;
    private float _evadeTurn;
    private float _evadeClimb;
    private float _scrambleTime;
    private float _scrambleTurn;
    private float _scrambleClimb;

    /// <summary>Creates a brain for <paramref name="self"/>.</summary>
    public FighterBrain(Fighter self, DogfightTuning tuning, Random random)
    {
        Self = self;
        _tuning = tuning;
        _random = random;
    }

    /// <summary>The fighter it flies.</summary>
    public Fighter Self { get; }

    /// <summary>Who it's after, if anyone.</summary>
    public Fighter? Target { get; private set; }

    /// <summary>What it did last step.</summary>
    public BrainMode Mode { get; private set; } = BrainMode.Idle;

    /// <summary>Seconds between shots for this fighter's side.</summary>
    public float FireInterval => Self.Side == FighterSide.Rivals ? _tuning.AceFireInterval : _tuning.WingmateFireInterval;

    /// <summary>Speed of this fighter's shots (its own speed plus the AI laser speed).</summary>
    public float ShotSpeed => Self.Speed + _tuning.AiShotSpeed;

    /// <summary>Forgets the target and timers (a restart).</summary>
    public void Reset()
    {
        Target = null;
        Mode = BrainMode.Idle;
        _retargetTimer = 0f;
        _evadeTime = 0f;
        _evadeCooldown = 0f;
        _scrambleTime = 0f;
    }

    /// <summary>True while it's still breaking away at the start of the fight.</summary>
    public bool IsScrambling => _scrambleTime > 0f;

    /// <summary>
    /// The opening break: for <paramref name="seconds"/> it boosts away turning <paramref name="turn"/> and climbing
    /// <paramref name="climb"/> (each -1..1), ignoring everything but the arena edge, then picks a fight.
    /// </summary>
    public void Scramble(float seconds, float turn, float climb)
    {
        _scrambleTime = seconds;
        _scrambleTurn = turn;
        _scrambleClimb = climb;
    }

    /// <summary>Makes <paramref name="target"/> the target now (tests, scripted moments); ends any opening scramble.</summary>
    public void SetTarget(Fighter? target)
    {
        _scrambleTime = 0f;
        AssignTarget(target);
    }

    private void AssignTarget(Fighter? target)
    {
        Target = target;
        _retargetTimer = _tuning.RetargetMin + (_random.NextSingle() * (_tuning.RetargetMax - _tuning.RetargetMin));
    }

    /// <summary>
    /// Decides this step's steering and whether to shoot.
    /// </summary>
    /// <param name="deltaSeconds">Step length.</param>
    /// <param name="fighters">Everyone in the fight.</param>
    /// <param name="arena">The arena.</param>
    /// <param name="acesOnPlayer">How many other aces are already hunting the player.</param>
    /// <param name="holdFire">True to steer but not shoot (the opening pass).</param>
    /// <param name="fireDirection">Unit direction to fire along this step, or null to hold fire.</param>
    public FighterInput Think(float deltaSeconds, IReadOnlyList<Fighter> fighters, ArenaBounds arena, int acesOnPlayer, bool holdFire,
        out Vector3? fireDirection)
    {
        fireDirection = null;
        _retargetTimer -= deltaSeconds;
        _evadeCooldown -= deltaSeconds;
        if (Target is null || !Target.IsFlying || _retargetTimer <= 0f)
        {
            ChooseTarget(fighters, acesOnPlayer);
        }

        // ---- Keep inside the arena (always first) ---------------------------------------------------
        if (arena.OutwardThrough(Self.Position, Self.Forward, _tuning.EdgeMargin) is not null || TooLow(arena))
        {
            Mode = BrainMode.ReturnToArena;
            _evadeTime = 0f;
            Vector3 inward = arena.Inward(Self.Position);
            if (TooLow(arena))
            {
                inward = Vector3.Normalize(inward + new Vector3(0f, 1.5f, 0f));
            }

            return DogfightGeometry.SteerToward(Self, inward, _tuning.AiCruiseSpeed, 1.2f);
        }

        // ---- The opening scramble: break formation before the squads meet -------------------------------
        if (_scrambleTime > 0f)
        {
            _scrambleTime -= deltaSeconds;
            Mode = BrainMode.Evade;
            return new FighterInput(_scrambleTurn, _scrambleClimb, _tuning.AiBoostSpeed, 1.15f);
        }

        // ---- Something on our tail: break hard for a moment ------------------------------------------
        bool tailed = fighters.Any(f => f.Side != Self.Side && DogfightGeometry.IsOnTail(f, Self, _tuning.TailRange));
        if (_evadeTime <= 0f && tailed && _evadeCooldown <= 0f && _random.NextSingle() < _tuning.EvadeChancePerSecond * deltaSeconds)
        {
            _evadeTime = _tuning.EvadeMinSeconds + (_random.NextSingle() * (_tuning.EvadeMaxSeconds - _tuning.EvadeMinSeconds));
            _evadeTurn = _random.Next(2) == 0 ? -1f : 1f;
            _evadeClimb = (_random.NextSingle() * 1.4f) - 0.7f;
        }

        if (_evadeTime > 0f)
        {
            _evadeTime -= deltaSeconds;
            if (_evadeTime <= 0f)
            {
                _evadeCooldown = _tuning.EvadeCooldown;
            }

            Mode = BrainMode.Evade;
            return new FighterInput(_evadeTurn, _evadeClimb, _tuning.AiBoostSpeed, 1.15f);
        }

        // ---- Nobody to fight: circle the middle --------------------------------------------------------
        if (Target is not { } target)
        {
            Mode = BrainMode.Idle;
            Vector3 toCentre = arena.Centre - Self.Position;
            return toCentre.Length() > arena.Radius * 0.4f
                ? DogfightGeometry.SteerToward(Self, Vector3.Normalize(toCentre), _tuning.AiCruiseSpeed)
                : new FighterInput(0.35f, -Self.Pitch, _tuning.AiCruiseSpeed);
        }

        // ---- Pursue: point at where the target will be, match its speed once close ---------------------
        Mode = BrainMode.Pursue;
        Vector3 lead = DogfightGeometry.LeadPoint(Self.Position, ShotSpeed, target);
        Vector3 toLead = lead - Self.Position;
        float distance = toLead.Length();
        Vector3 aim = distance > 1e-3f ? toLead / distance : Self.Forward;

        float ahead = Vector3.Dot(Self.Forward, aim);
        float speed = distance > 220f
            ? _tuning.AiBoostSpeed
            : distance < 45f && ahead > 0.7f
                ? MathF.Max(_tuning.AiBrakeSpeed, target.Speed - 6f)
                : _tuning.AiCruiseSpeed;

        FighterInput input = DogfightGeometry.SteerToward(Self, aim, speed);
        if (Self.Position.Y < arena.Floor + 15f)
        {
            input = input with { Climb = MathF.Max(input.Climb, 0.6f) };
        }

        // ---- Fire when lined up and in range (but not head-on: the AI fights for the tail) -----------------
        bool headOn = Vector3.Dot(target.Forward, aim) < -0.5f;
        if (!holdFire && !headOn && Self.GunCooldown <= 0f && distance <= _tuning.AiFireRange &&
            DogfightGeometry.AngleBetween(Self.Forward, aim) <= _tuning.AiFireCone)
        {
            fireDirection = Spread(aim);
            Self.GunCooldown = FireInterval * (0.85f + (_random.NextSingle() * 0.3f));
        }

        return input;
    }

    /// <summary>
    /// Picks the best target on the other side: near, and near the nose. Aces favour the player unless enough of
    /// them already are; a fighter sticks with its current target a little.
    /// </summary>
    private void ChooseTarget(IReadOnlyList<Fighter> fighters, int acesOnPlayer)
    {
        Fighter? best = null;
        Fighter? crowded = null;
        float bestScore = float.MaxValue;

        foreach (Fighter candidate in fighters)
        {
            if (candidate.Side == Self.Side || !candidate.IsFlying)
            {
                continue;
            }

            Vector3 offset = candidate.Position - Self.Position;
            float distance = MathF.Max(offset.Length(), 1f);
            float offNose = DogfightGeometry.AngleBetween(Self.Forward, offset / distance) / MathF.PI;
            float score = distance * (1f + offNose);

            if (Self.Side == FighterSide.Rivals && candidate.IsPlayer)
            {
                // Enough aces on the lead already: go for a wingmate, unless the lead is all that's left.
                if (acesOnPlayer >= _tuning.MaxAcesOnPlayer && Target != candidate)
                {
                    crowded = candidate;
                    continue;
                }

                score *= _tuning.AcePlayerPreference;
            }

            if (candidate == Target)
            {
                score *= 0.8f;
            }

            if (score < bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        AssignTarget(best ?? crowded);
    }

    private bool TooLow(ArenaBounds arena) => arena.HasGround && Self.Position.Y < arena.Floor * 0.6f;

    /// <summary>A little random error on a shot, so AI fire isn't laser-perfect.</summary>
    private Vector3 Spread(Vector3 direction)
    {
        float s = _tuning.AiSpread;
        Vector3 jitter = new(((_random.NextSingle() * 2f) - 1f) * s, ((_random.NextSingle() * 2f) - 1f) * s, ((_random.NextSingle() * 2f) - 1f) * s);
        return Vector3.Normalize(direction + jitter);
    }
}
