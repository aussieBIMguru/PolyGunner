using System.Numerics;
using System.Reflection;
using Silk.NET.OpenGL;

namespace PolyGunner.Engine.Rendering;

/// <summary>A linked GLSL program with cached uniform locations.</summary>
public sealed class ShaderProgram : IDisposable
{
    private readonly GL _gl;
    private readonly Dictionary<string, int> _uniformLocations = new();
    private bool _disposed;

    /// <summary>Compiles and links a program from GLSL source.</summary>
    /// <exception cref="InvalidOperationException">Compilation or linking failed; the message contains the GL log.</exception>
    public ShaderProgram(GL gl, string vertexSource, string fragmentSource, string name)
    {
        _gl = gl;
        Name = name;

        uint vertex = Compile(ShaderType.VertexShader, vertexSource);
        uint fragment = Compile(ShaderType.FragmentShader, fragmentSource);

        Handle = _gl.CreateProgram();
        _gl.AttachShader(Handle, vertex);
        _gl.AttachShader(Handle, fragment);
        _gl.LinkProgram(Handle);

        _gl.GetProgram(Handle, ProgramPropertyARB.LinkStatus, out int linked);

        _gl.DetachShader(Handle, vertex);
        _gl.DetachShader(Handle, fragment);
        _gl.DeleteShader(vertex);
        _gl.DeleteShader(fragment);

        if (linked == 0)
        {
            string log = _gl.GetProgramInfoLog(Handle);
            _gl.DeleteProgram(Handle);
            throw new InvalidOperationException($"Shader program '{name}' failed to link:\n{log}");
        }
    }

    /// <summary>GL program handle.</summary>
    public uint Handle { get; }

    /// <summary>Name used in error messages.</summary>
    public string Name { get; }

    /// <summary>
    /// Loads "<paramref name="name"/>.vert.glsl" and "<paramref name="name"/>.frag.glsl" embedded in the engine assembly.
    /// </summary>
    public static ShaderProgram FromEmbedded(GL gl, string name) =>
        new(gl, ReadEmbedded($"{name}.vert.glsl"), ReadEmbedded($"{name}.frag.glsl"), name);

    /// <summary>Binds this program.</summary>
    public void Use() => _gl.UseProgram(Handle);

    public void Set(string uniform, int value) => _gl.Uniform1(Location(uniform), value);

    public void Set(string uniform, float value) => _gl.Uniform1(Location(uniform), value);

    public void Set(string uniform, bool value) => _gl.Uniform1(Location(uniform), value ? 1 : 0);

    public void Set(string uniform, Vector2 value) => _gl.Uniform2(Location(uniform), value.X, value.Y);

    public void Set(string uniform, Vector3 value) => _gl.Uniform3(Location(uniform), value.X, value.Y, value.Z);

    /// <summary>Uploads an array of vec4s to <c>uniform vec4 name[n]</c>.</summary>
    public unsafe void Set(string uniform, ReadOnlySpan<Vector4> values)
    {
        fixed (Vector4* pointer = values)
        {
            _gl.Uniform4(Location(uniform), (uint)values.Length, (float*)pointer);
        }
    }

    /// <summary>Uploads an array of vec3s to <c>uniform vec3 name[n]</c>.</summary>
    public unsafe void Set(string uniform, ReadOnlySpan<Vector3> values)
    {
        fixed (Vector3* pointer = values)
        {
            _gl.Uniform3(Location(uniform), (uint)values.Length, (float*)pointer);
        }
    }

    /// <summary>
    /// Uploads a System.Numerics matrix without transposing. System.Numerics is row-major with row vectors;
    /// GL reads the same memory column-major, so in GLSL write <c>uMatrix * vec4(...)</c> as usual.
    /// </summary>
    public unsafe void Set(string uniform, Matrix4x4 value) =>
        _gl.UniformMatrix4(Location(uniform), 1, false, (float*)&value);

    private int Location(string uniform)
    {
        if (!_uniformLocations.TryGetValue(uniform, out int location))
        {
            // -1 is a valid "ignore" location in GL, so unused/optimised-out uniforms are harmless.
            location = _gl.GetUniformLocation(Handle, uniform);
            _uniformLocations[uniform] = location;
        }

        return location;
    }

    private uint Compile(ShaderType type, string source)
    {
        uint shader = _gl.CreateShader(type);
        _gl.ShaderSource(shader, source);
        _gl.CompileShader(shader);
        _gl.GetShader(shader, ShaderParameterName.CompileStatus, out int compiled);

        if (compiled == 0)
        {
            string log = _gl.GetShaderInfoLog(shader);
            _gl.DeleteShader(shader);
            throw new InvalidOperationException($"{type} in '{Name}' failed to compile:\n{log}");
        }

        return shader;
    }

    private static string ReadEmbedded(string fileName)
    {
        string resourceName = $"Shaders.{fileName}";
        Assembly assembly = typeof(ShaderProgram).Assembly;

        using Stream? stream = assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            throw new InvalidOperationException(
                $"Embedded shader '{resourceName}' not found. Available: {string.Join(", ", assembly.GetManifestResourceNames())}");
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _gl.DeleteProgram(Handle);
        _disposed = true;
    }
}
