using System.Numerics;
using Silk.NET.OpenGL;

namespace PolyGunner.Engine.Rendering;

/// <summary>
/// Draws flat-shaded meshes with one directional light, optional light banding and vertex snapping.
/// Usage per scene redraw: <c>Begin</c> once, then <see cref="Draw"/> per object.
/// </summary>
public sealed class FlatRenderer : IDisposable
{
    private readonly ShaderProgram _shader;
    private Matrix4x4 _viewProjection = Matrix4x4.Identity;
    private DistanceFade? _fade;

    /// <summary>Creates the renderer and compiles its shader.</summary>
    public FlatRenderer(GL gl)
    {
        _shader = ShaderProgram.FromEmbedded(gl, "flat");
    }

    /// <summary>Triangles submitted since the last <c>Begin</c> (polygon budget meter).</summary>
    public int TrianglesThisFrame { get; private set; }

    /// <summary>Sets per-frame state.</summary>
    /// <param name="camera">Camera to view from.</param>
    /// <param name="aspect">Display aspect of the target.</param>
    /// <param name="targetSize">Low-res target size in pixels, used for vertex snapping.</param>
    /// <param name="lighting">Scene light.</param>
    /// <param name="settings">Retro settings (banding, snapping).</param>
    /// <param name="fade">Distance fade, or null for none.</param>
    public void Begin(Camera camera, float aspect, Vector2 targetSize, SceneLighting lighting, RetroSettings settings, DistanceFade? fade = null) =>
        Begin(camera.View, camera.Projection(aspect), camera.Position, targetSize, lighting, settings.LightLevels, settings.VertexSnap, fade);

    /// <summary>Sets per-frame state from explicit matrices (orthographic and oblique views in the editor).</summary>
    /// <param name="view">World to view.</param>
    /// <param name="projection">View to clip.</param>
    /// <param name="cameraPosition">World position the distance fade measures from.</param>
    /// <param name="targetSize">Target size in pixels, used for vertex snapping.</param>
    /// <param name="lighting">Scene light.</param>
    /// <param name="lightLevels">Light bands (0 = smooth).</param>
    /// <param name="snap">Snap vertices to the target's pixel grid.</param>
    /// <param name="fade">Distance fade, or null for none.</param>
    public void Begin(Matrix4x4 view, Matrix4x4 projection, Vector3 cameraPosition, Vector2 targetSize, SceneLighting lighting,
        int lightLevels, bool snap, DistanceFade? fade = null)
    {
        _viewProjection = view * projection;
        TrianglesThisFrame = 0;
        _fade = fade;

        _shader.Use();
        _shader.Set("uLightDirection", Vector3.Normalize(lighting.Direction));
        _shader.Set("uAmbient", lighting.Ambient);
        _shader.Set("uBrightness", lighting.Brightness);
        _shader.Set("uPointCount", 0);
        _shader.Set("uLightLevels", (float)lightLevels);
        _shader.Set("uSnap", snap);
        _shader.Set("uSnapResolution", targetSize);
        _shader.Set("uCameraPosition", cameraPosition);
        SetFadeEnabled(true);
    }

    /// <summary>
    /// Turns the distance fade off (for the sky and backdrop, which are far away by design) or back on.
    /// Has no effect when this frame has no fade.
    /// </summary>
    public void SetFadeEnabled(bool enabled)
    {
        bool on = enabled && _fade is not null;
        _shader.Set("uFadeOn", on);
        if (on)
        {
            DistanceFade fade = _fade!.Value;
            _shader.Set("uFadeColour", fade.Colour);
            _shader.Set("uFadeRange", new Vector2(fade.Start, fade.End));
        }
    }

    /// <summary>Most point lights a frame can use (the shader's array size).</summary>
    public const int MaxPointLights = 24;

    private readonly Vector4[] _pointPositions = new Vector4[MaxPointLights];
    private readonly Vector3[] _pointColours = new Vector3[MaxPointLights];

    /// <summary>
    /// Sets the point lights for what's drawn next (up to <see cref="MaxPointLights"/>; extra ones are dropped). Pass an
    /// empty span to switch them off (the sky and backdrop shouldn't catch them).
    /// </summary>
    public void SetPointLights(ReadOnlySpan<PointLight> lights)
    {
        int count = Math.Min(lights.Length, MaxPointLights);
        for (int i = 0; i < count; i++)
        {
            _pointPositions[i] = new Vector4(lights[i].Position, MathF.Max(0.1f, lights[i].Radius));
            _pointColours[i] = lights[i].Colour;
        }

        _shader.Set("uPointCount", count);
        if (count > 0)
        {
            _shader.Set("uPointPosition", _pointPositions.AsSpan(0, count));
            _shader.Set("uPointColour", _pointColours.AsSpan(0, count));
        }
    }

    /// <summary>Draws a mesh with the given model (object-to-world) matrix.</summary>
    /// <remarks>
    /// Normals are transformed by the model's upper 3x3. That is exact for rotation + uniform scale,
    /// and still correct for axis-aligned non-uniform scale on boxes. Avoid skew.
    /// </remarks>
    public void Draw(Mesh mesh, Matrix4x4 model)
    {
        _shader.Set("uModel", model);
        _shader.Set("uModelViewProjection", model * _viewProjection);
        mesh.Draw();
        TrianglesThisFrame += mesh.TriangleCount;
    }

    /// <inheritdoc />
    public void Dispose() => _shader.Dispose();
}

/// <summary>A single directional light plus ambient.</summary>
/// <param name="Direction">Direction the light travels (from the sun toward the ground).</param>
/// <param name="Ambient">Minimum brightness on faces turned away from the light (0..1).</param>
/// <param name="Brightness">Scales sun and ambient together: 1 by day, lower at night. Glowing faces are unaffected.</param>
public readonly record struct SceneLighting(Vector3 Direction, float Ambient, float Brightness = 1f);

/// <summary>A point of light (a shot, an explosion, a glowing part) for dark scenes.</summary>
/// <param name="Position">World position.</param>
/// <param name="Colour">Colour times intensity (1 = full brightness at the centre).</param>
/// <param name="Radius">How far it reaches.</param>
public readonly record struct PointLight(Vector3 Position, Vector3 Colour, float Radius);

/// <summary>Distant geometry fades toward a colour, in hard bands.</summary>
/// <param name="Colour">The colour things fade to (usually the horizon).</param>
/// <param name="Start">Distance where the fade begins.</param>
/// <param name="End">Distance where it's complete.</param>
public readonly record struct DistanceFade(Vector3 Colour, float Start, float End);
