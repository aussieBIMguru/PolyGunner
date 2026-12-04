using System.Numerics;

namespace PolyGunner.Game.Dogfight;

/// <summary>
/// The volume a dogfight happens in: a cylinder of <see cref="Radius"/> around the origin between <see cref="Floor"/>
/// and <see cref="Ceiling"/>, over the ground (y = 0) on a planet. Pure geometry.
/// </summary>
/// <param name="Radius">Horizontal radius around the origin.</param>
/// <param name="Floor">Lowest altitude before the turn-around (or AI pull-up).</param>
/// <param name="Ceiling">Highest altitude.</param>
/// <param name="HasGround">True over a planet: there is solid ground at y = 0.</param>
public readonly record struct ArenaBounds(float Radius, float Floor, float Ceiling, bool HasGround)
{
    /// <summary>The arena for a level: over the ground, or in open space.</summary>
    public static ArenaBounds For(DogfightTuning tuning, bool hasGround) => hasGround
        ? new ArenaBounds(tuning.ArenaRadius, tuning.GroundFloor, tuning.GroundCeiling, true)
        : new ArenaBounds(tuning.ArenaRadius, tuning.SpaceFloor, tuning.SpaceCeiling, false);

    /// <summary>The middle of the arena: the origin at mid altitude.</summary>
    public Vector3 Centre => new(0f, (Floor + Ceiling) * 0.5f, 0f);

    /// <summary>Height of the ground, or negative infinity in space.</summary>
    public float GroundY => HasGround ? 0f : float.NegativeInfinity;

    /// <summary>Horizontal distance from the arena's axis.</summary>
    public static float HorizontalDistance(Vector3 position) => new Vector2(position.X, position.Z).Length();

    /// <summary>True if <paramref name="position"/> is inside the arena, shrunk by <paramref name="margin"/>.</summary>
    public bool Contains(Vector3 position, float margin = 0f) =>
        HorizontalDistance(position) <= Radius - margin &&
        position.Y >= Floor + margin * 0.25f &&
        position.Y <= Ceiling - margin * 0.25f;

    /// <summary>
    /// True if a ship at <paramref name="position"/> heading along <paramref name="forward"/> is past an edge (shrunk by
    /// <paramref name="margin"/>) and still flying further out through it: time to turn round.
    /// </summary>
    public bool IsLeaving(Vector3 position, Vector3 forward, float margin = 0f) => OutwardThrough(position, forward, margin) is not null;

    /// <summary>
    /// The outward normal of the edge a ship is crossing (past it and moving outward), or null if it isn't.
    /// Floor and ceiling use a quarter of the margin (the arena is much wider than it is tall).
    /// </summary>
    public Vector3? OutwardThrough(Vector3 position, Vector3 forward, float margin = 0f)
    {
        float horizontal = HorizontalDistance(position);
        if (horizontal > Radius - margin && horizontal > 1e-3f)
        {
            Vector3 outward = new(position.X / horizontal, 0f, position.Z / horizontal);
            if (Vector3.Dot(forward, outward) > 0f)
            {
                return outward;
            }
        }

        if (position.Y < Floor + margin * 0.25f && forward.Y < 0.05f)
        {
            return -Vector3.UnitY;
        }

        if (position.Y > Ceiling - margin * 0.25f && forward.Y > -0.05f)
        {
            return Vector3.UnitY;
        }

        return null;
    }

    /// <summary>Direction back toward the middle of the arena from <paramref name="position"/>.</summary>
    public Vector3 Inward(Vector3 position)
    {
        Vector3 toCentre = Centre - position;
        return toCentre.LengthSquared() > 1e-6f ? Vector3.Normalize(toCentre) : -Vector3.UnitZ;
    }
}
