using System.Numerics;
using Silk.NET.OpenGL;

namespace PolyGunner.Engine.Rendering;

/// <summary>
/// Immediate-mode 2D overlay drawn every frame (not throttled like the 3D scene).
/// Coordinates are in a fixed low-res virtual canvas, origin top-left, snapped to whole
/// canvas pixels so bars and boxes stay chunky at any window size.
/// </summary>
/// <remarks>Queue shapes with <see cref="Rect"/> and friends, then call <see cref="Flush"/> once.</remarks>
public sealed class HudRenderer : IDisposable
{
    /// <summary>Virtual canvas width in HUD pixels.</summary>
    public const int CanvasWidth = 320;

    /// <summary>Virtual canvas height in HUD pixels.</summary>
    public const int CanvasHeight = 240;

    private const int FloatsPerVertex = 6; // x, y, r, g, b, a

    private readonly GL _gl;
    private readonly ShaderProgram _shader;
    private readonly uint _vao;
    private readonly uint _vbo;
    private readonly List<float> _vertices = [];
    private float[] _uploadBuffer = new float[FloatsPerVertex * 6 * 64];
    private bool _disposed;

    /// <summary>Creates the HUD shader and a streaming vertex buffer.</summary>
    public unsafe HudRenderer(GL gl)
    {
        _gl = gl;
        _shader = ShaderProgram.FromEmbedded(gl, "hud");

        _vao = _gl.GenVertexArray();
        _gl.BindVertexArray(_vao);
        _vbo = _gl.GenBuffer();
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);

        const uint stride = FloatsPerVertex * sizeof(float);
        _gl.EnableVertexAttribArray(0);
        _gl.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, stride, (void*)0);
        _gl.EnableVertexAttribArray(1);
        _gl.VertexAttribPointer(1, 4, VertexAttribPointerType.Float, false, stride, (void*)(2 * sizeof(float)));

        _gl.BindVertexArray(0);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, 0);
    }

    /// <summary>Queues a filled rectangle. Values are rounded to whole canvas pixels.</summary>
    public void Rect(float x, float y, float width, float height, Vector4 colour)
    {
        float x0 = MathF.Round(x), y0 = MathF.Round(y);
        float x1 = MathF.Round(x + width), y1 = MathF.Round(y + height);
        if (x1 <= x0 || y1 <= y0 || colour.W <= 0f)
        {
            return;
        }

        AddVertex(x0, y0, colour);
        AddVertex(x1, y0, colour);
        AddVertex(x1, y1, colour);
        AddVertex(x0, y0, colour);
        AddVertex(x1, y1, colour);
        AddVertex(x0, y1, colour);
    }

    /// <summary>Queues a rectangle outline of the given thickness (drawn inside the bounds).</summary>
    public void Frame(float x, float y, float width, float height, float thickness, Vector4 colour)
    {
        Rect(x, y, width, thickness, colour);
        Rect(x, y + height - thickness, width, thickness, colour);
        Rect(x, y + thickness, thickness, height - (2 * thickness), colour);
        Rect(x + width - thickness, y + thickness, thickness, height - (2 * thickness), colour);
    }

    /// <summary>
    /// A framed horizontal gauge: dark backing, fill from the left by <paramref name="fraction"/>, outline.
    /// </summary>
    public void Gauge(float x, float y, float width, float height, float fraction, Vector4 fill, Vector4 back, Vector4 border)
    {
        Rect(x, y, width, height, back);
        float inner = width - 2f;
        Rect(x + 1f, y + 1f, inner * Math.Clamp(fraction, 0f, 1f), height - 2f, fill);
        Frame(x, y, width, height, 1f, border);
    }

    /// <summary>Draws everything queued this frame into <paramref name="viewport"/>, then clears the queue.</summary>
    public unsafe void Flush(ViewportRect viewport)
    {
        int floatCount = _vertices.Count;
        if (floatCount == 0 || viewport.Width <= 0 || viewport.Height <= 0)
        {
            _vertices.Clear();
            return;
        }

        if (_uploadBuffer.Length < floatCount)
        {
            _uploadBuffer = new float[Math.Max(floatCount, _uploadBuffer.Length * 2)];
        }

        _vertices.CopyTo(_uploadBuffer);

        _gl.Viewport(viewport.X, viewport.Y, (uint)viewport.Width, (uint)viewport.Height);
        _gl.Disable(EnableCap.DepthTest);
        _gl.Disable(EnableCap.CullFace);
        _gl.Enable(EnableCap.Blend);
        _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

        _shader.Use();
        _shader.Set("uCanvas", new Vector2(CanvasWidth, CanvasHeight));

        _gl.BindVertexArray(_vao);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);
        fixed (float* pointer = _uploadBuffer)
        {
            _gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(floatCount * sizeof(float)), pointer, BufferUsageARB.StreamDraw);
        }

        _gl.DrawArrays(PrimitiveType.Triangles, 0, (uint)(floatCount / FloatsPerVertex));

        _gl.BindVertexArray(0);
        _gl.Disable(EnableCap.Blend);
        _vertices.Clear();
    }

    private void AddVertex(float x, float y, Vector4 colour)
    {
        _vertices.Add(x);
        _vertices.Add(y);
        _vertices.Add(colour.X);
        _vertices.Add(colour.Y);
        _vertices.Add(colour.Z);
        _vertices.Add(colour.W);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _gl.DeleteBuffer(_vbo);
        _gl.DeleteVertexArray(_vao);
        _shader.Dispose();
        _disposed = true;
    }
}
