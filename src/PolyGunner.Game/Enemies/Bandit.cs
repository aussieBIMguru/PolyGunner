using System.Numerics;
using PolyGunner.Game.Combat;

namespace PolyGunner.Game.Enemies;

/// <summary>
/// An enemy fighter in a crew event: either running from a wingmate or chasing one. It has no plan
/// of its own: the squadron moves its <see cref="Goal"/> every step and tells it what to shoot at.
/// It is still an ordinary enemy, so the player's shots and rams work on it as usual.
/// </summary>
public sealed class Bandit : Enemy
{
    private const float SteerGain = 2.5f;
    private const float SteerResponse = 4f;
    private const float ShotSpeed = 45f;
    private const float FleeAhead = 260f;

    private float _fireTimer;

    /// <summary>Creates a bandit.</summary>
    /// <param name="position">Rail-space start.</param>
    /// <param name="velocity">Starting rail-space velocity.</param>
    /// <param name="health">Hits to destroy.</param>
    public Bandit(Vector3 position, Vector3 velocity, int health = 2)
        : base(EnemyKind.Bandit, position, health, radius: 1.4f)
    {
        Velocity = velocity;
    }

    /// <summary>Rail-space point it steers toward.</summary>
    public Vector3 Goal { get; set; }

    /// <summary>The goal's own velocity, so it can keep pace with a moving goal rather than lag behind it.</summary>
    public Vector3 GoalVelocity { get; set; }

    /// <summary>Something to shoot at (a wingmate), or null to hold fire.</summary>
    public Vector3? ShootAt { get; set; }

    /// <summary>Seconds between shots while <see cref="ShootAt"/> is set.</summary>
    public float FireInterval { get; set; } = 1f;

    /// <summary>True once it has broken off; it climbs away and leaves play.</summary>
    public bool IsFleeing { get; private set; }

    /// <summary>
    /// When true, a hit that doesn't kill it makes it break away hard (the same veer-off as a tail chaser), then
    /// swing back into its goal. Rescue-event pursuers do this.
    /// </summary>
    public bool VeersWhenHit { get; init; }

    /// <summary>True while it is breaking away after a hit.</summary>
    public bool IsVeering => _veer is { State: TailState.VeerOff };

    private TailBehaviour? _veer;

    /// <inheritdoc />
    public override bool FacesTravel => true;

    /// <inheritdoc />
    public override float ExplosionSize => 2f;

    /// <summary>Breaks off: climbs, accelerates away and leaves play once well ahead.</summary>
    public void Flee()
    {
        IsFleeing = true;
        ShootAt = null;
    }

    /// <summary>Delays the next shot (to stagger a pair of pursuers).</summary>
    public void HoldFire(float seconds) => _fireTimer = seconds;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        if (IsFleeing)
        {
            Goal = new Vector3(Position.X * 1.02f, Position.Y + 20f, context.PlayerPosition.Z + FleeAhead + 40f);
            GoalVelocity = new Vector3(0f, 0f, context.PlayerSpeed + 40f);

            if (context.AheadOfPlayer(Position) > FleeAhead)
            {
                Leave();
            }
        }

        if (VeersWhenHit && !IsFleeing && UpdateVeer(deltaSeconds, context))
        {
            return; // breaking away: no goal steering, no shooting
        }

        Vector3 desired = ((Goal - Position) * SteerGain) + GoalVelocity;
        Velocity += (desired - Velocity) * (1f - MathF.Exp(-SteerResponse * deltaSeconds));

        // Bank into turns.
        float lateral = Velocity.X - GoalVelocity.X;
        Roll = -Math.Clamp(lateral / 15f, -1f, 1f) * 1.1f;

        FireAtTarget(deltaSeconds, context);
    }

    /// <summary>Runs the veer-off after a hit. Returns true while it's in control of the bandit.</summary>
    private bool UpdateVeer(float deltaSeconds, EnemyContext context)
    {
        if (WasHit && _veer is null)
        {
            _veer = new TailBehaviour(seed: (int)(Age * 100f));
            _veer.SetSpeed(Velocity.Z);
            _veer.ForceState(TailState.Tailing);
        }

        if (_veer is null)
        {
            return false;
        }

        var input = new TailInput(Position, context.PlayerPosition, context.PlayerSpeed, context.PlayerBoost, WasHit);
        TailOutput output = _veer.Update(deltaSeconds, input);
        if (_veer.State != TailState.VeerOff)
        {
            _veer = null; // re-acquire: back to chasing its goal
            return false;
        }

        Velocity = new Vector3(output.Velocity.X, output.Velocity.Y, MathF.Max(output.Velocity.Z, GoalVelocity.Z * 0.8f));
        Roll = -Math.Clamp(output.Velocity.X / 15f, -1f, 1f) * 1.2f;
        return true;
    }

    private void FireAtTarget(float deltaSeconds, EnemyContext context)
    {
        if (ShootAt is { } target)
        {
            _fireTimer -= deltaSeconds;
            if (_fireTimer <= 0f)
            {
                _fireTimer = FireInterval;
                Vector3 toTarget = target - Position;
                if (toTarget.LengthSquared() > 1f)
                {
                    context.FireAbsolute(Position, (Vector3.Normalize(toTarget) * ShotSpeed) + Velocity);
                }
            }
        }
    }
}
