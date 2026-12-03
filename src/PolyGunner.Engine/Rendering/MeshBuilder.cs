using System.Numerics;

namespace PolyGunner.Engine.Rendering;

/// <summary>
/// CPU-side mesh data ready to upload: interleaved, non-indexed triangles.
/// Layout per vertex: position (3), face normal (3), colour RGBA (4).
/// </summary>
/// <param name="Vertices">Interleaved vertex floats.</param>
/// <param name="VertexCount">Number of vertices (always a multiple of 3).</param>
public sealed record MeshData(float[] Vertices, int VertexCount)
{
    /// <summary>Number of triangles in the mesh.</summary>
    public int TriangleCount => VertexCount / 3;

    /// <summary>
    /// A copy with every vertex set to <paramref name="colour"/>, keeping the geometry and normals.
    /// Used for hit flashes (pass a <see cref="Palette.Glow"/> white) and silhouettes.
    /// </summary>
    public MeshData Recoloured(Vector4 colour)
    {
        float[] vertices = [.. Vertices];
        for (int i = 6; i < vertices.Length; i += MeshBuilder.FloatsPerVertex)
        {
            vertices[i] = colour.X;
            vertices[i + 1] = colour.Y;
            vertices[i + 2] = colour.Z;
            vertices[i + 3] = colour.W;
        }

        return new MeshData(vertices, VertexCount);
    }
}

/// <summary>
/// Builds flat-shaded low-poly meshes in code. Every triangle gets its own three vertices
/// carrying the face normal, which gives hard Super FX-style facets with no smoothing.
/// </summary>
/// <remarks>
/// Winding: <see cref="AddTriangle"/> treats counter-clockwise (seen from outside) as the front face.
/// The <c>Facing</c> variants take an outward hint and fix the winding for you, which is the
/// easiest way to author hand-written vertex lists without culling surprises.
/// </remarks>
public sealed class MeshBuilder
{
    /// <summary>Floats per vertex: position (3) + normal (3) + colour (4).</summary>
    public const int FloatsPerVertex = 10;

    /// <summary>Triangles with a smaller cross-product length than this are skipped as degenerate.</summary>
    private const float DegenerateEpsilon = 1e-8f;

    private readonly List<float> _vertices = [];

    /// <summary>Triangles added so far.</summary>
    public int TriangleCount => _vertices.Count / (FloatsPerVertex * 3);

    /// <summary>Degenerate (zero-area) triangles that were ignored.</summary>
    public int SkippedTriangles { get; private set; }

    /// <summary>Adds a triangle. Counter-clockwise winding (seen from the front) is the visible side.</summary>
    public MeshBuilder AddTriangle(Vector3 a, Vector3 b, Vector3 c, Vector4 colour)
    {
        Vector3 cross = Vector3.Cross(b - a, c - a);
        if (cross.LengthSquared() < DegenerateEpsilon)
        {
            SkippedTriangles++;
            return this;
        }

        Vector3 normal = Vector3.Normalize(cross);
        AppendVertex(a, normal, colour);
        AppendVertex(b, normal, colour);
        AppendVertex(c, normal, colour);
        return this;
    }

    /// <summary>
    /// Adds a triangle whose visible side faces along <paramref name="outward"/>, flipping winding if needed.
    /// </summary>
    public MeshBuilder AddTriangleFacing(Vector3 a, Vector3 b, Vector3 c, Vector4 colour, Vector3 outward)
    {
        Vector3 cross = Vector3.Cross(b - a, c - a);
        return Vector3.Dot(cross, outward) >= 0f
            ? AddTriangle(a, b, c, colour)
            : AddTriangle(a, c, b, colour);
    }

    /// <summary>Adds a planar quad a-b-c-d (counter-clockwise from the front).</summary>
    public MeshBuilder AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector4 colour) =>
        AddTriangle(a, b, c, colour).AddTriangle(a, c, d, colour);

    /// <summary>Adds a planar quad a-b-c-d whose visible side faces along <paramref name="outward"/>.</summary>
    public MeshBuilder AddQuadFacing(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector4 colour, Vector3 outward) =>
        AddTriangleFacing(a, b, c, colour, outward).AddTriangleFacing(a, c, d, colour, outward);

    /// <summary>Adds an axis-aligned box. Optional <paramref name="topColour"/> tints the +Y face.</summary>
    public MeshBuilder AddBox(Vector3 min, Vector3 max, Vector4 colour, Vector4? topColour = null)
    {
        Vector3 p000 = new(min.X, min.Y, min.Z), p100 = new(max.X, min.Y, min.Z);
        Vector3 p010 = new(min.X, max.Y, min.Z), p110 = new(max.X, max.Y, min.Z);
        Vector3 p001 = new(min.X, min.Y, max.Z), p101 = new(max.X, min.Y, max.Z);
        Vector3 p011 = new(min.X, max.Y, max.Z), p111 = new(max.X, max.Y, max.Z);

        AddQuadFacing(p000, p001, p011, p010, colour, -Vector3.UnitX);
        AddQuadFacing(p100, p110, p111, p101, colour, Vector3.UnitX);
        AddQuadFacing(p000, p100, p101, p001, colour, -Vector3.UnitY);
        AddQuadFacing(p010, p011, p111, p110, topColour ?? colour, Vector3.UnitY);
        AddQuadFacing(p000, p010, p110, p100, colour, -Vector3.UnitZ);
        AddQuadFacing(p001, p101, p111, p011, colour, Vector3.UnitZ);
        return this;
    }

    /// <summary>Snapshots the current geometry into upload-ready mesh data.</summary>
    public MeshData Build() => new([.. _vertices], _vertices.Count / FloatsPerVertex);

    private void AppendVertex(Vector3 position, Vector3 normal, Vector4 colour)
    {
        _vertices.Add(position.X);
        _vertices.Add(position.Y);
        _vertices.Add(position.Z);
        _vertices.Add(normal.X);
        _vertices.Add(normal.Y);
        _vertices.Add(normal.Z);
        _vertices.Add(colour.X);
        _vertices.Add(colour.Y);
        _vertices.Add(colour.Z);
        _vertices.Add(colour.W);
    }
}
