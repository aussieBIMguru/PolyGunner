using System.Numerics;

namespace PolyGunner.Game.Dogfight;

/// <summary>Relative-position questions the AI, comms and HUD ask about fighters. Pure maths.</summary>
public static class DogfightGeometry
{
    /// <summary>How closely the hunter's nose must point at its prey to count as on its tail (cosine).</summary>
    public const float TailNoseCone = 0.85f;

    /// <summary>
    /// True if <paramref name="hunter"/> sits behind <paramref name="prey"/> within <paramref name="range"/>, pointing at
    /// it, with the prey flying away from it: the classic "on your six".
    /// </summary>
    public static bool IsOnTail(Fighter hunter, Fighter prey, float range)
    {
        if (!hunter.IsFlying || !prey.IsFlying)
        {
            return false;
        }

        Vector3 offset = prey.Position - hunter.Position;
        float distance = offset.Length();
        if (distance > range || distance < 1e-3f)
        {
            return false;
        }

        Vector3 direction = offset / distance;
        return Vector3.Dot(hunter.Forward, direction) > TailNoseCone && Vector3.Dot(prey.Forward, direction) > 0.3f;
    }

    /// <summary>True if <paramref name="other"/> is within <paramref name="range"/> and within the cone (cosine) of the viewer's nose.</summary>
    public static bool IsInFront(Fighter viewer, Fighter other, float range, float cosine)
    {
        Vector3 offset = other.Position - viewer.Position;
        float distance = offset.Length();
        return distance <= range && distance > 1e-3f && Vector3.Dot(viewer.Forward, offset / distance) > cosine;
    }

    /// <summary>
    /// Where to aim to hit <paramref name="target"/> with a shot of <paramref name="shotSpeed"/> fired from
    /// <paramref name="shooter"/>, assuming it holds its course.
    /// </summary>
    public static Vector3 LeadPoint(Vector3 shooter, float shotSpeed, Fighter target)
    {
        Vector3 point = target.Position;
        float speed = MathF.Max(shotSpeed, 1f);
        for (int i = 0; i < 2; i++)
        {
            float time = Vector3.Distance(shooter, point) / speed;
            point = target.Position + (target.Velocity * time);
        }

        return point;
    }

    /// <summary>The angle between two unit vectors.</summary>
    public static float AngleBetween(Vector3 a, Vector3 b) => MathF.Acos(Math.Clamp(Vector3.Dot(a, b), -1f, 1f));

    /// <summary>Steering input that turns <paramref name="self"/> toward a world direction.</summary>
    public static FighterInput SteerToward(Fighter self, Vector3 direction, float targetSpeed, float rateScale = 1f)
    {
        (float heading, float pitch) = Fighter.AnglesOf(direction);
        float headingError = Fighter.WrapAngle(heading - self.Heading);
        float turn = Math.Clamp(-headingError * 2.2f, -1f, 1f);
        float climb = Math.Clamp((pitch - self.Pitch) * 2.5f, -1f, 1f);
        return new FighterInput(turn, climb, targetSpeed, rateScale);
    }

    /// <summary>Rotates <paramref name="direction"/> toward <paramref name="goal"/> by at most <paramref name="maxAngle"/>.</summary>
    public static Vector3 RotateToward(Vector3 direction, Vector3 goal, float maxAngle)
    {
        float angle = AngleBetween(direction, goal);
        if (angle < 1e-5f)
        {
            return goal;
        }

        float t = MathF.Min(1f, maxAngle / angle);
        Vector3 blended = Vector3.Lerp(direction, goal, t);
        return blended.LengthSquared() > 1e-8f ? Vector3.Normalize(blended) : direction;
    }
}
