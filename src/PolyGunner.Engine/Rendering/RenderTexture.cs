using System.Numerics;
using Silk.NET.OpenGL;

namespace PolyGunner.Engine.Rendering;

/// <summary>
/// An offscreen colour + depth target that can be shown as a texture (the editor's viewports and previews).
/// Nearest-neighbour sampled, so a small target drawn large stays crisp and blocky.
/// </summary>
public sealed class RenderTexture : IDisposable
{
    private readonly GL _gl;
    private uint _framebuffer;
    private uint _colour;
    private uint _depth;

    /// <summary>Creates the target (sized on the first <see cref="EnsureSize"/>).</summary>
    public RenderTexture(GL gl)
    {
        _gl = gl;
    }

    public int Width { get; private set; }

    public int Height { get; private set; }

    public Vector2 Size => new(Width, Height);

    /// <summary>The GL texture name, for <c>ImGui.Image</c>.</summary>
    public uint Texture => _colour;

    /// <summary>(Re)creates the buffers if the size changed.</summary>
    public unsafe void EnsureSize(int width, int height)
    {
        width = Math.Max(1, width);
        height = Math.Max(1, height);
        if (_framebuffer != 0 && width == Width && height == Height)
        {
            return;
        }

        Delete();
        Width = width;
        Height = height;

        _colour = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2D, _colour);
        _gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8, (uint)width, (uint)height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, null);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);

        _depth = _gl.GenRenderbuffer();
        _gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, _depth);
        _gl.RenderbufferStorage(RenderbufferTarget.Renderbuffer, InternalFormat.DepthComponent24, (uint)width, (uint)height);

        _framebuffer = _gl.GenFramebuffer();
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _framebuffer);
        _gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, _colour, 0);
        _gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, RenderbufferTarget.Renderbuffer, _depth);
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        _gl.BindTexture(TextureTarget.Texture2D, 0);
    }

    /// <summary>Binds and clears the target with depth testing and back-face culling on.</summary>
    public void Begin(Vector3 clearColour)
    {
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _framebuffer);
        _gl.Viewport(0, 0, (uint)Width, (uint)Height);
        _gl.Disable(EnableCap.ScissorTest);
        _gl.Disable(EnableCap.Blend);
        _gl.ClearColor(clearColour.X, clearColour.Y, clearColour.Z, 1f);
        _gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
        _gl.Enable(EnableCap.DepthTest);
        _gl.Enable(EnableCap.CullFace);
        _gl.CullFace(GLEnum.Back);
        _gl.FrontFace(GLEnum.Ccw);
    }

    /// <summary>Unbinds the target and restores the window viewport.</summary>
    public void End(int windowWidth, int windowHeight)
    {
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        _gl.Viewport(0, 0, (uint)Math.Max(1, windowWidth), (uint)Math.Max(1, windowHeight));
    }

    /// <inheritdoc />
    public void Dispose() => Delete();

    private void Delete()
    {
        if (_framebuffer != 0)
        {
            _gl.DeleteFramebuffer(_framebuffer);
            _gl.DeleteTexture(_colour);
            _gl.DeleteRenderbuffer(_depth);
        }

        _framebuffer = _colour = _depth = 0;
    }
}
