using System.Numerics;

namespace PolyGunner.Game.Dogfight;

/// <summary>
/// One of the Fangship station's reactor vents: a glowing grille in the hull, its weak spot. Vents don't shoot back;
/// knock them all out and the station blows.
/// </summary>
public sealed class StationVent
{
    internal StationVent(int index, Vector3 mount, Vector3 normal, int health)
    {
        Index = index;
        Mount = mount;
        Normal = normal;
        MaxHealth = health;
        Health = health;
    }

    public int Index { get; }

    /// <summary>Where it sits relative to the station's centre, before the station's spin.</summary>
    public Vector3 Mount { get; }

    /// <summary>The way it faces (before the spin).</summary>
    public Vector3 Normal { get; }

    public int MaxHealth { get; }

    public int Health { get; internal set; }

    public bool IsUp => Health > 0;


    /// <summary>1 when just hit, fading to 0.</summary>
    public float HitFlash { get; internal set; }

    /// <summary>Where it is now.</summary>
    public Vector3 Position { get; internal set; }

    /// <summary>The way it faces now.</summary>
    public Vector3 Facing { get; internal set; }

    internal float DamageCarry { get; set; }
}

/// <summary>Where the tractor beam is in its cycle.</summary>
public enum TractorState
{
    /// <summary>Off, counting down to the next lock.</summary>
    Idle,

    /// <summary>The hub glows: the beam is about to lock.</summary>
    Charging,

    /// <summary>Locked on and pulling the player in. Boosting breaks it.</summary>
    Locked,
}

/// <summary>
/// The Fangship: a spinning station at the middle of the dogfight arena (a hub, a ring on four spokes and ten vents).
/// Its vents are its health; the aces join from its bays as vents fall; it launches drones; and every so often its
/// tractor beam locks onto the player, who has to boost away before it reels them into the hub. Pure geometry and
/// timers: <see cref="DogfightWorld"/> does the shooting, hits and the pull.
/// </summary>
public sealed class FangStation
{
    /// <summary>Radius of the central hub (solid).</summary>
    public const float HubRadius = 24f;

    /// <summary>Radius of the ring's centre line.</summary>
    public const float RingRadius = 64f;

    /// <summary>Radius of the ring's tube (solid).</summary>
    public const float TubeRadius = 5.5f;

    /// <summary>Hit radius of a vent.</summary>
    public const float VentRadius = 4f;

    public const int VentCount = 10;

    /// <summary>Seconds between drone launches.</summary>
    public const float DroneInterval = 30f;

    /// <summary>Seconds between tractor beams (from the end of one to the charge of the next).</summary>
    public const float TractorInterval = 34f;

    /// <summary>Seconds the hub glows before the beam locks.</summary>
    public const float TractorChargeSeconds = 1.6f;

    /// <summary>Seconds after locking before the pull starts: a boost in this window breaks free with no harm.</summary>
    public const float TractorGraceSeconds = 1.2f;

    /// <summary>How fast the beam reels the player in once the grace is over.</summary>
    public const float TractorPullSpeed = 95f;

    /// <summary>The beam only reaches this far.</summary>
    public const float TractorRange = 320f;

    /// <summary>Damage for being reeled into the hub.</summary>
    public const float TractorDamage = 30f;

    /// <summary>Vents down before each ace joins (in order).</summary>
    public static readonly int[] AceJoinAt = [2, 4, 6, 8];

    private const float SpinRate = 0.06f;
    private const int VentHealth = 10;

    private readonly List<StationVent> _vents = [];

    /// <summary>Creates the station at <paramref name="centre"/>.</summary>
    public FangStation(Vector3 centre)
    {
        Centre = centre;

        // Six vents round the ring (pointing out), two on top of the hub and two beneath.
        for (int i = 0; i < 6; i++)
        {
            float angle = i * MathF.Tau / 6f;
            var outward = new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle));
            _vents.Add(new StationVent(i, outward * (RingRadius + TubeRadius), outward, VentHealth));
        }

        _vents.Add(new StationVent(6, new Vector3(9f, HubRadius, 0f), Vector3.UnitY, VentHealth));
        _vents.Add(new StationVent(7, new Vector3(-9f, HubRadius, 0f), Vector3.UnitY, VentHealth));
        _vents.Add(new StationVent(8, new Vector3(0f, -HubRadius, 9f), -Vector3.UnitY, VentHealth));
        _vents.Add(new StationVent(9, new Vector3(0f, -HubRadius, -9f), -Vector3.UnitY, VentHealth));


        Place();
        TractorTimer = TractorInterval * 0.6f;
        DroneTimer = DroneInterval * 0.5f;
    }

    public Vector3 Centre { get; }

    /// <summary>The station's yaw (it turns slowly).</summary>
    public float Spin { get; private set; }

    public IReadOnlyList<StationVent> Vents => _vents;

    public int VentsLeft => _vents.Count(t => t.IsUp);

    public int VentsDown => _vents.Count - VentsLeft;

    /// <summary>Guns left as a fraction: the station's health bar.</summary>
    public float HealthFraction => VentsLeft / (float)_vents.Count;

    /// <summary>True once every vent is down.</summary>
    public bool IsDestroyed => VentsLeft == 0;

    public TractorState Tractor { get; internal set; }

    /// <summary>Seconds into the current tractor state (or, when idle, seconds left until the next charge).</summary>
    public float TractorTimer { get; internal set; }

    /// <summary>Seconds until the next drone launch.</summary>
    public float DroneTimer { get; internal set; }

    /// <summary>Turns the station and moves the vents with it.</summary>
    public void Update(float deltaSeconds)
    {
        Spin += SpinRate * deltaSeconds;
        Place();
        foreach (StationVent vent in _vents)
        {
            vent.HitFlash = MathF.Max(0f, vent.HitFlash - (deltaSeconds * 5f));
        }
    }

    /// <summary>
    /// Damages a vent. Returns true if that knocked it out.
    /// </summary>
    public bool Damage(StationVent vent, float damage)
    {
        if (!vent.IsUp)
        {
            return false;
        }

        vent.HitFlash = 1f;
        vent.DamageCarry += MathF.Max(0f, damage);
        int whole = (int)MathF.Floor(vent.DamageCarry + 1e-4f);
        vent.DamageCarry -= whole;
        vent.Health = Math.Max(0, vent.Health - whole);
        return !vent.IsUp;
    }

    /// <summary>Knocks a vent straight out (debug and tests).</summary>
    public void Destroy(StationVent vent)
    {
        vent.Health = 0;
    }

    /// <summary>True if <paramref name="point"/> is inside the station's solid parts, grown by <paramref name="margin"/>.</summary>
    public bool IsInside(Vector3 point, float margin = 0f) => SurfaceDistance(point) < margin;

    /// <summary>
    /// Distance from <paramref name="point"/> to the nearest solid surface (negative inside), with the way out.
    /// </summary>
    public float SurfaceDistance(Vector3 point) => SurfaceDistance(point, out _);

    /// <inheritdoc cref="SurfaceDistance(Vector3)"/>
    public float SurfaceDistance(Vector3 point, out Vector3 outward)
    {
        Vector3 local = point - Centre;
        float hubDistance = local.Length();
        float hub = hubDistance - HubRadius;
        Vector3 hubOut = hubDistance > 1e-3f ? local / hubDistance : Vector3.UnitY;

        var flat = new Vector2(local.X, local.Z);
        float flatLength = flat.Length();
        Vector2 flatDirection = flatLength > 1e-3f ? flat / flatLength : Vector2.UnitY;
        Vector3 ringPoint = new Vector3(flatDirection.X, 0f, flatDirection.Y) * RingRadius;
        Vector3 fromRing = local - ringPoint;
        float ringDistance = fromRing.Length();
        float ring = ringDistance - TubeRadius;
        Vector3 ringOut = ringDistance > 1e-3f ? fromRing / ringDistance : Vector3.UnitY;

        if (hub < ring)
        {
            outward = hubOut;
            return hub;
        }

        outward = ringOut;
        return ring;
    }

    /// <summary>The first vent a shot's path crosses this step, if any.</summary>
    public StationVent? VentOnPath(Vector3 start, Vector3 end, float shotRadius)
    {
        foreach (StationVent vent in _vents)
        {
            if (vent.IsUp && Engine.Physics.Collision.SegmentVsSphere(start, end, vent.Position, VentRadius + shotRadius))
            {
                return vent;
            }
        }

        return null;
    }

    /// <summary>The bay an ace or drone launches from: just outside the hub, round the side facing <paramref name="toward"/>.</summary>
    public Vector3 Bay(Vector3 toward)
    {
        Vector3 flat = toward - Centre;
        flat.Y = 0f;
        flat = flat.LengthSquared() > 1e-3f ? Vector3.Normalize(flat) : Vector3.UnitZ;
        return Centre + (flat * (RingRadius + 26f)) + new Vector3(0f, 14f, 0f);
    }

    /// <summary>The station's turn as a matrix (for drawing).</summary>
    public Matrix4x4 Model => Matrix4x4.CreateRotationY(Spin) * Matrix4x4.CreateTranslation(Centre);

    private void Place()
    {
        Matrix4x4 rotation = Matrix4x4.CreateRotationY(Spin);
        foreach (StationVent vent in _vents)
        {
            vent.Position = Centre + Vector3.Transform(vent.Mount, rotation);
            vent.Facing = Vector3.TransformNormal(vent.Normal, rotation);
        }
    }
}
