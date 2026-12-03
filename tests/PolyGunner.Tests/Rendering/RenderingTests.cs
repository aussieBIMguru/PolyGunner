using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Meshes;

namespace PolyGunner.Tests.Rendering;

public class MeshBuilderTests
{
    private static readonly Vector4 _white = Palette.Lit(1f, 1f, 1f);

    /// <summary>Reads the face normal stored on the first vertex of triangle <paramref name="triangle"/>.</summary>
    private static Vector3 NormalOf(MeshData data, int triangle)
    {
        int offset = triangle * 3 * MeshBuilder.FloatsPerVertex;
        return new Vector3(data.Vertices[offset + 3], data.Vertices[offset + 4], data.Vertices[offset + 5]);
    }

    [Fact]
    public void AddTriangle_CounterClockwise_NormalFacesViewer()
    {
        MeshData data = new MeshBuilder()
            .AddTriangle(Vector3.Zero, Vector3.UnitX, Vector3.UnitY, _white)
            .Build();

        Assert.Equal(Vector3.UnitZ, NormalOf(data, 0));
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void AddTriangleFacing_EitherWinding_NormalFollowsHint(float hintZ)
    {
        var hint = new Vector3(0f, 0f, hintZ);

        MeshData clockwise = new MeshBuilder().AddTriangleFacing(Vector3.Zero, Vector3.UnitY, Vector3.UnitX, _white, hint).Build();
        MeshData counter = new MeshBuilder().AddTriangleFacing(Vector3.Zero, Vector3.UnitX, Vector3.UnitY, _white, hint).Build();

        Assert.True(Vector3.Dot(NormalOf(clockwise, 0), hint) > 0.99f);
        Assert.True(Vector3.Dot(NormalOf(counter, 0), hint) > 0.99f);
    }

    [Fact]
    public void AddTriangle_Degenerate_IsSkipped()
    {
        var builder = new MeshBuilder().AddTriangle(Vector3.Zero, Vector3.UnitX, Vector3.UnitX * 2f, _white);

        Assert.Equal(0, builder.TriangleCount);
        Assert.Equal(1, builder.SkippedTriangles);
    }

    [Fact]
    public void AddBox_HasTwelveOutwardFacingTriangles()
    {
        var min = new Vector3(-1f, 0f, -1f);
        var max = new Vector3(1f, 2f, 1f);
        Vector3 centre = (min + max) / 2f;

        MeshData data = new MeshBuilder().AddBox(min, max, _white).Build();

        Assert.Equal(12, data.TriangleCount);
        for (int t = 0; t < data.TriangleCount; t++)
        {
            int offset = t * 3 * MeshBuilder.FloatsPerVertex;
            var vertex = new Vector3(data.Vertices[offset], data.Vertices[offset + 1], data.Vertices[offset + 2]);
            Assert.True(Vector3.Dot(NormalOf(data, t), vertex - centre) > 0f, $"Triangle {t} faces inward");
        }
    }
}

public class ShipMeshTests
{
    [Fact]
    public void PlayerFighter_IsWithinSuperFxStyleBudget()
    {
        MeshData ship = ShipMeshes.PlayerFighter();

        Assert.InRange(ship.TriangleCount, 20, 80);
    }

    [Fact]
    public void PlayerFighter_AllNormalsAreUnitLength()
    {
        MeshData ship = ShipMeshes.PlayerFighter();

        for (int v = 0; v < ship.VertexCount; v++)
        {
            int offset = v * MeshBuilder.FloatsPerVertex;
            var normal = new Vector3(ship.Vertices[offset + 3], ship.Vertices[offset + 4], ship.Vertices[offset + 5]);
            Assert.InRange(normal.Length(), 0.999f, 1.001f);
        }
    }
}

public class LetterboxTests
{
    [Fact]
    public void Fit_WideWindow_AddsSideBars()
    {
        ViewportRect rect = Letterbox.Fit(1920, 1080, 4f / 3f);

        Assert.Equal(new ViewportRect(240, 0, 1440, 1080), rect);
    }

    [Fact]
    public void Fit_TallWindow_AddsTopAndBottomBars()
    {
        ViewportRect rect = Letterbox.Fit(800, 1000, 4f / 3f);

        Assert.Equal(new ViewportRect(0, 200, 800, 600), rect);
    }

    [Fact]
    public void Fit_ZeroAspect_FillsWindow()
    {
        Assert.Equal(new ViewportRect(0, 0, 1280, 720), Letterbox.Fit(1280, 720, 0f));
    }

    [Fact]
    public void Fit_MinimisedWindow_ReturnsEmpty()
    {
        Assert.Equal(new ViewportRect(0, 0, 0, 0), Letterbox.Fit(0, 0, 4f / 3f));
    }
}
