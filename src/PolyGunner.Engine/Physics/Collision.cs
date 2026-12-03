using System.Numerics;

namespace PolyGunner.Engine.Physics;

/// <summary>An axis-aligned box in some local space.</summary>
public readonly record struct Box3(Vector3 Min, Vector3 Max)
{
    /// <summary>Returns this box with min/max multiplied component-wise by <paramref name="scale"/>.</summary>
    public Box3 Scaled(Vector3 scale) => new(Min * scale, Max * scale);
}

/// <summary>Result of a collision test.</summary>
/// <param name="Normal">World-space unit normal pointing from the obstacle toward the sphere.</param>
/// <param name="Penetration">How far the sphere overlaps, along <paramref name="Normal"/>.</param>
public readonly record struct CollisionHit(Vector3 Normal, float Penetration);

/// <summary>Small, allocation-free collision queries for gameplay.</summary>
public static class Collision
{
    private const float InsideEpsilon = 1e-5f;

    /// <summary>
    /// Tests a sphere against an axis-aligned box that has been scaled, rotated about Y and translated.
    /// </summary>
    /// <param name="centre">Sphere centre in world space.</param>
    /// <param name="radius">Sphere radius.</param>
    /// <param name="localBox">Box in the object's unscaled local space.</param>
    /// <param name="scale">Object scale (applied before rotation).</param>
    /// <param name="yaw">Rotation about +Y in radians (System.Numerics convention).</param>
    /// <param name="position">Object position in world space.</param>
    /// <param name="hit">Normal and penetration when overlapping.</param>
    public static bool SphereVsYawedBox(
        Vector3 centre, float radius, Box3 localBox, Vector3 scale, float yaw, Vector3 position, out CollisionHit hit)
    {
        Quaternion rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw);
        Vector3 local = Vector3.Transform(centre - position, Quaternion.Conjugate(rotation));
        Box3 box = localBox.Scaled(scale);

        if (!SphereVsAabb(local, radius, box, out CollisionHit localHit))
        {
            hit = default;
            return false;
        }

        hit = localHit with { Normal = Vector3.Transform(localHit.Normal, rotation) };
        return true;
    }

    /// <summary>
    /// Swept test: does a sphere of <paramref name="radius"/> moving from <paramref name="start"/> to
    /// <paramref name="end"/> touch the sphere at <paramref name="centre"/>? Catches fast shots that
    /// would step straight over a small target between two frames.
    /// </summary>
    /// <param name="start">Moving sphere's position at the start of the step.</param>
    /// <param name="end">Moving sphere's position at the end of the step.</param>
    /// <param name="centre">Target sphere centre.</param>
    /// <param name="radius">Sum of both radii.</param>
    public static bool SegmentVsSphere(Vector3 start, Vector3 end, Vector3 centre, float radius)
    {
        Vector3 segment = end - start;
        float lengthSquared = segment.LengthSquared();
        float t = lengthSquared > 1e-12f
            ? Math.Clamp(Vector3.Dot(centre - start, segment) / lengthSquared, 0f, 1f)
            : 0f;

        Vector3 closest = start + (segment * t);
        return Vector3.DistanceSquared(closest, centre) <= radius * radius;
    }

    /// <summary>Tests a sphere against an axis-aligned box in the same space.</summary>
    public static bool SphereVsAabb(Vector3 centre, float radius, Box3 box, out CollisionHit hit)
    {
        Vector3 closest = Vector3.Clamp(centre, box.Min, box.Max);
        Vector3 delta = centre - closest;
        float distanceSquared = delta.LengthSquared();

        if (distanceSquared > radius * radius)
        {
            hit = default;
            return false;
        }

        float distance = MathF.Sqrt(distanceSquared);
        if (distance > InsideEpsilon)
        {
            hit = new CollisionHit(delta / distance, radius - distance);
            return true;
        }

        // Centre is inside the box: exit through the nearest face.
        Span<float> faceDistances =
        [
            centre.X - box.Min.X, box.Max.X - centre.X,
            centre.Y - box.Min.Y, box.Max.Y - centre.Y,
            centre.Z - box.Min.Z, box.Max.Z - centre.Z,
        ];

        int nearest = 0;
        for (int i = 1; i < faceDistances.Length; i++)
        {
            if (faceDistances[i] < faceDistances[nearest])
            {
                nearest = i;
            }
        }

        Vector3 normal = nearest switch
        {
            0 => -Vector3.UnitX,
            1 => Vector3.UnitX,
            2 => -Vector3.UnitY,
            3 => Vector3.UnitY,
            4 => -Vector3.UnitZ,
            _ => Vector3.UnitZ,
        };

        hit = new CollisionHit(normal, faceDistances[nearest] + radius);
        return true;
    }
}
