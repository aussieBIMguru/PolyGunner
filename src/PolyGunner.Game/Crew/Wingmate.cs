using System.Numerics;

namespace PolyGunner.Game.Crew;

/// <summary>
/// A wingmate's ship and status. Wingmates are off-screen most of the time; during a crew event the
/// <see cref="Squadron"/> brings one into view and steers it by moving <see cref="Goal"/>.
/// Position and velocity are in rail space, like everything in combat.
/// </summary>
public sealed class Wingmate
{
    /// <summary>Hits a wingmate can take before pulling out for the rest of the run.</summary>
    public const int MaxHealth = 4;

    private const float SteerGain = 2.5f;
    private const float SteerResponse = 4f;

    /// <summary>Creates a wingmate at full health, off-screen.</summary>
    public Wingmate(PilotId member)
    {
        Member = member;
        Health = MaxHealth;
    }

    public PilotId Member { get; }

    /// <summary>Hidden health, drained by unanswered calls for help.</summary>
    public int Health { get; private set; }

    /// <summary>True once shot out of the fight. They stay gone for the rest of the run.</summary>
    public bool IsOut => Health <= 0;

    /// <summary>True while flying in view (drawn and steered).</summary>
    public bool IsOnScreen { get; private set; }

    /// <summary>Enemies this wingmate has shot down.</summary>
    public int Kills { get; set; }

    public Vector3 Position { get; set; }

    public Vector3 Velocity { get; set; }

    /// <summary>Rail-space point it steers toward.</summary>
    public Vector3 Goal { get; set; }

    /// <summary>The goal's own velocity, so it holds pace with a moving goal.</summary>
    public Vector3 GoalVelocity { get; set; }

    /// <summary>Visual bank (radians, right = negative), from sideways motion.</summary>
    public float Roll { get; private set; }

    /// <summary>1 on a hit, fading to 0 (the scene flashes the ship white).</summary>
    public float HitFlash { get; private set; }

    /// <summary>True while it's going down after pulling out (drawn trailing sparks, then removed).</summary>
    public bool IsFalling { get; private set; }

    /// <summary>Brings the ship into view at <paramref name="position"/>.</summary>
    public void Appear(Vector3 position, Vector3 velocity)
    {
        IsOnScreen = true;
        IsFalling = false;
        Position = position;
        Velocity = velocity;
        Goal = position;
        GoalVelocity = velocity;
    }

    /// <summary>Takes the ship out of view (flown off, or the event ended).</summary>
    public void Disappear()
    {
        IsOnScreen = false;
        IsFalling = false;
    }

    /// <summary>True once the mission is won: hits no longer land.</summary>
    public bool IsInvulnerable { get; set; }

    /// <summary>Takes a hit. Returns true if that was the last of its health.</summary>
    public bool TakeHit()
    {
        if (IsOut || IsInvulnerable)
        {
            return false;
        }

        Health--;
        HitFlash = 1f;
        if (IsOut)
        {
            IsFalling = true;
        }

        return IsOut;
    }

    /// <summary>Full health and off-screen (new run).</summary>
    public void Reset()
    {
        Health = MaxHealth;
        Kills = 0;
        Disappear();
        HitFlash = 0f;
        IsInvulnerable = false;
    }

    /// <summary>Carries health over from earlier in the run (0 = already lost).</summary>
    public void Restore(int health)
    {
        Reset();
        Health = Math.Clamp(health, 0, MaxHealth);
    }

    /// <summary>Steers toward the goal (or drops away if going down) and moves.</summary>
    public void Update(float deltaSeconds)
    {
        HitFlash = MathF.Max(0f, HitFlash - (deltaSeconds * 6f));
        if (!IsOnScreen)
        {
            return;
        }

        if (IsFalling)
        {
            // Trailing away: lose height, fall behind, roll over.
            Velocity = new Vector3(Velocity.X * 0.99f, Velocity.Y - (12f * deltaSeconds), Velocity.Z - (8f * deltaSeconds));
            Roll += 3f * deltaSeconds;
        }
        else
        {
            Vector3 desired = ((Goal - Position) * SteerGain) + GoalVelocity;
            Velocity += (desired - Velocity) * (1f - MathF.Exp(-SteerResponse * deltaSeconds));

            float lateral = Velocity.X - GoalVelocity.X;
            float targetRoll = -Math.Clamp(lateral / 15f, -1f, 1f) * 1.1f;
            Roll += (targetRoll - Roll) * (1f - MathF.Exp(-6f * deltaSeconds));
        }

        Position += Velocity * deltaSeconds;
    }
}
