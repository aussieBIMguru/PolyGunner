using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Data;
using PolyGunner.Game.Meshes;
using PolyGunner.Game.World;
using Silk.NET.OpenGL;

namespace PolyGunner.Game.Galaxy;

/// <summary>
/// Draws a galaxy: a three-layer twinkling starfield and every body (spinning planets with rings, atmospheres and
/// moons, turning belts, bobbing armadas, nebulae). Shared by the runtime map and the galaxy editor; call
/// <see cref="Build"/> again after an edit.
/// </summary>
public sealed class GalaxyRenderer : IDisposable
{
    /// <summary>Light for the map: from the upper left, fairly bright ambient so night sides still read.</summary>
    public static readonly SceneLighting Lighting = new(new Vector3(-0.6f, -0.45f, -0.55f), 0.4f);

    /// <summary>A far plane that takes in the starfield.</summary>
    public const float FarPlane = 900f;

    private const int StarLayers = 3;
    private const int TwinkleGroups = 4;
    private const int StarsPerGroup = 70;
    private static readonly float[] _layerRadius = [330f, 420f, 520f];
    private static readonly float[] _layerSize = [1.3f, 1.7f, 2.2f];

    private readonly GL _gl;
    private readonly List<Mesh> _meshes = [];
    private readonly List<BodyDraw> _bodies = [];
    private readonly Mesh?[,] _stars = new Mesh?[StarLayers, TwinkleGroups];

    /// <summary>Creates the renderer; nothing is drawn until <see cref="Build"/>.</summary>
    public GalaxyRenderer(GL gl)
    {
        _gl = gl;
        for (int layer = 0; layer < StarLayers; layer++)
        {
            for (int group = 0; group < TwinkleGroups; group++)
            {
                _stars[layer, group] = Mesh.Upload(gl, StarGroup(layer, group));
            }
        }
    }

    /// <summary>(Re)builds the body meshes for <paramref name="galaxy"/>.</summary>
    public void Build(GalaxyFile galaxy)
    {
        DisposeBodies();
        foreach (BodyData body in galaxy.Bodies)
        {
            if (Create(body) is { } draw)
            {
                _bodies.Add(draw);
            }
        }
    }

    /// <summary>
    /// The starfield round <paramref name="centre"/>: three shells at different depths (so the camera's sway gives
    /// parallax), each split into groups that blink in turn.
    /// </summary>
    public void DrawStars(FlatRenderer flat, Vector3 centre, float time)
    {
        for (int layer = 0; layer < StarLayers; layer++)
        {
            // Each shell turns very slowly, the near one fastest.
            Matrix4x4 model = Matrix4x4.CreateRotationY(time * 0.004f * (StarLayers - layer)) * Matrix4x4.CreateTranslation(centre);
            for (int group = 0; group < TwinkleGroups; group++)
            {
                float phase = MathF.Sin((time * (1.1f + (0.37f * group))) + (group * 1.9f) + (layer * 0.7f));
                if (phase > 0.9f || _stars[layer, group] is not { } mesh)
                {
                    continue;
                }

                flat.Draw(mesh, model);
            }
        }
    }

    /// <summary>Every body at <paramref name="time"/>, seen from <paramref name="cameraPosition"/>.</summary>
    public void DrawBodies(FlatRenderer flat, Vector3 cameraPosition, float time) => DrawBodies(flat, cameraPosition, time, Matrix4x4.Identity);

    /// <summary>
    /// Every body with <paramref name="world"/> applied after its own placement (the briefing grows a lone planet
    /// from a dot by scaling about the origin).
    /// </summary>
    public void DrawBodies(FlatRenderer flat, Vector3 cameraPosition, float time, Matrix4x4 world)
    {
        foreach (BodyDraw body in _bodies)
        {
            body.Draw(new WorldFlat(flat, world), cameraPosition, time);
        }
    }

    /// <summary>Passes draws through with an extra world transform.</summary>
    private readonly record struct WorldFlat(FlatRenderer Flat, Matrix4x4 World)
    {
        public void Draw(Mesh mesh, Matrix4x4 model) => Flat.Draw(mesh, model * World);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        DisposeBodies();
        for (int layer = 0; layer < StarLayers; layer++)
        {
            for (int group = 0; group < TwinkleGroups; group++)
            {
                _stars[layer, group]?.Dispose();
                _stars[layer, group] = null;
            }
        }
    }

    private void DisposeBodies()
    {
        foreach (Mesh mesh in _meshes)
        {
            mesh.Dispose();
        }

        _meshes.Clear();
        _bodies.Clear();
    }

    private Mesh Upload(MeshData data)
    {
        Mesh mesh = Mesh.Upload(_gl, data);
        _meshes.Add(mesh);
        return mesh;
    }

    private BodyDraw? Create(BodyData body)
    {
        Vector3 at = body.Position.ToVector3();
        switch (body)
        {
            case PlanetBody planet:
            {
                PlanetParams p = planet.Planet;
                MeshData? rings = PlanetMeshes.Rings(p);
                MeshData? atmosphere = PlanetMeshes.Atmosphere(p);
                List<(Mesh Mesh, MoonData Moon)> moons = [.. p.Moons.Select(m => (Upload(PlanetMeshes.Moon(m)), m))];
                return new PlanetDraw(at, p, Upload(PlanetMeshes.Body(p)), rings is null ? null : Upload(rings),
                    atmosphere is null ? null : Upload(atmosphere), moons);
            }

            case AsteroidBeltBody belt:
                return new SimpleDraw(Upload(GalaxyMeshes.Belt(belt)), time => belt.Shape == BeltShape.Line
                    ? Matrix4x4.CreateTranslation(at + new Vector3(MathF.Sin(time * 0.2f) * belt.Drift, 0f, 0f))
                    : Matrix4x4.CreateRotationY(belt.Drift * time * MathF.PI / 180f) * Matrix4x4.CreateTranslation(at));

            case ArmadaBody armada:
                return new SimpleDraw(Upload(GalaxyMeshes.Armada(armada)), time => Matrix4x4.CreateTranslation(
                    at + new Vector3(0f, MathF.Sin(time * 0.6f) * armada.Drift, MathF.Sin(time * 0.35f) * armada.Drift * 0.6f)));

            case NebulaBody nebula:
                return new SimpleDraw(Upload(GalaxyMeshes.Nebula(nebula)), time =>
                    Matrix4x4.CreateRotationY(time * 0.6f * MathF.PI / 180f) * Matrix4x4.CreateTranslation(at));

            default:
                return null;
        }
    }

    /// <summary>One group of one starfield shell: tiny glowing octahedra on a sphere, a few tints.</summary>
    private static MeshData StarGroup(int layer, int group)
    {
        var b = new MeshBuilder();
        float radius = _layerRadius[layer];
        float size = _layerSize[layer];
        int seed = 9100 + (layer * 31) + group;
        for (int i = 0; i < StarsPerGroup; i++)
        {
            // Uniform on the sphere.
            float z = (Noise.Unit(i, 1, 0, seed) * 2f) - 1f;
            float a = Noise.Unit(i, 2, 0, seed) * MathF.Tau;
            float r = MathF.Sqrt(1f - (z * z));
            Vector3 centre = new Vector3(r * MathF.Cos(a), z, r * MathF.Sin(a)) * radius;

            float pick = Noise.Unit(i, 3, 0, seed);
            Vector3 tint = pick < 0.6f ? new Vector3(1f, 1f, 1f) : pick < 0.8f ? new Vector3(0.7f, 0.8f, 1f) : new Vector3(1f, 0.9f, 0.65f);
            float brightness = 0.45f + (0.55f * Noise.Unit(i, 4, 0, seed));
            var colour = new Vector4(tint * brightness, 0f);
            float s = size * (0.7f + (0.6f * Noise.Unit(i, 5, 0, seed)));

            Vector3 px = centre + new Vector3(s, 0, 0), nx = centre - new Vector3(s, 0, 0);
            Vector3 py = centre + new Vector3(0, s, 0), ny = centre - new Vector3(0, s, 0);
            Vector3 pz = centre + new Vector3(0, 0, s), nz = centre - new Vector3(0, 0, s);
            b.AddTriangle(py, px, pz, colour).AddTriangle(py, pz, nx, colour).AddTriangle(py, nx, nz, colour).AddTriangle(py, nz, px, colour);
            b.AddTriangle(ny, pz, px, colour).AddTriangle(ny, nx, pz, colour).AddTriangle(ny, nz, nx, colour).AddTriangle(ny, px, nz, colour);
        }

        return b.Build();
    }

    private abstract class BodyDraw
    {
        public abstract void Draw(WorldFlat flat, Vector3 cameraPosition, float time);
    }

    private sealed class SimpleDraw(Mesh mesh, Func<float, Matrix4x4> model) : BodyDraw
    {
        public override void Draw(WorldFlat flat, Vector3 cameraPosition, float time) => flat.Draw(mesh, model(time));
    }

    private sealed class PlanetDraw(Vector3 at, PlanetParams planet, Mesh body, Mesh? rings, Mesh? atmosphere,
        List<(Mesh Mesh, MoonData Moon)> moons) : BodyDraw
    {
        public override void Draw(WorldFlat flat, Vector3 cameraPosition, float time)
        {
            float radius = MathF.Max(0.2f, planet.Radius);
            Matrix4x4 scale = Matrix4x4.CreateScale(radius);
            Matrix4x4 translate = Matrix4x4.CreateTranslation(at);
            flat.Draw(body, scale * PlanetMeshes.Spin(planet, time) * translate);
            if (rings is not null)
            {
                flat.Draw(rings, scale * PlanetMeshes.RingTilt(planet) * translate);
            }

            if (atmosphere is not null && Vector3.DistanceSquared(cameraPosition, at) > radius * radius * 1.5f)
            {
                // Faces the camera, pushed back a little so the rim shows round the edge but never across the face.
                Vector3 away = Vector3.Normalize(at - cameraPosition);
                flat.Draw(atmosphere, scale * RailSpace.Orient(at + (away * radius * 0.3f), away, Vector3.UnitY));
            }

            foreach ((Mesh mesh, MoonData moon) in moons)
            {
                float angle = moon.Speed * time * MathF.PI / 180f;
                Vector3 offset = new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle)) * moon.Distance;
                flat.Draw(mesh, Matrix4x4.CreateScale(MathF.Max(0.1f, moon.Radius)) * Matrix4x4.CreateTranslation(at + offset));
            }
        }
    }
}
