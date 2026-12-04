using System.Numerics;
using PolyGunner.Game.Flight;

namespace PolyGunner.Game.Enemies;

/// <summary>What a tailing fighter is doing.</summary>
public enum TailState
{
    /// <summary>Catching up from behind.</summary>
    Approach,

    /// <summary>Sitting on the player's tail, out of sight behind the camera, allowed to shoot.</summary>
    Tailing,

    /// <summary>The player braked: carried well ahead, exposed in the middle of the reticle lane.</summary>
    Overshot,

    /// <summary>Hit: breaking hard up or out to one side and jinking until it's out of the lane.</summary>
    VeerOff,

    /// <summary>Swinging back round to settle behind the player again.</summary>
    Reacquire,

    /// <summary>Gave up (or was shaken off): drops back and leaves.</summary>
    Disengage,
}

/// <summary>Every number that shapes a tail chaser. Distances are rail units, times seconds.</summary>
public sealed record TailTuning
{
    /// <summary>How far behind the player it likes to sit.</summary>
    public float TailDistance { get; init; } = 14f;

    /// <summary>Where a brake leaves it: this far ahead, in the middle of the lane (aim for 30–45).</summary>
    public float OvershootDistance { get; init; } = 38f;

    /// <summary>Counts as "in front" (the time-in-front clock runs) once at least this far ahead.</summary>
    public float InFrontThreshold { get; init; } = 25f;

    /// <summary>How long it stays exposed in front before dropping back.</summary>
    public float TimeInFront { get; init; } = 3.6f;

    /// <summary>Drift around the lane centre while exposed, so it isn't a static target (x, y amplitude).</summary>
    public Vector2 FrontDrift { get; init; } = new(2.5f, 1.2f);

    /// <summary>From a hit until it starts swinging back round.</summary>
    public float ReacquireDelay { get; init; } = 2.6f;

    /// <summary>Sideways speed of the break when hit.</summary>
    public float VeerSpeed { get; init; } = 16f;

    /// <summary>Total time engaged before it gives up and leaves.</summary>
    public float GiveUpTime { get; init; } = 22f;

    /// <summary>Further behind than this (the player boosted away) and it gives up.</summary>
    public float LoseDistance { get; init; } = 42f;

    /// <summary>Speed advantage while closing from behind.</summary>
    public float ApproachSpeed { get; init; } = 12f;

    /// <summary>Acceleration while closing in.</summary>
    public float ApproachAcceleration { get; init; } = 14f;

    /// <summary>Sluggish speed matching while tailing: a boost leaves it behind.</summary>
    public float TailAcceleration { get; init; } = 4f;

    /// <summary>Acceleration while being carried forward, and when settling in front.</summary>
    public float OvershootAcceleration { get; init; } = 16f;

    /// <summary>Acceleration while swinging back round.</summary>
    public float ReacquireAcceleration { get; init; } = 9f;

    /// <summary>Gain from distance error to speed correction, and its cap.</summary>
    public float DistanceGain { get; init; } = 0.8f;

    public float MaxCorrection { get; init; } = 10f;

    /// <summary>Lateral steering speed cap.</summary>
    public float LateralSpeed { get; init; } = 7f;

    /// <summary>Height above the player when passing level with it (so it doesn't fly through the ship).</summary>
    public float PassOverHeight { get; init; } = 3.5f;

    /// <summary>How far out of the lane counts as "left it" during a veer.</summary>
    public float LaneHalfWidth { get; init; } = 9f;
}

/// <summary>What the behaviour wants this step.</summary>
/// <param name="Velocity">Rail-space velocity to fly (x, y box speed; z rail speed).</param>
/// <param name="Target">Rail-space point it is steering toward.</param>
/// <param name="MayFire">True while it is allowed to shoot (on the tail).</param>
/// <param name="Entered">The state it switched into this step, if any.</param>
public readonly record struct TailOutput(Vector3 Velocity, Vector3 Target, bool MayFire, TailState? Entered);

/// <summary>What the behaviour needs to know each step.</summary>
/// <param name="Position">Its own rail-space position.</param>
/// <param name="Player">The player's rail-space position.</param>
/// <param name="PlayerSpeed">The player's rail speed.</param>
/// <param name="PlayerBoost">Whether the player is boosting, braking or cruising.</param>
/// <param name="WasHit">It took a hit this step that didn't kill it.</param>
public readonly record struct TailInput(Vector3 Position, Vector3 Player, float PlayerSpeed, BoostMode PlayerBoost, bool WasHit);

/// <summary>
/// A pure state machine for a fighter that hunts the player from behind:
/// <c>Approach → Tailing → Overshot → VeerOff → Reacquire → (Tailing | Disengage)</c>.
/// Braking while it's on your tail carries it well forward into your sights; hitting it makes it break away and
/// come back round. It works purely on positions and speeds relative to the player, so the same states can drive
/// free-flight dogfight pursuers later (BRIEF §12a).
/// </summary>
public sealed class TailBehaviour
{
    private float _speed = float.NaN;
    private float _stateTime;
    private float _engagedTime;
    private float _inFrontTime;
    private float _age;
    private Vector2 _veerDirection;

    /// <summary>Creates the behaviour.</summary>
    /// <param name="slot">Box offset from the player it holds while tailing (pairs sit side by side).</param>
    /// <param name="tuning">Numbers (defaults if null).</param>
    /// <param name="seed">Varies the drift and veer direction between fighters.</param>
    public TailBehaviour(Vector2 slot = default, TailTuning? tuning = null, int seed = 0)
    {
        Slot = slot;
        Tuning = tuning ?? new TailTuning();
        _age = seed * 1.37f;
    }

    public TailTuning Tuning { get; }

    /// <summary>Box offset held while tailing.</summary>
    public Vector2 Slot { get; }

    public TailState State { get; private set; } = TailState.Approach;

    /// <summary>Its own speed along the rail.</summary>
    public float Speed => float.IsNaN(_speed) ? 0f : _speed;

    /// <summary>Seconds in the current state.</summary>
    public float StateTime => _stateTime;

    /// <summary>Times it has been made to overshoot.</summary>
    public int Overshoots { get; private set; }

    /// <summary>Times it has been hit and veered off.</summary>
    public int Veers { get; private set; }

    /// <summary>
    /// Called on every state change with (from, to). A hook for comms barks: named rival pilots can taunt here.
    /// Null for now.
    /// </summary>
    public Action<TailState, TailState>? OnTransition { get; set; }

    /// <summary>Starts with a given speed (otherwise the player's speed plus the approach advantage).</summary>
    public void SetSpeed(float speed) => _speed = speed;

    /// <summary>Forces a state (tests, scripted moments).</summary>
    public void ForceState(TailState state) => Enter(state, out _);

    /// <summary>Advances one step.</summary>
    public TailOutput Update(float deltaSeconds, in TailInput input)
    {
        TailTuning t = Tuning;
        _age += deltaSeconds;
        _stateTime += deltaSeconds;
        if (State != TailState.Disengage)
        {
            _engagedTime += deltaSeconds;
        }

        if (float.IsNaN(_speed))
        {
            _speed = input.PlayerSpeed + t.ApproachSpeed;
        }

        TailState? entered = null;
        Vector3 relative = input.Position - input.Player;
        float ahead = relative.Z;
        float player = input.PlayerSpeed;

        // ---- Transitions -------------------------------------------------------------------------
        if (input.WasHit && State is not (TailState.Disengage or TailState.VeerOff))
        {
            Veers++;
            ChooseVeerDirection(relative);
            Enter(TailState.VeerOff, out entered);
        }
        else if (State != TailState.Disengage && _engagedTime > t.GiveUpTime && State is not TailState.Overshot)
        {
            Enter(TailState.Disengage, out entered);
        }
        else
        {
            switch (State)
            {
                case TailState.Approach:
                    if (ahead > -t.TailDistance - 2f)
                    {
                        Enter(TailState.Tailing, out entered);
                    }

                    break;

                case TailState.Tailing:
                    if (input.PlayerBoost == BoostMode.Brake)
                    {
                        Overshoots++;
                        _inFrontTime = 0f;
                        Enter(TailState.Overshot, out entered);
                    }
                    else if (ahead < -t.LoseDistance)
                    {
                        Enter(TailState.Disengage, out entered);
                    }

                    break;

                case TailState.Overshot:
                    if (ahead >= t.InFrontThreshold)
                    {
                        _inFrontTime += deltaSeconds;
                    }

                    if (_inFrontTime >= t.TimeInFront)
                    {
                        Enter(TailState.Reacquire, out entered);
                    }

                    break;

                case TailState.VeerOff:
                    if (_stateTime >= t.ReacquireDelay)
                    {
                        Enter(TailState.Reacquire, out entered);
                    }

                    break;

                case TailState.Reacquire:
                    Vector2 slotError = new Vector2(relative.X, relative.Y) - SlotOffset();
                    if (MathF.Abs(ahead + t.TailDistance) < 2.5f && slotError.Length() < 4f)
                    {
                        Enter(TailState.Tailing, out entered);
                    }
                    else if (ahead < -t.LoseDistance)
                    {
                        Enter(TailState.Disengage, out entered);
                    }

                    break;
            }
        }

        // ---- Speed along the rail -----------------------------------------------------------------
        float tailError = -t.TailDistance - ahead;
        (float desired, float acceleration) = State switch
        {
            TailState.Approach => (player + Math.Clamp(tailError * t.DistanceGain, -t.MaxCorrection, t.ApproachSpeed), t.ApproachAcceleration),
            TailState.Tailing => (player + Math.Clamp(tailError * t.DistanceGain, -t.MaxCorrection, t.MaxCorrection), t.TailAcceleration),
            TailState.Overshot => (player + Math.Clamp((t.OvershootDistance - ahead) * 1.2f, -15f, 30f), t.OvershootAcceleration),
            TailState.VeerOff => (player + Math.Clamp((ahead > 0f ? -6f : 0f) + (tailError * 0.2f), -10f, 6f), t.ReacquireAcceleration),
            TailState.Reacquire => (player + Math.Clamp(tailError * t.DistanceGain, -t.MaxCorrection * 1.5f, t.MaxCorrection), t.ReacquireAcceleration),
            _ => (player - 25f, t.TailAcceleration),
        };

        float change = Math.Clamp(desired - _speed, -acceleration * deltaSeconds, acceleration * deltaSeconds);
        _speed += change;

        // ---- Sideways ---------------------------------------------------------------------------------
        Vector2 playerBox = new(input.Player.X, input.Player.Y);
        Vector2 here = new(input.Position.X, input.Position.Y);
        Vector2 target;
        float lateralCap = t.LateralSpeed;

        switch (State)
        {
            case TailState.Overshot:
                // Middle of the reticle lane, drifting a little.
                target = playerBox + new Vector2(t.FrontDrift.X * MathF.Sin(_age * 1.3f), 0.8f + (t.FrontDrift.Y * MathF.Sin(_age * 1.9f)));
                lateralCap *= 1.4f;
                break;

            case TailState.VeerOff:
            {
                // Hard break away, with a jink on top.
                Vector2 jink = new Vector2(-_veerDirection.Y, _veerDirection.X) * (5f * MathF.Sin(_age * 9f));
                Vector2 velocity = (_veerDirection * t.VeerSpeed) + jink;
                Vector2 beyond = here + (velocity * 0.25f);
                if (Vector2.Distance(here, playerBox) > t.LaneHalfWidth * 1.6f)
                {
                    velocity *= 0.3f; // out of the lane: just loiter and jink
                }

                return new TailOutput(new Vector3(velocity, _speed), new Vector3(beyond, input.Position.Z), false, entered);
            }

            default:
                target = playerBox + SlotOffset();
                break;
        }

        // Pass over the top rather than through the ship: start climbing early when it's closing fast from behind.
        float closing = _speed - player;
        float climbFrom = closing > 4f ? -6f - (closing * 0.5f) : -6f;
        if (ahead > climbFrom && ahead < 6f)
        {
            target.Y = MathF.Max(target.Y, input.Player.Y + t.PassOverHeight);
            lateralCap *= 1.5f;
        }

        Vector2 lateral = (target - here) * 2f;
        if (lateral.Length() > lateralCap)
        {
            lateral = Vector2.Normalize(lateral) * lateralCap;
        }

        return new TailOutput(new Vector3(lateral, _speed), new Vector3(target, input.Player.Z), State == TailState.Tailing, entered);
    }

    private Vector2 SlotOffset() => Slot + new Vector2(0f, 1.5f);

    /// <summary>Break up, or out to whichever side is away from the player.</summary>
    private void ChooseVeerDirection(Vector3 relative)
    {
        Vector2 away = new(relative.X, relative.Y);
        if (away.LengthSquared() < 1f)
        {
            away = ((int)(_age * 10f) & 1) == 0 ? new Vector2(1f, 0.6f) : new Vector2(-1f, 0.6f);
        }

        away.Y = MathF.Max(away.Y, 0.3f); // never dive into the ground
        _veerDirection = Vector2.Normalize(away);
    }

    private void Enter(TailState next, out TailState? entered)
    {
        TailState previous = State;
        State = next;
        _stateTime = 0f;
        entered = next;
        OnTransition?.Invoke(previous, next);
    }
}
