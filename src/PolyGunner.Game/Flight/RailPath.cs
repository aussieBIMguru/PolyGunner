using System.Numerics;

namespace PolyGunner.Game.Flight;

/// <summary>
/// An orthonormal frame on the rail. Forward points along travel, Right and Up span the
/// screen box the player moves in.
/// </summary>
public readonly record struct RailFrame(Vector3 Position, Vector3 Forward, Vector3 Right, Vector3 Up)
{
    /// <summary>Converts a screen-box offset (x right, y up) plus an optional forward offset to world space.</summary>
    public Vector3 ToWorld(Vector2 offset, float forward = 0f) =>
        Position + (Right * offset.X) + (Up * offset.Y) + (Forward * forward);

    /// <summary>Converts a world direction into box space (x = right component, y = up component).</summary>
    public Vector2 ToBox(Vector3 worldDirection) =>
        new(Vector3.Dot(worldDirection, Right), Vector3.Dot(worldDirection, Up));

    /// <summary>
    /// Rotation-and-translation matrix placing local space on the frame
    /// (local +X = Right, +Y = Up, -Z = Forward).
    /// </summary>
    public Matrix4x4 ToMatrix()
    {
        Vector3 back = -Forward;
        return new Matrix4x4(
            Right.X, Right.Y, Right.Z, 0f,
            Up.X, Up.Y, Up.Z, 0f,
            back.X, back.Y, back.Z, 0f,
            Position.X, Position.Y, Position.Z, 1f);
    }
}

/// <summary>
/// The path a level scrolls along: a Catmull-Rom spline through control points, resampled
/// into an arc-length table so distance along the rail maps linearly to travel.
/// The rail never rolls; Up is world up with Forward's pitch removed.
/// </summary>
public sealed class RailPath
{
    private const int SamplesPerSegment = 24;
    private const float TangentProbe = 2f;

    private readonly Vector3[] _points;
    private readonly float[] _distances;

    /// <summary>Builds a rail through <paramref name="controlPoints"/> (at least two).</summary>
    public RailPath(IReadOnlyList<Vector3> controlPoints)
    {
        if (controlPoints.Count < 2)
        {
            throw new ArgumentException("A rail needs at least two control points.", nameof(controlPoints));
        }

        var points = new List<Vector3>();
        for (int segment = 0; segment < controlPoints.Count - 1; segment++)
        {
            Vector3 p0 = controlPoints[Math.Max(segment - 1, 0)];
            Vector3 p1 = controlPoints[segment];
            Vector3 p2 = controlPoints[segment + 1];
            Vector3 p3 = controlPoints[Math.Min(segment + 2, controlPoints.Count - 1)];

            for (int sample = 0; sample < SamplesPerSegment; sample++)
            {
                points.Add(CatmullRom(p0, p1, p2, p3, sample / (float)SamplesPerSegment));
            }
        }

        points.Add(controlPoints[^1]);

        _points = [.. points];
        _distances = new float[_points.Length];
        for (int i = 1; i < _points.Length; i++)
        {
            _distances[i] = _distances[i - 1] + Vector3.Distance(_points[i - 1], _points[i]);
        }
    }

    /// <summary>Total arc length in world units.</summary>
    public float Length => _distances[^1];

    /// <summary>Position on the rail at <paramref name="distance"/> (clamped to the rail).</summary>
    public Vector3 PositionAt(float distance)
    {
        distance = Math.Clamp(distance, 0f, Length);

        int index = Array.BinarySearch(_distances, distance);
        if (index >= 0)
        {
            return _points[index];
        }

        int upper = Math.Min(~index, _points.Length - 1);
        int lower = Math.Max(upper - 1, 0);
        float span = _distances[upper] - _distances[lower];
        float t = span > 0f ? (distance - _distances[lower]) / span : 0f;
        return Vector3.Lerp(_points[lower], _points[upper], t);
    }

    /// <summary>Full frame (position and orientation) at <paramref name="distance"/>.</summary>
    public RailFrame Evaluate(float distance)
    {
        distance = Math.Clamp(distance, 0f, Length);
        Vector3 position = PositionAt(distance);

        // Forward from a short probe ahead (or behind, at the very end).
        Vector3 forward = distance + TangentProbe <= Length
            ? PositionAt(distance + TangentProbe) - position
            : position - PositionAt(distance - TangentProbe);
        forward = forward.LengthSquared() > 1e-8f ? Vector3.Normalize(forward) : -Vector3.UnitZ;

        Vector3 right = Vector3.Cross(forward, Vector3.UnitY);
        right = right.LengthSquared() > 1e-8f ? Vector3.Normalize(right) : Vector3.UnitX;
        Vector3 up = Vector3.Cross(right, forward);

        return new RailFrame(position, forward, right, up);
    }

    /// <summary>
    /// The M1 test course: a few hundred metres straight, then gentle weaving left/right with
    /// rolling altitude, about 12 km long (~5 minutes at cruise speed).
    /// </summary>
    public static RailPath CreateTestCourse() => new(TestCoursePoints());

    /// <summary>The test course's control points (the source for the default campaign's <c>test-range</c> level).</summary>
    public static IReadOnlyList<Vector3> TestCoursePoints()
    {
        const int pointCount = 62;
        const float spacing = 200f;

        var points = new List<Vector3>(pointCount);
        for (int i = 0; i < pointCount; i++)
        {
            float weave = i < 3 ? 0f : (55f * MathF.Sin((i - 3) * 0.35f)) + (20f * MathF.Sin((i - 3) * 0.9f));
            float altitude = 8f + (i < 3 ? 0f : 2.5f * MathF.Sin(i * 0.5f));
            points.Add(new Vector3(weave, altitude, -i * spacing));
        }

        return points;
    }

    private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;
        return 0.5f * (
            (2f * p1) +
            ((p2 - p0) * t) +
            (((2f * p0) - (5f * p1) + (4f * p2) - p3) * t2) +
            ((-p0 + (3f * p1) - (3f * p2) + p3) * t3));
    }
}
