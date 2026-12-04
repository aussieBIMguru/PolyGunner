using System.Numerics;
using PolyGunner.Engine.Physics;

namespace PolyGunner.Tests.Physics;

public class CollisionTests
{
    private static readonly Box3 _unitBox = new(new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 1f, 0.5f));

    [Fact]
    public void SphereVsAabb_Separated_NoHit()
    {
        Assert.False(Collision.SphereVsAabb(new Vector3(3f, 0.5f, 0f), 1f, _unitBox, out _));
    }

    [Fact]
    public void SphereVsAabb_TouchingSide_NormalPointsOut()
    {
        Assert.True(Collision.SphereVsAabb(new Vector3(1.2f, 0.5f, 0f), 1f, _unitBox, out CollisionHit hit));

        Assert.Equal(Vector3.UnitX, hit.Normal);
        Assert.Equal(0.3f, hit.Penetration, 4);
    }

    [Fact]
    public void SphereVsAabb_CentreInside_ExitsThroughNearestFace()
    {
        Assert.True(Collision.SphereVsAabb(new Vector3(0f, 0.9f, 0f), 0.5f, _unitBox, out CollisionHit hit));

        Assert.Equal(Vector3.UnitY, hit.Normal);
        Assert.Equal(0.6f, hit.Penetration, 4);
    }

    [Fact]
    public void SphereVsYawedBox_RespectsRotationAndScale()
    {
        // A long thin wall along X, rotated 90 degrees so it runs along Z.
        var wall = new Box3(new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 1f, 0.5f));
        var scale = new Vector3(20f, 5f, 1f);
        float yaw = MathF.PI / 2f;

        // Far along Z: inside the rotated wall's length, just off its face in X.
        bool hitRotated = Collision.SphereVsYawedBox(new Vector3(1.2f, 2f, 8f), 1f, wall, scale, yaw, Vector3.Zero, out CollisionHit hit);
        // Far along X: would hit the unrotated wall, must miss the rotated one.
        bool hitAlongX = Collision.SphereVsYawedBox(new Vector3(8f, 2f, 1.2f), 1f, wall, scale, yaw, Vector3.Zero, out _);

        Assert.True(hitRotated);
        Assert.False(hitAlongX);
        Assert.True(hit.Normal.X > 0.99f);
    }
}
