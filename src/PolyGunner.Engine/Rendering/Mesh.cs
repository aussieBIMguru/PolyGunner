using Silk.NET.OpenGL;

namespace PolyGunner.Engine.Rendering;

/// <summary>A GPU-resident, non-indexed triangle mesh in the <see cref="MeshBuilder"/> vertex layout.</summary>
public sealed class Mesh : IDisposable
{
    private readonly GL _gl;
    private readonly uint _vao;
    private readonly uint _vbo;
    private bool _disposed;

    private Mesh(GL gl, uint vao, uint vbo, int vertexCount)
    {
        _gl = gl;
        _vao = vao;
        _vbo = vbo;
        VertexCount = vertexCount;
    }

    /// <summary>Number of vertices drawn.</summary>
    public int VertexCount { get; }

    /// <summary>Number of triangles drawn (for the polygon budget meter).</summary>
    public int TriangleCount => VertexCount / 3;

    /// <summary>Uploads mesh data to the GPU.</summary>
    public static unsafe Mesh Upload(GL gl, MeshData data)
    {
        uint vao = gl.GenVertexArray();
        gl.BindVertexArray(vao);

        uint vbo = gl.GenBuffer();
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, vbo);

        fixed (float* pointer = data.Vertices)
        {
            gl.BufferData(
                BufferTargetARB.ArrayBuffer,
                (nuint)(data.Vertices.Length * sizeof(float)),
                pointer,
                BufferUsageARB.StaticDraw);
        }

        const uint stride = MeshBuilder.FloatsPerVertex * sizeof(float);

        // location 0: position
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, (void*)0);

        // location 1: face normal
        gl.EnableVertexAttribArray(1);
        gl.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, stride, (void*)(3 * sizeof(float)));

        // location 2: colour (alpha = lit factor)
        gl.EnableVertexAttribArray(2);
        gl.VertexAttribPointer(2, 4, VertexAttribPointerType.Float, false, stride, (void*)(6 * sizeof(float)));

        gl.BindVertexArray(0);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, 0);

        return new Mesh(gl, vao, vbo, data.VertexCount);
    }

    /// <summary>Issues the draw call. Assumes a compatible shader is bound.</summary>
    public void Draw()
    {
        if (VertexCount == 0)
        {
            return;
        }

        _gl.BindVertexArray(_vao);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, (uint)VertexCount);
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
        _disposed = true;
    }
}
