using System.Numerics;

namespace PolyGunner.Engine.Rendering;

/// <summary>
/// Simple look-at perspective camera. Right-handed: +X right, +Y up, forward is -Z.
/// </summary>
public sealed class Camera
{
    public Vector3 Position { get; set; } = new(0f, 0f, 5f);

    public Vector3 Target { get; set; } = Vector3.Zero;

    public Vector3 Up { get; set; } = Vector3.UnitY;

    /// <summary>Vertical field of view in degrees.</summary>
    public float FieldOfViewDegrees { get; set; } = 60f;

    public float NearPlane { get; set; } = 0.25f;

    public float FarPlane { get; set; } = 600f;

    /// <summary>World-to-view matrix.</summary>
    public Matrix4x4 View => Matrix4x4.CreateLookAt(Position, Target, Up);

    /// <summary>Projection matrix for the given display aspect (width/height).</summary>
    public Matrix4x4 Projection(float aspect) =>
        Matrix4x4.CreatePerspectiveFieldOfView(
            float.DegreesToRadians(FieldOfViewDegrees),
            MathF.Max(aspect, 0.01f),
            NearPlane,
            FarPlane);
}
