using System.Numerics;
using Silk.NET.OpenGL;

namespace PolyGunner.Engine.Rendering;

/// <summary>
/// The low-resolution offscreen framebuffer the 3D scene is drawn into, and the pass that
/// scales it up to the window with nearest-neighbour filtering, letterboxing and optional
/// 15-bit colour quantisation.
/// </summary>
/// <remarks>
/// The target keeps its contents between scene redraws, which is what lets the scene refresh
/// at 15–20 Hz while the window still presents every frame.
/// </remarks>
public sealed class RetroTarget : IDisposable
{
    private readonly GL _gl;
    private readonly ShaderProgram _presentShader;
    private readonly uint _emptyVao;

    private uint _framebuffer;
    private uint _colourTexture;
    private uint _depthBuffer;
    private bool _disposed;

    /// <summary>Creates the present shader. The framebuffer is created on the first <see cref="EnsureSize"/>.</summary>
    public RetroTarget(GL gl)
    {
        _gl = gl;
        _presentShader = ShaderProgram.FromEmbedded(gl, "present");

        // Core profile needs a VAO bound even for attribute-less draws.
        _emptyVao = _gl.GenVertexArray();
    }

    /// <summary>Current target width in pixels.</summary>
    public int Width { get; private set; }

    /// <summary>Current target height in pixels.</summary>
    public int Height { get; private set; }

    /// <summary>Target size as a vector.</summary>
    public Vector2 Size => new(Width, Height);

    /// <summary>
    /// (Re)creates the framebuffer if the size changed. Returns true when it was recreated,
    /// meaning its contents are undefined and the scene must be redrawn.
    /// </summary>
    public bool EnsureSize(int width, int height)
    {
        width = Math.Max(1, width);
        height = Math.Max(1, height);

        if (_framebuffer != 0 && width == Width && height == Height)
        {
            return false;
        }

        DeleteFramebuffer();
        CreateFramebuffer(width, height);
        Width = width;
        Height = height;
        return true;
    }

    /// <summary>Binds the low-res target and clears it, ready for scene drawing.</summary>
    public void BeginScene(Vector3 clearColour)
    {
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _framebuffer);
        _gl.Viewport(0, 0, (uint)Width, (uint)Height);

        _gl.ClearColor(clearColour.X, clearColour.Y, clearColour.Z, 1f);
        _gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

        _gl.Enable(EnableCap.DepthTest);
        _gl.Enable(EnableCap.CullFace);
        _gl.CullFace(GLEnum.Back);
        _gl.FrontFace(GLEnum.Ccw);
    }

    /// <summary>Unbinds the low-res target.</summary>
    public void EndScene() => _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);

    /// <summary>Scales the low-res image up to the window.</summary>
    /// <param name="windowWidth">Window framebuffer width.</param>
    /// <param name="windowHeight">Window framebuffer height.</param>
    /// <param name="displayAspect">Aspect to letterbox to (0 = fill window).</param>
    /// <param name="quantise15Bit">Apply 5-bit-per-channel colour quantisation.</param>
    /// <returns>The letterboxed rectangle the image was drawn into (for the HUD pass).</returns>
    public ViewportRect Present(int windowWidth, int windowHeight, float displayAspect, bool quantise15Bit)
    {
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        _gl.Disable(EnableCap.DepthTest);
        _gl.Disable(EnableCap.CullFace);

        // Clear the whole window black for the letterbox bars.
        _gl.Viewport(0, 0, (uint)windowWidth, (uint)windowHeight);
        _gl.ClearColor(0f, 0f, 0f, 1f);
        _gl.Clear(ClearBufferMask.ColorBufferBit);

        ViewportRect rect = Letterbox.Fit(windowWidth, windowHeight, displayAspect);
        if (rect.Width <= 0 || rect.Height <= 0)
        {
            return rect;
        }

        _gl.Viewport(rect.X, rect.Y, (uint)rect.Width, (uint)rect.Height);

        _presentShader.Use();
        _presentShader.Set("uScene", 0);
        _presentShader.Set("uQuantise", quantise15Bit);

        _gl.ActiveTexture(TextureUnit.Texture0);
        _gl.BindTexture(TextureTarget.Texture2D, _colourTexture);

        _gl.BindVertexArray(_emptyVao);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
        _gl.BindVertexArray(0);

        return rect;
    }

    private unsafe void CreateFramebuffer(int width, int height)
    {
        _framebuffer = _gl.GenFramebuffer();
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _framebuffer);

        // Colour: nearest filtering is the whole point - crisp, chunky pixels when scaled up.
        _colourTexture = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2D, _colourTexture);
        _gl.TexImage2D(
            TextureTarget.Texture2D, 0, InternalFormat.Rgba8,
            (uint)width, (uint)height, 0,
            PixelFormat.Rgba, PixelType.UnsignedByte, (void*)0);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        _gl.FramebufferTexture2D(
            FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0,
            TextureTarget.Texture2D, _colourTexture, 0);

        // Depth
        _depthBuffer = _gl.GenRenderbuffer();
        _gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, _depthBuffer);
        _gl.RenderbufferStorage(RenderbufferTarget.Renderbuffer, InternalFormat.DepthComponent24, (uint)width, (uint)height);
        _gl.FramebufferRenderbuffer(
            FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment,
            RenderbufferTarget.Renderbuffer, _depthBuffer);

        GLEnum status = _gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer);

        _gl.BindTexture(TextureTarget.Texture2D, 0);
        _gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, 0);
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);

        if (status != GLEnum.FramebufferComplete)
        {
            throw new InvalidOperationException($"Retro framebuffer {width}x{height} is incomplete: {status}");
        }
    }

    private void DeleteFramebuffer()
    {
        if (_framebuffer == 0)
        {
            return;
        }

        _gl.DeleteFramebuffer(_framebuffer);
        _gl.DeleteTexture(_colourTexture);
        _gl.DeleteRenderbuffer(_depthBuffer);
        _framebuffer = _colourTexture = _depthBuffer = 0;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        DeleteFramebuffer();
        _gl.DeleteVertexArray(_emptyVao);
        _presentShader.Dispose();
        _disposed = true;
    }
}
