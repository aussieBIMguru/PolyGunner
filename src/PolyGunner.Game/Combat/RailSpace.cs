using System.Numerics;
using PolyGunner.Game.Flight;

namespace PolyGunner.Game.Combat;

/// <summary>
/// Combat runs in <b>rail space</b>: X is right and Y is up within the screen box (like
/// <see cref="PlayerShip.Offset"/>), and Z is distance along the rail. Enemies, shots, pickups
/// and debris all live here, so their motion reads the same on straights and curves. A shot that
/// "flies straight" follows the rail's gentle bends, which keeps aiming consistent with the reticles.
/// </summary>
public static class RailSpace
{
    /// <summary>The player's position in rail space.</summary>
    public static Vector3 Of(PlayerShip ship) => new(ship.Offset.X, ship.Offset.Y, ship.RailDistance);

    /// <summary>Converts a rail-space point to world space.</summary>
    public static Vector3 ToWorld(RailPath rail, Vector3 point) =>
        rail.Evaluate(point.Z).ToWorld(new Vector2(point.X, point.Y));

    /// <summary>Converts a rail-space direction to a world direction using <paramref name="frame"/>.</summary>
    public static Vector3 DirectionToWorld(in RailFrame frame, Vector3 direction) =>
        (frame.Right * direction.X) + (frame.Up * direction.Y) + (frame.Forward * direction.Z);

    /// <summary>
    /// Rail-space Y of the ground (world y = 0) at rail distance <paramref name="distance"/>.
    /// </summary>
    public static float GroundY(RailPath rail, float distance)
    {
        RailFrame frame = rail.Evaluate(distance);
        return -frame.Position.Y / MathF.Max(frame.Up.Y, 0.1f);
    }

    /// <summary>
    /// A rotation-and-translation matrix that points local -Z along <paramref name="forward"/>
    /// with local +Y as close to <paramref name="upHint"/> as possible (the same convention as ships).
    /// </summary>
    public static Matrix4x4 Orient(Vector3 position, Vector3 forward, Vector3 upHint)
    {
        forward = forward.LengthSquared() > 1e-8f ? Vector3.Normalize(forward) : -Vector3.UnitZ;
        Vector3 right = Vector3.Cross(forward, upHint);
        right = right.LengthSquared() > 1e-8f ? Vector3.Normalize(right) : Vector3.UnitX;
        Vector3 up = Vector3.Cross(right, forward);

        var frame = new RailFrame(position, forward, right, up);
        return frame.ToMatrix();
    }
}
