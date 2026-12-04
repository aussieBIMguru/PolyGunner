using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Flight;

namespace PolyGunner.Game.Dogfight;

/// <summary>
/// The free-flight chase camera: sits behind and above the player's fighter, follows with a little lag (so turns swing
/// the view round), leans with the bank, widens on boost and shakes on hits. While the ship goes down it stops
/// following and watches the wreck.
/// </summary>
public sealed class DogfightCamera
{
    private const float FollowDistance = 10f;
    private const float Height = 2.8f;
    private const float LookAhead = 18f;
    private const float PositionResponse = 7f;
    private const float LookResponse = 10f;
    private const float LeanAmount = 0.15f;

    private const float BaseFov = 58f;
    private const float BoostFov = 68f;
    private const float BrakeFov = 50f;
    private const float FovResponse = 4f;
    private const float ShakeDecay = 6f;

    private Vector3 _position;
    private Vector3 _target;
    private float _shake;
    private float _time;

    /// <summary>The camera the scene renders with (a far plane that reaches across the arena).</summary>
    public Camera Camera { get; } = new() { FieldOfViewDegrees = BaseFov, FarPlane = 1200f, NearPlane = 0.3f };

    /// <summary>Kicks the camera (0..1-ish strength). Stacks up to 1.</summary>
    public void Shake(float strength) => _shake = MathF.Min(1f, _shake + strength);

    /// <summary>Moves the camera for this simulation step.</summary>
    public void Update(float deltaSeconds, Fighter ship, BoostMode boost)
    {
        _time += deltaSeconds;
        bool flying = ship.IsFlying;

        if (flying)
        {
            // Carried along with the ship first, so the lag is only in the turns, not in the speed.
            (Vector3 position, Vector3 target) = Ideal(ship);
            _position += ship.Velocity * deltaSeconds;
            _target += ship.Velocity * deltaSeconds;
            _position += (position - _position) * Fighter.Ease(PositionResponse, deltaSeconds);
            _target += (target - _target) * Fighter.Ease(LookResponse, deltaSeconds);
        }
        else
        {
            // Hold position and watch the wreck fall away.
            _target += (ship.Position - _target) * Fighter.Ease(3f, deltaSeconds);
        }

        Vector3 shaken = _position;
        if (_shake > 0.001f)
        {
            float amount = _shake * _shake * 0.6f;
            shaken += new Vector3(MathF.Sin(_time * 71f), MathF.Sin((_time * 53f) + 1.3f), 0f) * amount;
            _shake *= MathF.Exp(-ShakeDecay * deltaSeconds);
        }

        Vector3 forward = _target - shaken;
        forward = forward.LengthSquared() > 1e-6f ? Vector3.Normalize(forward) : ship.Forward;
        Vector3 right = Vector3.Cross(forward, Vector3.UnitY);
        right = right.LengthSquared() > 1e-6f ? Vector3.Normalize(right) : Vector3.UnitX;
        float lean = flying ? -ship.BankRoll * LeanAmount : 0f;

        float targetFov = boost switch
        {
            BoostMode.Boost => BoostFov,
            BoostMode.Brake => BrakeFov,
            _ => BaseFov,
        };

        Camera.Position = shaken;
        Camera.Target = _target;
        Camera.Up = Vector3.Normalize(Vector3.UnitY + (right * lean));
        Camera.FieldOfViewDegrees += (targetFov - Camera.FieldOfViewDegrees) * Fighter.Ease(FovResponse, deltaSeconds);
    }

    /// <summary>Snaps straight behind the ship (level start, respawn).</summary>
    public void Snap(Fighter ship)
    {
        (_position, _target) = Ideal(ship);
        _shake = 0f;
        Camera.FieldOfViewDegrees = BaseFov;
        Update(0f, ship, BoostMode.Cruise);
    }

    /// <summary>Where the camera wants to be: behind the nose and up a little, looking ahead of the ship.</summary>
    private static (Vector3 Position, Vector3 Target) Ideal(Fighter ship)
    {
        Vector3 forward = ship.Forward;
        return (ship.Position - (forward * FollowDistance) + (Vector3.UnitY * Height), ship.Position + (forward * LookAhead));
    }
}
