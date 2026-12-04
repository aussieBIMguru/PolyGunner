using System.Numerics;
using PolyGunner.Engine.Rendering;

namespace PolyGunner.Game.Flight;

/// <summary>
/// Behind-the-ship camera. Sits on the rail a little behind the ship, follows the ship's box offset
/// with lag (so movement reads as parallax), leans slightly into banks, widens FOV on boost and shakes on hits.
/// </summary>
public sealed class ChaseCamera
{
    private const float FollowDistance = 9f;
    private const float Height = 2.4f;
    private const float LookAhead = 14f;
    private const float OffsetFollow = 0.55f;
    private const float TargetFollow = 0.8f;
    private const float OffsetResponse = 5f;
    private const float LeanAmount = 0.12f;

    private const float BaseFov = 55f;
    private const float BoostFov = 66f;
    private const float BrakeFov = 48f;
    private const float FovResponse = 4f;

    private const float ShakeDecay = 6f;

    /// <summary>How quickly the camera turns to watch a crashing ship (per second).</summary>
    private const float CrashLookResponse = 3f;

    /// <summary>Extra distance the camera falls back while watching a crash.</summary>
    private const float CrashPullBack = 9f;

    private Vector2 _smoothedOffset;
    private float _shake;
    private float _time;
    private float _crashLook;

    /// <summary>The camera the scene renders with.</summary>
    public Camera Camera { get; } = new() { FieldOfViewDegrees = BaseFov, FarPlane = 600f };

    /// <summary>Kicks the camera (0..1-ish strength). Stacks up to 1.</summary>
    public void Shake(float strength) => _shake = MathF.Min(1f, _shake + strength);

    /// <summary>
    /// When true the camera stops where it is and just turns to watch the ship, so it can fly off into the distance
    /// (the end-of-level blast-off).
    /// </summary>
    public bool IsFrozen { get; set; }

    /// <summary>Moves the camera for this simulation step.</summary>
    public void Update(float deltaSeconds, RailPath rail, PlayerShip ship)
    {
        _time += deltaSeconds;

        if (IsFrozen)
        {
            Vector3 shipPosition = rail.Evaluate(ship.RailDistance).ToWorld(ship.Offset);
            Camera.Target += (shipPosition - Camera.Target) * (1f - MathF.Exp(-6f * deltaSeconds));
            return;
        }

        // While the ship is going down the camera holds its height (follows sideways only) and turns
        // to watch it hit the ground, rather than diving after it.
        bool crashing = !ship.IsFlying;
        Vector2 follow = crashing ? new Vector2(ship.Offset.X, _smoothedOffset.Y) : ship.Offset;
        _smoothedOffset += (follow - _smoothedOffset) * (1f - MathF.Exp(-OffsetResponse * deltaSeconds));
        _crashLook += ((crashing ? 1f : 0f) - _crashLook) * (1f - MathF.Exp(-CrashLookResponse * deltaSeconds));

        // Sample the rail behind the ship so the camera follows curves rather than cutting corners.
        // In a crash it also drops back, so the falling ship stays in the middle of the picture.
        RailFrame cameraFrame = rail.Evaluate(ship.RailDistance - FollowDistance - (_crashLook * CrashPullBack));
        RailFrame shipFrame = rail.Evaluate(ship.RailDistance);

        Vector3 position = cameraFrame.ToWorld(new Vector2(_smoothedOffset.X * OffsetFollow, (_smoothedOffset.Y * OffsetFollow) + Height));
        Vector3 target = shipFrame.ToWorld(_smoothedOffset * TargetFollow, LookAhead);
        target = Vector3.Lerp(target, shipFrame.ToWorld(ship.Offset), _crashLook);

        if (_shake > 0.001f)
        {
            float amount = _shake * _shake * 0.6f;
            position += (cameraFrame.Right * (MathF.Sin(_time * 71f) * amount)) +
                        (cameraFrame.Up * (MathF.Sin(_time * 53f + 1.3f) * amount));
            _shake *= MathF.Exp(-ShakeDecay * deltaSeconds);
        }

        // Lean with the bank (not the barrel roll - that would be nauseating).
        Vector3 up = Vector3.Normalize(cameraFrame.Up + (cameraFrame.Right * (-ship.BankRoll * LeanAmount)));

        float targetFov = ship.BoostMode switch
        {
            BoostMode.Boost => BoostFov,
            BoostMode.Brake => BrakeFov,
            _ => BaseFov,
        };

        Camera.Position = position;
        Camera.Target = target;
        Camera.Up = up;
        Camera.FieldOfViewDegrees += (targetFov - Camera.FieldOfViewDegrees) * (1f - MathF.Exp(-FovResponse * deltaSeconds));
    }

    /// <summary>Snaps to the ship with no smoothing (level start / respawn).</summary>
    public void Snap(RailPath rail, PlayerShip ship)
    {
        IsFrozen = false;
        _smoothedOffset = ship.Offset;
        _shake = 0f;
        _crashLook = 0f;
        Camera.FieldOfViewDegrees = BaseFov;
        Update(0f, rail, ship);
    }
}
