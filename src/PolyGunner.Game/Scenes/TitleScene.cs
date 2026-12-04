using System.Numerics;
using PolyGunner.Engine.Core;
using PolyGunner.Engine.Input;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Hud;
using PolyGunner.Game.Meshes;
using PolyGunner.Game.World;
using Silk.NET.OpenGL;

namespace PolyGunner.Game.Scenes;

/// <summary>
/// The title screen: a starfield vortex streaming past a slowly panning camera, the squad's Corsairs and Interceptors
/// dogfighting Bandits and a Chaser on looping paths (lasers, hits, the odd kill), the chrome art logo sliding in over
/// the top, and a blinking "PRESS START". Fire or Start moves on (<see cref="IsDone"/>).
/// </summary>
/// <remarks>
/// The dogfight is purely for show and fully deterministic: every ship rides one of <see cref="RouteCount"/> Lissajous
/// loops (<see cref="RoutePose"/>), chasers riding their quarry's loop a fraction of a second behind it, so they're always
/// on its tail. Only the bolts and the explosions have state.
/// </remarks>
public sealed class TitleScene : IScene
{
    /// <summary>How many looping flight paths the dogfight uses.</summary>
    public const int RouteCount = 3;

    /// <summary>How often each hostile is shot down, in seconds.</summary>
    public const float KillPeriod = 13f;

    /// <summary>How long a downed hostile stays gone before it warps back in.</summary>
    public const float DownSeconds = 2.6f;

    private const int W = HudRenderer.CanvasWidth;
    private const int H = HudRenderer.CanvasHeight;

    // ---- Timing ----------------------------------------------------------------------------------
    private const float InputDelay = 0.5f;
    private const float IntroStart = 0.3f;
    private const float SlideSeconds = 0.7f;
    private const float FlashSeconds = 0.4f;
    private const float UnderlineSeconds = 0.45f;
    private const float TextAt = 1.4f;
    private const float ShinePeriod = 4.5f;
    private const float ShineSeconds = 0.8f;

    // ---- Logo layout -------------------------------------------------------------------------------
    private const float LogoTop = 24f;
    private const float PromptY = 162f;
    private const float HintsY = 204f;

    // ---- Vortex ------------------------------------------------------------------------------------
    private const int StarCount = 260;
    private const float StarFar = 185f;
    private const float StarSpeed = 38f;
    private const float StarSwirl = 0.22f;
    private const float StarTwist = 0.012f;
    private const float VortexDepth = 175f;

    // ---- Dogfight ----------------------------------------------------------------------------------
    private const float ShipScale = 1.4f;
    private const float BoltSpeed = 75f;
    private const float FireRange = 32f;
    private const float BankGravity = 4f;
    private const float RollPeriod = 7f;
    private const float RollSeconds = 0.9f;
    private const int TrailDots = 6;

    private static readonly Vector4 _shadow = new(0f, 0f, 0f, 0.7f);
    private static readonly Vector4 _shade = new(0f, 0f, 0.02f, 1f);
    private static readonly SceneLighting _lighting = new(new Vector3(-0.5f, -0.55f, -0.65f), 0.35f);

    /// <summary>The control hints under the prompt.</summary>
    private static readonly string[] _hints =
    [
        "ARROWS / STICK  FLY    SPACE  FIRE    K  BOMB",
        "SHIFT  BOOST    CTRL  BRAKE    Q / E  BANK",
    ];

    /// <summary>The loops: centre, size, angular frequency and phase per axis. Whole-number frequency ratios keep each one closed.</summary>
    private static readonly Route[] _routes =
    [
        new(new Vector3(0f, -3f, -44f), new Vector3(24f, 9f, 14f), new Vector3(0.42f, 0.84f, 0.42f), new Vector3(0f, 0.5f, 1.57f)),
        new(new Vector3(2f, 1f, -48f), new Vector3(20f, 12f, 16f), new Vector3(0.6f, 0.3f, 0.9f), new Vector3(1f, 0f, 0.3f)),
        new(new Vector3(-2f, -6f, -40f), new Vector3(26f, 6f, 12f), new Vector3(0.66f, 0.44f, 0.22f), new Vector3(0.4f, 1.2f, 0f)),
    ];

    /// <summary>
    /// Who's flying: on each loop a quarry and two pursuers, the second hunting the first. Target is an index into this
    /// list (-1: nobody, it's being chased). The hostiles get shot down now and then (DownPhase offsets when).
    /// </summary>
    private static readonly FlierSpec[] _fliers =
    [
        new(Craft.Bandit, ShipMeshes.PlayerLivery, Route: 0, Lag: 0f, Target: -1, DownPhase: 5f),
        new(Craft.Corsair, ShipMeshes.PlayerLivery, Route: 0, Lag: 0.55f, Target: 0),
        new(Craft.Interceptor, ShipMeshes.LizzieLivery, Route: 0, Lag: 0.95f, Target: 0),

        new(Craft.Interceptor, ShipMeshes.MaiveLivery, Route: 1, Lag: 0f, Target: -1),
        new(Craft.Chaser, ShipMeshes.PlayerLivery, Route: 1, Lag: 0.5f, Target: 3, DownPhase: 3f),
        new(Craft.Corsair, ShipMeshes.RookLivery, Route: 1, Lag: 0.95f, Target: 4),

        new(Craft.Corsair, ShipMeshes.SableLivery, Route: 2, Lag: 0f, Target: -1),
        new(Craft.Bandit, ShipMeshes.PlayerLivery, Route: 2, Lag: 0.45f, Target: 6, DownPhase: 9f),
        new(Craft.Interceptor, ShipMeshes.RivetLivery, Route: 2, Lag: 0.9f, Target: 7),
    ];

    private readonly SoundBoard? _sounds;
    private readonly SoundQueue _queue = new();
    private readonly TitleLogo _logo;
    private readonly IReadOnlyList<string> _campaignLines;
    private readonly Camera _camera = new() { FieldOfViewDegrees = 60f, FarPlane = 260f };
    private readonly List<Mesh> _meshes = [];
    private readonly Star[] _stars = new Star[StarCount];
    private readonly List<Bolt> _bolts = [];
    private readonly List<Spark> _sparks = [];
    private readonly bool[] _wasDown = new bool[_fliers.Length];
    private readonly float[] _nextShot = new float[_fliers.Length];
    private readonly int[] _shotCount = new int[_fliers.Length];

    private Mesh?[] _flierMeshes = [];
    private Mesh?[] _starMeshes = [];
    private Mesh? _armsNear, _armsFar, _core, _coreRing;
    private Mesh? _allyBolt, _hostileBolt, _allyTrail, _hostileTrail;
    private Mesh? _fireball, _hotShard, _debrisShard, _warpRing;
    private float _time;
    private int _sparkSeed;
    private bool _landed;

    /// <summary>Creates the title screen.</summary>
    /// <param name="gameTitle">The game's name: "POLYGUNNER" gets the art logo; anything else is set in the same style.</param>
    /// <param name="campaignTitle">A line under the logo (the campaign's name), or null for none.</param>
    /// <param name="sounds">Shared sound board (null: silent).</param>
    public TitleScene(string gameTitle, string? campaignTitle, SoundBoard? sounds)
    {
        _logo = new TitleLogo(gameTitle);
        _campaignLines = string.IsNullOrWhiteSpace(campaignTitle) ? [] : PixelFont.Wrap(campaignTitle.ToUpperInvariant(), 24).Take(2).ToList();
        _sounds = sounds;

        for (int i = 0; i < StarCount; i++)
        {
            float pick = Noise.Unit(i, 4, 0, 77);
            int tint = pick < 0.5f ? 0 : pick < 0.75f ? 1 : pick < 0.9f ? 2 : 3;
            _stars[i] = new Star(
                Noise.Unit(i, 1, 0, 77) * MathF.Tau,
                3f + (70f * MathF.Pow(Noise.Unit(i, 2, 0, 77), 0.8f)),
                Noise.Unit(i, 3, 0, 77) * StarFar,
                tint);
        }

        for (int i = 0; i < _fliers.Length; i++)
        {
            _wasDown[i] = IsDown(i, 0f);
            _nextShot[i] = 0.8f + (0.37f * i);
        }
    }

    /// <summary>True once the player has pressed Fire or Start.</summary>
    public bool IsDone { get; private set; }

    /// <summary>The logo (tests and the smoke run read it).</summary>
    public TitleLogo Logo => _logo;

    /// <inheritdoc />
    public Vector3 ClearColour => new(0.008f, 0.004f, 0.03f);

    /// <summary>Where a ship on <paramref name="route"/> is at <paramref name="time"/>. Pure.</summary>
    public static Vector3 RoutePosition(int route, float time)
    {
        Route r = _routes[((route % RouteCount) + RouteCount) % RouteCount];
        return r.Centre + new Vector3(
            r.Amplitude.X * MathF.Sin((r.Frequency.X * time) + r.Phase.X),
            r.Amplitude.Y * MathF.Sin((r.Frequency.Y * time) + r.Phase.Y),
            r.Amplitude.Z * MathF.Sin((r.Frequency.Z * time) + r.Phase.Z));
    }

    /// <summary>
    /// A ship's full pose on <paramref name="route"/> at <paramref name="time"/>: nose along the path, banked into the
    /// turn (its up leans towards the centre of the curve, like a coordinated turn). Pure.
    /// </summary>
    public static FlightPose RoutePose(int route, float time)
    {
        Route r = _routes[((route % RouteCount) + RouteCount) % RouteCount];
        Vector3 angle = (r.Frequency * time) + r.Phase;
        var sin = new Vector3(MathF.Sin(angle.X), MathF.Sin(angle.Y), MathF.Sin(angle.Z));
        var cos = new Vector3(MathF.Cos(angle.X), MathF.Cos(angle.Y), MathF.Cos(angle.Z));

        Vector3 position = r.Centre + (r.Amplitude * sin);
        Vector3 velocity = r.Amplitude * r.Frequency * cos;
        Vector3 acceleration = -r.Amplitude * r.Frequency * r.Frequency * sin;

        Vector3 forward = velocity.LengthSquared() > 1e-6f ? Vector3.Normalize(velocity) : -Vector3.UnitZ;
        Vector3 lateral = acceleration - (Vector3.Dot(acceleration, forward) * forward);
        Vector3 up = (Vector3.UnitY * BankGravity) + lateral;
        up -= Vector3.Dot(up, forward) * forward;
        if (up.LengthSquared() < 1e-6f)
        {
            up = MathF.Abs(forward.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitZ;
            up -= Vector3.Dot(up, forward) * forward;
        }

        return new FlightPose(position, velocity, forward, Vector3.Normalize(up));
    }

    /// <summary>True while hostile <paramref name="flier"/> is shot down (gone) at <paramref name="time"/>. Pure.</summary>
    public static bool IsDown(int flier, float time)
    {
        if (flier < 0 || flier >= _fliers.Length || !_fliers[flier].Hostile)
        {
            return false;
        }

        float cycle = (((time + _fliers[flier].DownPhase) % KillPeriod) + KillPeriod) % KillPeriod;
        return cycle < DownSeconds;
    }

    /// <summary>How many ships fly in the dogfight.</summary>
    public static int FlierCount => _fliers.Length;

    /// <inheritdoc />
    public void Load(GL gl)
    {
        Mesh Upload(MeshData data)
        {
            Mesh mesh = Mesh.Upload(gl, data);
            _meshes.Add(mesh);
            return mesh;
        }

        Mesh bandit = Upload(EnemyMeshes.Bandit());
        Mesh chaser = Upload(EnemyMeshes.Bandit(Palette.Hex(0xE0C020), Palette.Glow(1f, 0.9f, 0.2f)));
        _flierMeshes = [.. _fliers.Select(f => f.Craft switch
        {
            Craft.Bandit => bandit,
            Craft.Chaser => chaser,
            Craft.Corsair => Upload(ShipMeshes.Corsair(f.Livery)),
            _ => Upload(ShipMeshes.PlayerFighter(f.Livery)),
        })];

        Vector3[] starTints = [new(1f, 1f, 1f), new(0.6f, 0.8f, 1f), new(0.8f, 0.55f, 1f), new(1f, 0.8f, 0.5f)];
        _starMeshes = [.. starTints.Select(t => Upload(EffectMeshes.Octahedron(new Vector4(t, 0f), new Vector4(t * 0.75f, 0f))))];

        _armsNear = Upload(TitleMeshes.VortexArms(3, 70, 6f, 135f, 0.9f, new Vector3(0.55f, 0.8f, 1f), new Vector3(0.45f, 0.12f, 0.6f), 31));
        _armsFar = Upload(TitleMeshes.VortexArms(2, 60, 10f, 150f, 0.7f, new Vector3(0.7f, 0.4f, 0.9f), new Vector3(0.15f, 0.1f, 0.4f), 57));
        _core = Upload(EffectMeshes.Octahedron(Palette.Glow(0.9f, 0.97f, 1f), Palette.Glow(0.55f, 0.8f, 1f)));
        _coreRing = Upload(EffectMeshes.Ring(1f, 0.12f, 16, Palette.Glow(0.4f, 0.7f, 1f), Palette.Glow(0.8f, 0.5f, 1f)));

        _allyBolt = Upload(EffectMeshes.Octahedron(Palette.Glow(0.4f, 1f, 0.4f), Palette.Glow(0.8f, 1f, 0.8f)));
        _hostileBolt = Upload(EffectMeshes.Octahedron(Palette.Glow(1f, 0.25f, 0.55f), Palette.Glow(1f, 0.85f, 0.9f)));
        _allyTrail = Upload(EffectMeshes.Octahedron(Palette.Glow(1f, 0.6f, 0.15f), Palette.Glow(1f, 0.85f, 0.4f)));
        _hostileTrail = Upload(EffectMeshes.Octahedron(Palette.Glow(1f, 0.3f, 0.2f), Palette.Glow(1f, 0.6f, 0.3f)));
        _fireball = Upload(EffectMeshes.Octahedron(Palette.Glow(1f, 0.85f, 0.3f), Palette.Glow(1f, 0.5f, 0.1f)));
        _hotShard = Upload(EffectMeshes.Shard(Palette.Glow(1f, 0.6f, 0.1f), Palette.Glow(1f, 0.9f, 0.3f)));
        _debrisShard = Upload(EffectMeshes.Shard(Palette.Hex(0x50545C), Palette.Hex(0x2A2C30)));
        _warpRing = Upload(EffectMeshes.Ring(1f, 0.15f, 12, Palette.Glow(0.4f, 0.9f, 1f), Palette.Glow(0.9f, 1f, 1f)));

        _sounds?.StartMusic(MusicTracks.Action);
    }

    /// <inheritdoc />
    public void Update(float deltaSeconds, InputState input)
    {
        float previous = _time;
        _time += deltaSeconds;

        if (!_landed && _time >= IntroStart + SlideSeconds)
        {
            _landed = true;
            _queue.Play(Sfx.Boost, 0.6f);
        }

        UpdateDogfight(previous, deltaSeconds);

        if (!IsDone && _time >= InputDelay && (input.WasPressed(GameAction.Fire) || input.WasPressed(GameAction.Pause)))
        {
            IsDone = true;
            _queue.Play(Sfx.MenuSelect);
        }

        if (_sounds is not null)
        {
            _sounds.UpdateCalmMusic(deltaSeconds);
            _sounds.Flush(_queue);
        }
        else
        {
            _queue.Clear();
        }
    }

    /// <inheritdoc />
    public void Render(RenderContext context)
    {
        if (_armsNear is null)
        {
            return;
        }

        PanCamera();

        FlatRenderer flat = context.Flat;
        flat.Begin(_camera, context.Aspect, context.TargetSize, _lighting, context.Settings,
            new DistanceFade(ClearColour, 80f, StarFar));

        flat.SetFadeEnabled(false);
        DrawVortex(flat);

        flat.SetFadeEnabled(true);
        DrawStars(flat);

        flat.SetFadeEnabled(false);
        DrawShips(flat);
        DrawBolts(flat);
        DrawSparks(flat);
    }

    /// <inheritdoc />
    public void RenderHud(HudRenderer hud)
    {
        DrawShades(hud);
        DrawLogo(hud);

        if (_time >= TextAt)
        {
            DrawCampaignTitle(hud);
            DrawPrompt(hud);
            DrawHints(hud);
        }

        // The landing flash washes the whole screen for a moment.
        float flash = LandingFlash();
        if (flash > 0f)
        {
            hud.Rect(0, 0, W, H, new Vector4(1f, 1f, 1f, 0.3f * flash));
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (Mesh mesh in _meshes)
        {
            mesh.Dispose();
        }

        _meshes.Clear();
        _flierMeshes = [];
        _starMeshes = [];
        _armsNear = _armsFar = _core = _coreRing = null;
        _allyBolt = _hostileBolt = _allyTrail = _hostileTrail = null;
        _fireball = _hotShard = _debrisShard = _warpRing = null;
    }

    // ---- Dogfight ---------------------------------------------------------------------------------

    private static FlightPose PoseOf(int flier, float time) => RoutePose(_fliers[flier].Route, time - _fliers[flier].Lag);

    private void UpdateDogfight(float previous, float deltaSeconds)
    {
        // Kills and warp-ins happen on the edges of each hostile's down window.
        for (int i = 0; i < _fliers.Length; i++)
        {
            bool down = IsDown(i, _time);
            if (down != _wasDown[i])
            {
                FlightPose pose = PoseOf(i, down ? _time : previous);
                if (down)
                {
                    Explode(pose.Position, pose.Velocity * 0.5f, big: true);
                    _queue.Play(Sfx.ExplosionSmall, 0.18f);
                }
                else
                {
                    _sparks.Add(new Spark(SparkKind.Warp, pose.Position, Vector3.Zero, Vector3.UnitZ, 0.45f, 1f));
                }

                _wasDown[i] = down;
            }
        }

        Fire();

        for (int i = _bolts.Count - 1; i >= 0; i--)
        {
            Bolt bolt = _bolts[i];
            bolt.Age += deltaSeconds;
            if (bolt.Age >= bolt.Life)
            {
                if (bolt.Hits)
                {
                    Explode(bolt.Position, Vector3.Zero, big: false);
                }

                _bolts.RemoveAt(i);
                continue;
            }

            _bolts[i] = bolt;
        }

        for (int i = _sparks.Count - 1; i >= 0; i--)
        {
            Spark spark = _sparks[i];
            spark.Age += deltaSeconds;
            spark.Position += spark.Velocity * deltaSeconds;
            if (spark.Age >= spark.Life)
            {
                _sparks.RemoveAt(i);
                continue;
            }

            _sparks[i] = spark;
        }
    }

    /// <summary>Pursuers fire bursts of three at their quarry when it's close and ahead; about half the bolts connect.</summary>
    private void Fire()
    {
        for (int i = 0; i < _fliers.Length; i++)
        {
            FlierSpec spec = _fliers[i];
            if (spec.Target < 0 || _time < _nextShot[i])
            {
                continue;
            }

            int shot = ++_shotCount[i];
            _nextShot[i] = _time + (shot % 3 == 0 ? 0.9f + (0.8f * Noise.Unit(i, shot, 1, 5)) : 0.14f);
            if (IsDown(i, _time) || IsDown(spec.Target, _time))
            {
                continue;
            }

            FlightPose shooter = PoseOf(i, _time);
            FlightPose quarry = PoseOf(spec.Target, _time);
            Vector3 toQuarry = quarry.Position - shooter.Position;
            float distance = toQuarry.Length();
            if (distance > FireRange || distance < 1f || Vector3.Dot(shooter.Forward, toQuarry / distance) < 0.6f)
            {
                continue;
            }

            // Lead the target, then pull a miss off to one side.
            Vector3 origin = shooter.Position + (shooter.Forward * 1.8f * ShipScale);
            Vector3 aim = PoseOf(spec.Target, _time + (distance / BoltSpeed)).Position;
            bool hits = Noise.Unit(i, shot, 2, 5) < 0.5f;
            if (!hits)
            {
                Vector3 side = Vector3.Cross(shooter.Forward, quarry.Up) + (quarry.Up * (Noise.Unit(i, shot, 3, 5) - 0.5f));
                side = side.LengthSquared() > 1e-4f ? Vector3.Normalize(side) : Vector3.UnitX;
                aim += side * (Noise.Unit(i, shot, 4, 5) < 0.5f ? -2.5f : 2.5f);
            }

            Vector3 path = aim - origin;
            float length = path.Length();
            if (length < 0.5f)
            {
                continue;
            }

            float life = (length / BoltSpeed) + (hits ? 0f : 0.5f);
            _bolts.Add(new Bolt(origin, path / length * BoltSpeed, life, hits, spec.Hostile));
        }
    }

    /// <summary>A fireball and shards: a spark for a hit, a proper blast for a kill.</summary>
    private void Explode(Vector3 at, Vector3 drift, bool big)
    {
        int seed = ++_sparkSeed;
        _sparks.Add(new Spark(SparkKind.Fireball, at, drift * 0.3f, Vector3.UnitY, big ? 0.6f : 0.3f, big ? 2.8f : 1f));

        int shards = big ? 10 : 4;
        for (int i = 0; i < shards; i++)
        {
            Vector3 direction = new(Noise.Unit(seed, i, 1, 99) - 0.5f, Noise.Unit(seed, i, 2, 99) - 0.5f, Noise.Unit(seed, i, 3, 99) - 0.5f);
            direction = direction.LengthSquared() > 1e-4f ? Vector3.Normalize(direction) : Vector3.UnitY;
            float speed = (big ? 12f : 8f) * (0.5f + Noise.Unit(seed, i, 4, 99));
            Vector3 axis = Vector3.Normalize(direction + new Vector3(0.3f, 0.7f, 0.2f));
            SparkKind kind = big && i % 2 == 1 ? SparkKind.Debris : SparkKind.HotShard;
            float size = (big ? 0.9f : 0.5f) + (0.5f * Noise.Unit(seed, i, 5, 99));
            _sparks.Add(new Spark(kind, at, drift + (direction * speed), axis, 0.5f + (0.4f * Noise.Unit(seed, i, 6, 99)), size));
        }
    }

    // ---- 3D drawing -------------------------------------------------------------------------------

    /// <summary>A slow drift, sway and roll, so the whole vortex pans about.</summary>
    private void PanCamera()
    {
        float t = _time;
        var position = new Vector3(MathF.Sin(t * 0.17f) * 2.5f, MathF.Sin((t * 0.23f) + 1f) * 1.6f, 0f);
        var look = new Vector3(MathF.Sin(t * 0.11f) * 0.1f, (MathF.Sin(t * 0.08f) * 0.06f) - 0.03f, -1f);
        float roll = MathF.Sin(t * 0.06f) * 0.18f;
        _camera.Position = position;
        _camera.Target = position + (look * 10f);
        _camera.Up = new Vector3(-MathF.Sin(roll), MathF.Cos(roll), 0f);
    }

    /// <summary>The spiral arms turning at the far end of the tunnel, and the pulsing core they wind out of.</summary>
    private void DrawVortex(FlatRenderer flat)
    {
        flat.Draw(_armsFar!, Matrix4x4.CreateRotationZ((_time * 0.045f) + 1f) * Matrix4x4.CreateTranslation(0f, 0f, -VortexDepth - 10f));
        flat.Draw(_armsNear!, Matrix4x4.CreateRotationZ(_time * 0.07f) * Matrix4x4.CreateTranslation(0f, 0f, -VortexDepth));

        var centre = new Vector3(0f, 0f, -VortexDepth + 3f);
        float pulse = 3.2f + (0.6f * MathF.Sin(_time * 2.4f));
        flat.Draw(_core!, Matrix4x4.CreateScale(pulse) * Matrix4x4.CreateRotationZ(_time * 0.8f) * Matrix4x4.CreateRotationY(_time * 0.5f) *
            Matrix4x4.CreateTranslation(centre));
        flat.Draw(_coreRing!, Matrix4x4.CreateScale(7f + MathF.Sin(_time * 1.3f)) * Matrix4x4.CreateRotationZ(-_time * 0.4f) *
            Matrix4x4.CreateTranslation(centre));
    }

    /// <summary>Stars stream out of the vortex towards the camera, swirling as they come, stretched along their motion.</summary>
    private void DrawStars(FlatRenderer flat)
    {
        float spin = StarSwirl + (StarTwist * StarSpeed);
        foreach (Star star in _stars)
        {
            float z = -StarFar + Wrap(star.Depth + (StarSpeed * _time), StarFar);
            float angle = star.Angle + (StarSwirl * _time) + (StarTwist * z);
            var radial = new Vector3(MathF.Cos(angle), MathF.Sin(angle), 0f);
            var tangent = new Vector3(-radial.Y, radial.X, 0f);
            Vector3 position = radial * star.Radius + new Vector3(0f, 0f, z);
            Vector3 velocity = (tangent * star.Radius * spin) + new Vector3(0f, 0f, StarSpeed);

            // Thicker with distance so the far ones still cover a pixel; longer the faster they pass.
            float distance = -z;
            float thickness = 0.1f + (0.0042f * distance);
            float length = (thickness * 2f) + (velocity.Length() * 0.05f * (1f - (distance / StarFar)));
            flat.Draw(_starMeshes[star.Tint]!, Matrix4x4.CreateScale(thickness, thickness, length) * RailSpace.Orient(position, velocity, radial));
        }
    }

    private void DrawShips(FlatRenderer flat)
    {
        for (int i = 0; i < _fliers.Length; i++)
        {
            if (IsDown(i, _time) || _flierMeshes[i] is not { } mesh)
            {
                continue;
            }

            FlierSpec spec = _fliers[i];
            float time = _time - spec.Lag;
            FlightPose pose = RoutePose(spec.Route, time);
            flat.Draw(mesh, Matrix4x4.CreateScale(ShipScale) * Matrix4x4.CreateRotationZ(BarrelRoll(i, _time)) *
                RailSpace.Orient(pose.Position, pose.Forward, pose.Up));

            // Exhaust: a dotted trail of glowing beads back along the path.
            Mesh trail = spec.Hostile ? _hostileTrail! : _allyTrail!;
            for (int k = 2; k < TrailDots + 2; k++)
            {
                Vector3 at = RoutePosition(spec.Route, time - (k * 0.05f));
                float size = 0.32f * ShipScale * (1f - ((k - 1f) / (TrailDots + 2f)));
                flat.Draw(trail, Matrix4x4.CreateScale(size) * Matrix4x4.CreateRotationZ(_time * 9f + k) * Matrix4x4.CreateTranslation(at));
            }
        }
    }

    /// <summary>The hunted ships throw an evasive barrel roll every so often.</summary>
    private static float BarrelRoll(int flier, float time)
    {
        if (_fliers[flier].Target >= 0)
        {
            return 0f;
        }

        float phase = Wrap(time + (flier * 2.3f), RollPeriod);
        if (phase >= RollSeconds)
        {
            return 0f;
        }

        float t = phase / RollSeconds;
        return MathF.Tau * t * t * (3f - (2f * t)) * (flier % 2 == 0 ? 1f : -1f);
    }

    private void DrawBolts(FlatRenderer flat)
    {
        foreach (Bolt bolt in _bolts)
        {
            flat.Draw(bolt.Hostile ? _hostileBolt! : _allyBolt!,
                Matrix4x4.CreateScale(0.16f, 0.16f, 1.8f) * RailSpace.Orient(bolt.Position, bolt.Velocity, Vector3.UnitY));
        }
    }

    private void DrawSparks(FlatRenderer flat)
    {
        foreach (Spark spark in _sparks)
        {
            float t = spark.Age / spark.Life;
            switch (spark.Kind)
            {
                case SparkKind.Fireball:
                {
                    float size = spark.Size * MathF.Sin(MathF.PI * MathF.Min(1f, (t * 0.85f) + 0.15f));
                    flat.Draw(_fireball!, Matrix4x4.CreateScale(size) * Matrix4x4.CreateRotationY(spark.Age * 5f) *
                        Matrix4x4.CreateRotationX(spark.Age * 3f) * Matrix4x4.CreateTranslation(spark.Position));
                    break;
                }

                case SparkKind.Warp:
                {
                    float size = 0.5f + (3f * t);
                    flat.Draw(_warpRing!, Matrix4x4.CreateScale(size) * RailSpace.Orient(spark.Position, spark.Position - _camera.Position, Vector3.UnitY));
                    break;
                }

                default:
                {
                    float size = spark.Size * (1f - (0.5f * t));
                    flat.Draw(spark.Kind == SparkKind.Debris ? _debrisShard! : _hotShard!, Matrix4x4.CreateScale(size) *
                        Matrix4x4.CreateFromAxisAngle(spark.Axis, spark.Age * 10f) * Matrix4x4.CreateTranslation(spark.Position));
                    break;
                }
            }
        }
    }

    // ---- HUD --------------------------------------------------------------------------------------

    /// <summary>Soft dark bands top and bottom so the text sits on something.</summary>
    private static void DrawShades(HudRenderer hud)
    {
        for (int i = 0; i < 10; i++)
        {
            float alpha = 0.5f * (1f - (i / 10f));
            hud.Rect(0, i * 2, W, 2, _shade with { W = alpha });
            hud.Rect(0, H - 2 - (i * 2), W, 2, _shade with { W = alpha });
        }

        // A darker strip behind the control hints.
        hud.Rect(0, HintsY - 6f, W, 26f, _shade with { W = 0.35f });
    }

    private float IntroTime => _time - IntroStart;

    /// <summary>1 at the moment the logo lands, fading to 0.</summary>
    private float LandingFlash()
    {
        float since = IntroTime - SlideSeconds;
        return since < 0f || since > FlashSeconds ? 0f : 1f - (since / FlashSeconds);
    }

    /// <summary>The logo slides in from the right trailing speed lines, lands with a flash, then gets its laser underline.</summary>
    private void DrawLogo(HudRenderer hud)
    {
        float intro = IntroTime;
        if (intro < 0f)
        {
            return;
        }

        float slide = Math.Clamp(intro / SlideSeconds, 0f, 1f);
        float eased = 1f - MathF.Pow(1f - slide, 3f);
        float homeX = MathF.Floor((W - _logo.Width) / 2f);
        float x = homeX + ((1f - eased) * (W + 20f));
        float y = LogoTop;

        if (slide < 1f)
        {
            DrawSpeedTrail(hud, x, y, 1f - eased);
        }

        float? shine = null;
        float shineClock = intro - SlideSeconds - 0.6f;
        if (shineClock >= 0f)
        {
            float phase = Wrap(shineClock, ShinePeriod);
            if (phase < ShineSeconds)
            {
                shine = _logo.ShineAt(phase / ShineSeconds);
            }
        }

        float glow = 0.5f + (0.5f * MathF.Sin(_time * 2.2f));
        _logo.Draw(hud, x, y, new LogoLook(LandingFlash(), shine, glow));

        DrawUnderline(hud, homeX, y + _logo.Height + 3f, intro - SlideSeconds);
    }

    /// <summary>Streaks trailing off the logo's right side while it flies in.</summary>
    private void DrawSpeedTrail(HudRenderer hud, float x, float y, float strength)
    {
        for (int i = 0; i < 9; i++)
        {
            float rowY = y + 3f + (i * (_logo.Height - 6f) / 8f);
            float length = (40f + (90f * Noise.Unit(i, 1, 0, 3))) * strength;
            float start = x + _logo.Width - 20f + (30f * Noise.Unit(i, 2, 0, 3));
            Vector4 colour = i % 3 == 0 ? new Vector4(1f, 1f, 1f, 0.7f * strength) : new Vector4(0.4f, 0.8f, 1f, 0.5f * strength);
            hud.Rect(start, rowY, length, 1f, colour);
        }
    }

    /// <summary>A glowing laser line under the logo that grows out from the middle, a spark running along it, and speed dashes streaming off both ends.</summary>
    private void DrawUnderline(HudRenderer hud, float left, float y, float since)
    {
        if (since < 0f)
        {
            return;
        }

        float grow = Math.Clamp(since / UnderlineSeconds, 0f, 1f);
        grow = 1f - MathF.Pow(1f - grow, 2f);
        float centre = left + (_logo.Width / 2f);
        float half = ((_logo.Width / 2f) - 6f) * grow;
        if (half < 1f)
        {
            return;
        }

        // Segments fade towards the ends.
        const float segment = 6f;
        for (float dx = 0f; dx < half; dx += segment)
        {
            float fade = 1f - (dx / half);
            float width = MathF.Min(segment, half - dx);
            var core = new Vector4(0.85f, 1f, 1f, 0.35f + (0.65f * fade));
            var halo = new Vector4(0.25f, 0.65f, 1f, 0.45f * fade);
            foreach (float sx in new[] { centre + dx, centre - dx - width })
            {
                hud.Rect(sx, y, width, 1f, core);
                hud.Rect(sx, y - 1f, width, 1f, halo);
                hud.Rect(sx, y + 1f, width, 1f, halo);
            }
        }

        if (grow < 1f)
        {
            return;
        }

        // A spark sweeping out along the line.
        float run = Wrap(_time * 0.7f, 1f);
        float sparkX = centre - half + (run * half * 2f);
        hud.Rect(sparkX - 3f, y - 1f, 7f, 3f, new Vector4(1f, 1f, 1f, 0.6f));
        hud.Rect(sparkX - 1f, y - 2f, 3f, 5f, new Vector4(1f, 1f, 1f, 0.9f));

        // Speed dashes streaming away off each end.
        for (int k = 0; k < 5; k++)
        {
            float travel = Wrap((_time * 50f) + (k * 14f), 70f);
            float alpha = 0.6f * (1f - (travel / 70f));
            var dash = new Vector4(0.4f, 0.85f, 1f, alpha);
            float row = y + ((k % 3) - 1) * 3f;
            hud.Rect(centre - half - 6f - travel - 8f, row, 8f, 1f, dash);
            hud.Rect(centre + half + 6f + travel, row, 8f, 1f, dash);
        }
    }

    private void DrawCampaignTitle(HudRenderer hud)
    {
        float y = LogoTop + _logo.Height + 14f;
        foreach (string line in _campaignLines)
        {
            PixelFont.Draw(hud, Centre(line, 2), y, line, MenuLine.Blue, 2, _shadow);
            y += 13f;
        }
    }

    /// <summary>"PRESS START" between two chevrons that pulse in and out; it blinks fast once pressed.</summary>
    private void DrawPrompt(HudRenderer hud)
    {
        const string prompt = "PRESS START";
        bool visible = IsDone ? ((int)(_time * 12f) & 1) == 0 : ((int)(_time * 2.2f) & 1) == 0;
        float x = Centre(prompt, 2);
        if (visible)
        {
            PixelFont.Draw(hud, x, PromptY, prompt, IsDone ? MenuLine.Gold : MenuLine.White, 2, _shadow);
        }

        float bob = MathF.Round(2f + (2f * MathF.Sin(_time * 5f)));
        PixelFont.Draw(hud, x - 14f - bob, PromptY, ">", MenuLine.Gold, 2, _shadow);
        PixelFont.Draw(hud, x + PixelFont.Measure(prompt, 2) + 8f + bob, PromptY, "<", MenuLine.Gold, 2, _shadow);
    }

    private static void DrawHints(HudRenderer hud)
    {
        for (int i = 0; i < _hints.Length; i++)
        {
            PixelFont.Draw(hud, Centre(_hints[i], 1), HintsY + (i * 10f), _hints[i], MenuLine.Grey, 1, _shadow);
        }
    }

    /// <summary>Left edge that centres <paramref name="text"/>, on a whole pixel so the glyphs stay crisp.</summary>
    private static float Centre(string text, int scale) => MathF.Floor((W - PixelFont.Measure(text, scale)) / 2f);

    /// <summary><paramref name="value"/> wrapped into 0..<paramref name="span"/>.</summary>
    private static float Wrap(float value, float span) => ((value % span) + span) % span;

    // ---- Types ------------------------------------------------------------------------------------

    /// <summary>A ship's place on its loop.</summary>
    /// <param name="Position">Where it is.</param>
    /// <param name="Velocity">How fast it's going, and where.</param>
    /// <param name="Forward">Unit nose direction.</param>
    /// <param name="Up">Unit up, banked into the turn and square to <paramref name="Forward"/>.</param>
    public readonly record struct FlightPose(Vector3 Position, Vector3 Velocity, Vector3 Forward, Vector3 Up);

    private enum Craft
    {
        Corsair,
        Interceptor,
        Bandit,
        Chaser,
    }

    /// <summary>A Lissajous loop: <c>Centre + Amplitude * sin(Frequency * t + Phase)</c> per axis.</summary>
    private readonly record struct Route(Vector3 Centre, Vector3 Amplitude, Vector3 Frequency, Vector3 Phase);

    /// <summary>One ship in the dogfight.</summary>
    private readonly record struct FlierSpec(Craft Craft, ShipMeshes.Livery Livery, int Route, float Lag, int Target, float DownPhase = 0f)
    {
        /// <summary>Enemy fighters: they get shot down, and their bolts are red.</summary>
        public bool Hostile => Craft is Craft.Bandit or Craft.Chaser;
    }

    /// <summary>One star of the vortex: where round the axis, how far out, its depth offset and colour.</summary>
    private readonly record struct Star(float Angle, float Radius, float Depth, int Tint);

    /// <summary>A laser bolt in flight. Hits burst into a spark at the end of their life.</summary>
    private record struct Bolt(Vector3 Origin, Vector3 Velocity, float Life, bool Hits, bool Hostile)
    {
        public float Age { get; set; }

        public readonly Vector3 Position => Origin + (Velocity * Age);
    }

    private enum SparkKind
    {
        Fireball,
        HotShard,
        Debris,
        Warp,
    }

    /// <summary>A bit of an explosion (or a warp-in ring).</summary>
    private record struct Spark(SparkKind Kind, Vector3 Position, Vector3 Velocity, Vector3 Axis, float Life, float Size)
    {
        public float Age { get; set; }
    }
}
