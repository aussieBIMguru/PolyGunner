using System.Numerics;
using Silk.NET.OpenGL;

namespace PolyGunner.Engine.Rendering;

/// <summary>Everything a scene needs to draw one redraw of the low-res target.</summary>
/// <param name="Gl">The GL API.</param>
/// <param name="Flat">Flat-shaded mesh renderer.</param>
/// <param name="Settings">Active retro settings.</param>
/// <param name="TargetSize">Low-res target size in pixels.</param>
/// <param name="Aspect">Display aspect (width/height) to build projections with.</param>
public sealed record RenderContext(GL Gl, FlatRenderer Flat, RetroSettings Settings, Vector2 TargetSize, float Aspect);
