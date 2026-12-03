using System.Numerics;
using Silk.NET.OpenGL;

namespace PolyGunner.Engine.Rendering;

/// <summary>
/// Draws flat-shaded meshes with one directional light, optional light banding and vertex snapping.
/// Usage per scene redraw: <see cref="Begin"/> once, then <see cref="Draw"/> per object.
/// </summary>
public sealed class FlatRenderer : IDisposable
{
    private readonly ShaderProgram _shader;
    private Matrix4x4 _viewProjection = Matrix4x4.Identity;

    /// <summary>Creates the renderer and compiles its shader.</summary>
    public FlatRenderer(GL gl)
    {
        _shader = ShaderProgram.FromEmbedded(gl, "flat");
    }

    /// <summary>Triangles submitted since the last <see cref="Begin"/> (polygon budget meter).</summary>
    public int TrianglesThisFrame { get; private set; }

    /// <summary>Sets per-frame state.</summary>
    /// <param name="camera">Camera to view from.</param>
    /// <param name="aspect">Display aspect of the target.</param>
    /// <param name="targetSize">Low-res target size in pixels, used for vertex snapping.</param>
    /// <param name="lighting">Scene light.</param>
    /// <param name="settings">Retro settings (banding, snapping).</param>
    public void Begin(Camera camera, float aspect, Vector2 targetSize, SceneLighting lighting, RetroSettings settings)
    {
        _viewProjection = camera.View * camera.Projection(aspect);
        TrianglesThisFrame = 0;

        _shader.Use();
        _shader.Set("uLightDirection", Vector3.Normalize(lighting.Direction));
        _shader.Set("uAmbient", lighting.Ambient);
        _shader.Set("uLightLevels", (float)settings.LightLevels);
        _shader.Set("uSnap", settings.VertexSnap);
        _shader.Set("uSnapResolution", targetSize);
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
public readonly record struct SceneLighting(Vector3 Direction, float Ambient);
