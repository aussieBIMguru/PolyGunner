using System.Numerics;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Flight;

namespace PolyGunner.Game.Crew;

/// <summary>
/// The end of a level: the fighting stops, the wingmates still flying swing in and form up on the player, the lead
/// calls for reports and each wingmate gives their status, then the lead takes them home and the whole squad lights
/// the boosters and blasts off into the distance. Pure: the scene feeds the autopilot's controls to the ship, freezes
/// the camera when <see cref="IsBlastingOff"/> turns true, and ends the level when <see cref="IsFinished"/>.
/// </summary>
public sealed class VictoryOutro
{
    /// <summary>Seconds of boosting away before the level ends.</summary>
    public const float BlastOffSeconds = 3.2f;

    /// <summary>Longest the reports can take before the squad goes anyway.</summary>
    public const float MaxTalkSeconds = 14f;

    private const float MinFormUpSeconds = 3f;

    /// <summary>Formation slots relative to the player (right, up, ahead), in squad order.</summary>
    private static readonly Vector3[] _slots = [new(-7f, -1.5f, -3f), new(7f, -1.5f, -3f), new(0f, 3.5f, -7f)];

    private readonly Dictionary<PilotId, Vector3> _slotOf = [];
    private float _blastTime;

    /// <summary>Stands the squad down, brings the wingmates in and starts the reports.</summary>
    public VictoryOutro(Squadron squad, PlayerShip ship)
    {
        squad.StandDown();
        Vector3 player = RailSpace.Of(ship);

        int slot = 0;
        var lines = new List<(PilotId, CrewCue)>();
        foreach (Wingmate wingmate in squad.Wingmates)
        {
            if (wingmate.IsOut)
            {
                continue;
            }

            Vector3 offset = _slots[slot++ % _slots.Length];
            _slotOf[wingmate.Member] = offset;
            if (!wingmate.IsOnScreen || wingmate.IsFalling)
            {
                // Swing in from behind and below, catching up fast.
                wingmate.Appear(player + offset + new Vector3(offset.X * 0.6f, -6f, -45f), new Vector3(0f, 0f, ship.Speed + 25f));
            }

            lines.Add((wingmate.Member, wingmate.Health >= Wingmate.MaxHealth ? CrewCue.StatusGood : CrewCue.StatusDamaged));
        }

        lines.Add((squad.Lead, CrewCue.HeadHome));
        squad.Say(squad.Lead, CrewCue.Victory, CommsPriority.Critical);
        squad.QueueLines(lines);
    }

    /// <summary>Seconds since it started.</summary>
    public float Time { get; private set; }

    /// <summary>True once the squad is boosting away.</summary>
    public bool IsBlastingOff { get; private set; }

    /// <summary>True once they're gone: the level is over.</summary>
    public bool IsFinished => IsBlastingOff && _blastTime >= BlastOffSeconds;

    /// <summary>The wingmates flying in formation.</summary>
    public int InFormation => _slotOf.Count;

    /// <summary>Advances the outro and steers the wingmates. Call before the squad's own update.</summary>
    public void Update(float deltaSeconds, PlayerShip ship, Squadron squad)
    {
        Time += deltaSeconds;
        if (IsBlastingOff)
        {
            _blastTime += deltaSeconds;
        }
        else if (Time >= MinFormUpSeconds && (Time >= MaxTalkSeconds || DoneTalking(squad)))
        {
            IsBlastingOff = true;
        }

        Vector3 player = RailSpace.Of(ship);
        foreach (Wingmate wingmate in squad.Wingmates)
        {
            if (!_slotOf.TryGetValue(wingmate.Member, out Vector3 offset) || !wingmate.IsOnScreen || wingmate.IsFalling)
            {
                continue;
            }

            // In formation; on blast-off they surge ahead (each a beat apart) and pull away into the distance.
            float surge = IsBlastingOff ? MathF.Max(0f, _blastTime - (0.25f * Array.IndexOf(_slots, offset))) : 0f;
            wingmate.Goal = player + offset + new Vector3(0f, surge * 2f, surge * surge * 14f);
            wingmate.GoalVelocity = new Vector3(0f, 0f, ship.Speed + (surge * 30f));
        }
    }

    /// <summary>
    /// The autopilot: ease into the middle of the screen, then hold boost. The player's own stick is ignored.
    /// </summary>
    public FlightControls Controls(PlayerShip ship)
    {
        var target = new Vector2(0f, 1.5f);
        Vector2 toward = target - ship.Offset;
        Vector2 move = toward.LengthSquared() > 0.25f ? Vector2.Normalize(toward) * MathF.Min(1f, toward.Length() * 0.3f) : Vector2.Zero;
        return new FlightControls(move, Boost: IsBlastingOff, Brake: false, false, false, false, false);
    }

    /// <summary>All the reports are in and the lead's last line is on screen in full.</summary>
    private static bool DoneTalking(Squadron squad) =>
        !squad.IsRollCallActive && squad.Comms.QueuedCount == 0 && (squad.Comms.Current is null || squad.Comms.IsHolding);
}
