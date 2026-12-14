using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Data;
using PolyGunner.Game.Flight;
using PolyGunner.Game.Meshes;
using Silk.NET.OpenGL;

namespace PolyGunner.Game.World;

/// <summary>
/// Draws a level's <see cref="EnvironmentData"/>: the sky dome and backdrop (behind everything, never faded), then
/// the ground patch, cloud slabs and starfield. Owns its meshes; call <see cref="Rebuild"/> after an edit.
/// </summary>
public sealed class EnvironmentRenderer : IDisposable
{
    /// <summary>How far away backdrop items sit (inside the sky dome).</summary>
    public const float BackdropDistance = 400f;

    private const float ShimmerSeconds = 0.6f;
    private const float CloudsBehind = 60f;
    private const float CloudsAhead = 260f;

    private readonly RailPath _rail;
    private readonly List<Mesh> _meshes = [];
    private readonly List<BackdropDraw> _backdrop = [];

    private GL? _gl;
    private EnvironmentData _environment;
    private Starfield? _stars;
    private CloudField? _clouds;
    private GroundPatch? _groundPatch;
    private Mesh? _ground;
    private Mesh? _groundShimmer;
    private Mesh? _dome;
    private Mesh? _star;
    private Mesh? _cloud;
    private float _time;
    private float _streak = 1f;

    /// <summary>Creates the renderer (no GL work until <see cref="Load"/>).</summary>
    public EnvironmentRenderer(EnvironmentData environment, RailPath rail)
    {
        _environment = environment;
        _rail = rail;
    }

    /// <summary>The environment being drawn.</summary>
    public EnvironmentData Environment => _environment;

    /// <summary>True if the level has a ground plane (false in space).</summary>
    public bool HasGround => _environment.Ground.Mode == GroundMode.Planet;

    /// <summary>What to clear the frame to behind the dome.</summary>
    public Vector3 ClearColour => SkyMeshes.SkyColourAt(_environment.EffectiveSky(), 0f);

    /// <summary>The distance fade for this environment, or null.</summary>
    public DistanceFade? Fade =>
        HexColour.TryParse(_environment.EffectiveSky().FadeColour, out Vector3 colour)
            ? new DistanceFade(colour, _environment.CullDistance * Math.Clamp(_environment.Sky.FadeStart, 0f, 0.98f), _environment.CullDistance)
            : null;

    /// <summary>The stars, if any (tests and the editor read them).</summary>
    public Starfield? Stars => _stars;

    /// <summary>Builds every mesh.</summary>
    public void Load(GL gl, float startDistance = 0f)
    {
        _gl = gl;
        Build(startDistance);
    }

    /// <summary>Throws the meshes away and builds them again for <paramref name="environment"/> (an edit).</summary>
    public void Rebuild(EnvironmentData environment, float distance)
    {
        _environment = environment;
        DisposeMeshes();
        Build(distance);
    }

    /// <summary>Advances twinkles, drift, shimmer and the star recycling.</summary>
    /// <param name="deltaSeconds">Step length.</param>
    /// <param name="playerDistance">The player's rail distance.</param>
    /// <param name="boost">The player's boost state (stars streak while boosting).</param>
    public void Update(float deltaSeconds, float playerDistance, BoostMode boost)
    {
        _time += deltaSeconds;
        _stars?.Update(playerDistance);

        float streakTarget = boost == BoostMode.Boost ? 1f + ((_environment.Stars?.Streak ?? 0f) * 5f) : 1f;
        _streak += (streakTarget - _streak) * (1f - MathF.Exp(-8f * deltaSeconds));
    }

    /// <summary>
    /// The sky dome and backdrop, centred on the camera. Draw first. <paramref name="fogged"/>: thick fog, so the sky
    /// fades like everything else (into the fog colour) instead of showing through.
    /// </summary>
    public void DrawBackground(FlatRenderer flat, Vector3 cameraPosition, bool fogged = false)
    {
        flat.SetFadeEnabled(fogged);

        if (_dome is not null)
        {
            flat.Draw(_dome, Matrix4x4.CreateScale(SkyMeshes.DomeRadius) * Matrix4x4.CreateTranslation(cameraPosition));
        }

        // A very slight parallax: the backdrop follows the camera 98% of the way.
        Vector3 anchor = Vector3.Lerp(_rail.Evaluate(0f).Position, cameraPosition, 0.98f);
        foreach (BackdropDraw item in _backdrop)
        {
            item.Draw(flat, anchor, _time);
        }

        flat.SetFadeEnabled(true);
    }

    /// <summary>The ground, clouds and stars around <paramref name="playerDistance"/>.</summary>
    public void DrawForeground(FlatRenderer flat, Vector3 cameraPosition, float playerDistance)
    {
        if (_ground is not null && _groundPatch is not null)
        {
            float snap = _groundPatch.Snap;
            float x = MathF.Floor(cameraPosition.X / snap) * snap;
            float z = MathF.Floor(cameraPosition.Z / snap) * snap;
            bool shimmer = _groundShimmer is not null && ((int)(_time / ShimmerSeconds) & 1) == 1;
            flat.Draw(shimmer ? _groundShimmer! : _ground, Matrix4x4.CreateTranslation(x, 0f, z));
        }

        DrawClouds(flat, playerDistance);
        DrawStars(flat);
    }

    /// <inheritdoc />
    public void Dispose() => DisposeMeshes();

    private void Build(float distance)
    {
        if (_gl is null)
        {
            return;
        }

        Mesh Upload(MeshData data)
        {
            Mesh mesh = Mesh.Upload(_gl, data);
            _meshes.Add(mesh);
            return mesh;
        }

        EnvironmentData env = _environment;

        if (HasGround)
        {
            _groundPatch = GroundMeshes.Build(env.Ground);
            _ground = Upload(_groundPatch.Mesh);
            _groundShimmer = _groundPatch.Shimmer is { } shimmer ? Upload(shimmer) : null;
        }

        SkyData sky = env.EffectiveSky();
        if (sky.Mode != SkyMode.Off)
        {
            _dome = Upload(SkyMeshes.Dome(sky));
        }

        if (env.Stars is { } stars)
        {
            _stars = new Starfield(stars, distance);
            Vector3 tint = HexColour.ParseOrMagenta(stars.Colour);
            _star = Upload(EffectMeshes.Octahedron(new Vector4(tint, 0f), new Vector4(tint * 0.7f, 0f)));
        }

        if (env.Clouds is { } clouds)
        {
            _clouds = new CloudField(clouds, env.Ground.Seed);
            _cloud = Upload(CloudSlab(HexColour.Lit(clouds.Colour), HexColour.Lit(clouds.ShadowColour)));
        }

        RailFrame start = _rail.Evaluate(0f);
        Vector3 forward = Vector3.Normalize(new Vector3(start.Forward.X, 0f, start.Forward.Z) + new Vector3(0f, 0f, -1e-4f));
        Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
        foreach (BackdropItem item in env.Backdrop.Take(EnvironmentData.MaxBackdrop))
        {
            BackdropDraw? draw = BackdropDraw.Create(item, forward, right, sky, Upload);
            if (draw is not null)
            {
                _backdrop.Add(draw);
            }
        }
    }

    private void DrawClouds(FlatRenderer flat, float playerDistance)
    {
        if (_clouds is null || _cloud is null)
        {
            return;
        }

        foreach (Cloud cloud in _clouds.Range(playerDistance - CloudsBehind, playerDistance + CloudsAhead))
        {
            RailFrame frame = _rail.Evaluate(cloud.Distance);
            Vector3 right = Vector3.Normalize(new Vector3(frame.Right.X, 0f, frame.Right.Z) + new Vector3(1e-4f, 0f, 0f));
            Vector3 position = frame.Position + (right * _clouds.LateralAt(cloud, _time));
            position.Y = _clouds.HeightOf(cloud, frame.Position.Y);
            float yaw = MathF.Atan2(-frame.Forward.X, -frame.Forward.Z);
            flat.Draw(_cloud, Matrix4x4.CreateScale(cloud.Size) * Matrix4x4.CreateRotationY(yaw) * Matrix4x4.CreateTranslation(position));
        }
    }

    private void DrawStars(FlatRenderer flat)
    {
        if (_stars is null || _star is null || _environment.Stars is not { } data)
        {
            return;
        }

        float twinkle = Math.Clamp(data.Twinkle, 0f, 1f);
        foreach (Star star in _stars.Stars)
        {
            RailFrame frame = _rail.Evaluate(star.Position.Z);
            Vector3 position = frame.ToWorld(new Vector2(star.Position.X, star.Position.Y));
            float size = 0.1f * (Starfield.LayerRadius(star.Layer) / 40f);
            if (twinkle > 0f && MathF.Sin((_time * 5f) + (star.Phase * MathF.Tau * 7f)) > 0.6f)
            {
                size *= 1f - (0.6f * twinkle);
            }

            Matrix4x4 scale = Matrix4x4.CreateScale(size, size, size * _streak * (1f + star.Layer));
            flat.Draw(_star, scale * RailSpace.Orient(position, frame.Forward, frame.Up));
        }
    }

    /// <summary>A unit cloud slab: a flat main body with a couple of low bumps, base at y = 0.</summary>
    private static MeshData CloudSlab(Vector4 top, Vector4 shadow)
    {
        var b = new MeshBuilder();
        b.AddBox(new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0.6f, 0.5f), shadow, top);
        b.AddBox(new Vector3(-0.3f, 0.6f, -0.3f), new Vector3(0.15f, 1f, 0.25f), shadow, top);
        b.AddBox(new Vector3(0.05f, 0.6f, -0.2f), new Vector3(0.38f, 0.85f, 0.32f), shadow, top);
        return b.Build();
    }

    private void DisposeMeshes()
    {
        foreach (Mesh mesh in _meshes)
        {
            mesh.Dispose();
        }

        _meshes.Clear();
        _backdrop.Clear();
        _ground = _groundShimmer = _dome = _star = _cloud = null;
        _groundPatch = null;
        _stars = null;
        _clouds = null;
    }

    /// <summary>One backdrop item's meshes and where it hangs in the sky.</summary>
    private sealed class BackdropDraw
    {
        private readonly Mesh _main;
        private readonly Mesh? _rings;
        private readonly Mesh? _atmosphere;
        private readonly PlanetParams? _planet;
        private readonly Vector3 _direction;
        private readonly float _radius;

        private BackdropDraw(Mesh main, Mesh? rings, Mesh? atmosphere, PlanetParams? planet, Vector3 direction, float radius)
        {
            _main = main;
            _rings = rings;
            _atmosphere = atmosphere;
            _planet = planet;
            _direction = direction;
            _radius = radius;
        }

        public static BackdropDraw? Create(BackdropItem item, Vector3 forward, Vector3 right, SkyData sky, Func<MeshData, Mesh> upload)
        {
            float az = item.Azimuth * MathF.PI / 180f;
            float el = Math.Clamp(item.Elevation, -89f, 89f) * MathF.PI / 180f;
            Vector3 direction = Vector3.Normalize((MathF.Cos(el) * ((MathF.Cos(az) * forward) + (MathF.Sin(az) * right))) + (MathF.Sin(el) * Vector3.UnitY));
            float radius = BackdropDistance * MathF.Tan(Math.Clamp(item.Size, 0.5f, 120f) * 0.5f * MathF.PI / 180f);
            Vector3 behind = SkyMeshes.SkyColourAt(sky, item.Elevation);

            switch (item)
            {
                case SunBackdrop sun:
                    return new BackdropDraw(upload(SkyMeshes.Sun(HexColour.ParseOrMagenta(sun.Colour), HexColour.ParseOrMagenta(sun.GlowColour), sun.GlowSize, behind)),
                        null, null, null, direction, radius);

                case MoonBackdrop moon:
                    return new BackdropDraw(upload(SkyMeshes.Moon(HexColour.ParseOrMagenta(moon.Colour), moon.Phase, moon.CraterSeed, behind)),
                        null, null, null, direction, radius);

                case NebulaBackdrop nebula:
                    // Nebulae sit a little further out so suns and planets hang in front of them.
                    return new BackdropDraw(upload(SkyMeshes.Nebula(HexColour.ParseOrMagenta(nebula.ColourA), HexColour.ParseOrMagenta(nebula.ColourB), nebula.Seed, behind)),
                        null, null, null, direction * 1.07f, radius * 1.07f);

                case PlanetBackdrop planet:
                {
                    MeshData? rings = PlanetMeshes.Rings(planet.Planet);
                    MeshData? atmosphere = PlanetMeshes.Atmosphere(planet.Planet);
                    return new BackdropDraw(upload(PlanetMeshes.Body(planet.Planet)),
                        rings is null ? null : upload(rings), atmosphere is null ? null : upload(atmosphere),
                        planet.Planet, direction, radius);
                }

                default:
                    return null;
            }
        }

        public void Draw(FlatRenderer flat, Vector3 anchor, float time)
        {
            Vector3 centre = anchor + (_direction * BackdropDistance);
            Vector3 away = Vector3.Normalize(_direction);
            Matrix4x4 facing = RailSpace.Orient(centre, away, Vector3.UnitY);
            Matrix4x4 scale = Matrix4x4.CreateScale(_radius);

            if (_planet is null)
            {
                flat.Draw(_main, scale * facing);
                return;
            }

            Matrix4x4 at = Matrix4x4.CreateTranslation(centre);
            flat.Draw(_main, scale * PlanetMeshes.Spin(_planet, time) * at);
            if (_rings is not null)
            {
                flat.Draw(_rings, scale * PlanetMeshes.RingTilt(_planet) * at);
            }

            if (_atmosphere is not null)
            {
                // Pushed back a little so the rim shows round the edge but never across the face.
                flat.Draw(_atmosphere, scale * RailSpace.Orient(centre + (away * _radius * 0.3f), away, Vector3.UnitY));
            }
        }
    }
}
