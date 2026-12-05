using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Data;
using Silk.NET.OpenGL;

namespace PolyGunner.Game.World;

/// <summary>
/// Rain, snow or ash around the camera. One block of particles is built once; it's drawn as a few world-fixed tiles
/// round the camera that slide down (and with the wind) together and wrap, so the weather costs a handful of draw calls
/// and never needs rebuilding. Lightning (rain only) is timed here too; the scene brightens the light while it flashes.
/// </summary>
public sealed class WeatherRenderer : IDisposable
{
    /// <summary>Block size across and along the rail.</summary>
    public const float BlockWidth = 64f;

    /// <summary>Block height.</summary>
    public const float BlockHeight = 44f;

    private readonly WeatherData? _weather;
    private readonly Random _random = new(7);
    private Mesh? _block;
    private float _time;
    private float _nextLightning = 6f;
    private float _flash;
    private float _thunderIn = -1f;

    /// <summary>Creates the renderer for a level's weather (null: clear skies, nothing drawn).</summary>
    public WeatherRenderer(WeatherData? weather)
    {
        _weather = weather;
    }

    /// <summary>0..1 brightness of a lightning flash right now (0 most of the time).</summary>
    public float Flash => _flash;

    /// <summary>True for the step a thunderclap should be heard (a moment after the flash).</summary>
    public bool ThunderNow { get; private set; }

    /// <summary>Particles in one block for a weather setting (exposed for tests).</summary>
    public static int ParticleCount(WeatherData weather) => weather.Kind switch
    {
        WeatherKind.Rain => (int)(140 + (520 * Math.Clamp(weather.Intensity, 0f, 1f))),
        _ => (int)(90 + (330 * Math.Clamp(weather.Intensity, 0f, 1f))),
    };

    /// <summary>Fall speed in units per second.</summary>
    public static float FallSpeed(WeatherKind kind) => kind switch
    {
        WeatherKind.Rain => 34f,
        WeatherKind.Snow => 4.5f,
        _ => 3f,
    };

    /// <summary>Builds the particle block.</summary>
    public void Load(GL gl)
    {
        if (_weather is null)
        {
            return;
        }

        _block = Mesh.Upload(gl, BuildBlock(_weather));
    }

    /// <summary>Advances the fall and the lightning.</summary>
    public void Update(float deltaSeconds)
    {
        _time += deltaSeconds;
        ThunderNow = false;
        _flash = MathF.Max(0f, _flash - (deltaSeconds * 5f));

        if (_weather is not { Kind: WeatherKind.Rain, Lightning: true })
        {
            return;
        }

        _nextLightning -= deltaSeconds;
        if (_nextLightning <= 0f)
        {
            // A flash, often with a second flicker, then thunder a moment later.
            _flash = 1f;
            _nextLightning = 7f + (_random.NextSingle() * 9f);
            _thunderIn = 0.4f + (_random.NextSingle() * 1.2f);
        }
        else if (_flash is > 0.3f and < 0.45f && _random.NextSingle() < 0.25f)
        {
            _flash = 0.9f;
        }

        if (_thunderIn > 0f)
        {
            _thunderIn -= deltaSeconds;
            if (_thunderIn <= 0f)
            {
                ThunderNow = true;
            }
        }
    }

    /// <summary>Draws the tiles round the camera.</summary>
    public void Draw(FlatRenderer flat, Vector3 camera)
    {
        if (_block is null || _weather is null)
        {
            return;
        }

        // The whole field slides down and with the wind; tiles are laid on a world grid shifted by that slide.
        var slide = new Vector3(_weather.Wind * _time, -FallSpeed(_weather.Kind) * _time, 0f);
        Vector3 local = camera - slide;
        float x0 = MathF.Floor((local.X / BlockWidth) - 0.5f) * BlockWidth;
        float y0 = MathF.Floor((local.Y / BlockHeight) - 0.5f) * BlockHeight;
        float z0 = MathF.Floor((local.Z / BlockWidth) - 0.5f) * BlockWidth;

        for (int i = 0; i < 2; i++)
        {
            for (int j = 0; j < 2; j++)
            {
                for (int k = 0; k < 2; k++)
                {
                    var origin = new Vector3(x0 + (i * BlockWidth), y0 + (j * BlockHeight), z0 + (k * BlockWidth)) + slide;
                    flat.Draw(_block, Matrix4x4.CreateTranslation(origin));
                }
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _block?.Dispose();
        _block = null;
    }

    /// <summary>One block of particles, corner at the origin.</summary>
    public static MeshData BuildBlock(WeatherData weather)
    {
        var b = new MeshBuilder();
        var random = new Random(weather.Kind switch { WeatherKind.Rain => 11, WeatherKind.Snow => 23, _ => 37 });
        int count = ParticleCount(weather);

        // Rain catches a little light (so it sits in the scene at night); flakes are brighter.
        Vector4 rain = new(0.62f, 0.7f, 0.82f, 0.35f);
        Vector4 snow = new(0.95f, 0.97f, 1f, 0.25f);
        Vector4 ash = new(0.42f, 0.4f, 0.4f, 0.6f);
        Vector4 ember = Palette.Glow(1f, 0.55f, 0.15f);

        // Rain slants with the wind as it falls.
        float slant = weather.Wind / FallSpeed(weather.Kind);

        for (int i = 0; i < count; i++)
        {
            var p = new Vector3(random.NextSingle() * BlockWidth, random.NextSingle() * BlockHeight, random.NextSingle() * BlockWidth);
            switch (weather.Kind)
            {
                case WeatherKind.Rain:
                {
                    const float length = 1.6f, half = 0.035f;
                    var top = new Vector3(p.X + (slant * length), p.Y + length, p.Z);
                    // A crossed pair of thin quads, so it reads from any side.
                    b.AddQuadFacing(p - new Vector3(half, 0f, 0f), p + new Vector3(half, 0f, 0f), top + new Vector3(half, 0f, 0f), top - new Vector3(half, 0f, 0f), rain, Vector3.UnitZ);
                    b.AddQuadFacing(p - new Vector3(half, 0f, 0f), p + new Vector3(half, 0f, 0f), top + new Vector3(half, 0f, 0f), top - new Vector3(half, 0f, 0f), rain, -Vector3.UnitZ);
                    b.AddQuadFacing(p - new Vector3(0f, 0f, half), p + new Vector3(0f, 0f, half), top + new Vector3(0f, 0f, half), top - new Vector3(0f, 0f, half), rain, Vector3.UnitX);
                    b.AddQuadFacing(p - new Vector3(0f, 0f, half), p + new Vector3(0f, 0f, half), top + new Vector3(0f, 0f, half), top - new Vector3(0f, 0f, half), rain, -Vector3.UnitX);
                    break;
                }

                default:
                {
                    bool glowing = weather.Kind == WeatherKind.Ash && random.NextSingle() < 0.12f;
                    Vector4 colour = weather.Kind == WeatherKind.Snow ? snow : glowing ? ember : ash;
                    float size = weather.Kind == WeatherKind.Snow ? 0.13f + (random.NextSingle() * 0.08f) : 0.1f + (random.NextSingle() * 0.08f);
                    Flake(b, p, size, colour, random.NextSingle() * MathF.Tau);
                    break;
                }
            }
        }

        return b.Build();
    }

    /// <summary>A tiny double-sided diamond, turned so it isn't edge-on to the camera.</summary>
    private static void Flake(MeshBuilder b, Vector3 centre, float size, Vector4 colour, float turn)
    {
        var across = new Vector3(MathF.Cos(turn), 0f, MathF.Sin(turn)) * size;
        var up = new Vector3(0f, size, 0f);
        Vector3 normal = Vector3.Cross(across, up);
        b.AddQuadFacing(centre - up, centre + across, centre + up, centre - across, colour, normal);
        b.AddQuadFacing(centre - up, centre + across, centre + up, centre - across, colour, -normal);
    }
}
