using System.Globalization;
using System.Numerics;

namespace PolyGunner.Game.Data;

/// <summary>A 2D vector as stored in campaign files (<c>{ "x": 1, "y": 2 }</c>).</summary>
public readonly record struct Vec2(float X, float Y)
{
    /// <summary>Converts to a <see cref="Vector2"/>.</summary>
    public Vector2 ToVector2() => new(X, Y);

    /// <summary>Converts from a <see cref="Vector2"/>.</summary>
    public static Vec2 From(Vector2 v) => new(v.X, v.Y);
}

/// <summary>A 3D vector as stored in campaign files (<c>{ "x": 1, "y": 2, "z": 3 }</c>).</summary>
public readonly record struct Vec3(float X, float Y, float Z)
{
    /// <summary>Converts to a <see cref="Vector3"/>.</summary>
    public Vector3 ToVector3() => new(X, Y, Z);

    /// <summary>Converts from a <see cref="Vector3"/>.</summary>
    public static Vec3 From(Vector3 v) => new(v.X, v.Y, v.Z);
}

/// <summary>Colours are stored as <c>#RRGGBB</c> strings so the JSON stays readable and hand-editable.</summary>
public static class HexColour
{
    /// <summary>Parses <c>#RRGGBB</c> (the # is optional). Returns false on anything else.</summary>
    public static bool TryParse(string? text, out Vector3 rgb)
    {
        rgb = Vector3.Zero;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        ReadOnlySpan<char> span = text.AsSpan().Trim();
        if (span.StartsWith("#"))
        {
            span = span[1..];
        }

        if (span.Length != 6 || !int.TryParse(span, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int value))
        {
            return false;
        }

        rgb = new Vector3(((value >> 16) & 0xFF) / 255f, ((value >> 8) & 0xFF) / 255f, (value & 0xFF) / 255f);
        return true;
    }

    /// <summary>Parses a colour, falling back to magenta (an obvious "something's wrong") if it's invalid.</summary>
    public static Vector3 ParseOrMagenta(string? text) => TryParse(text, out Vector3 rgb) ? rgb : new Vector3(1f, 0f, 1f);

    /// <summary>Lit flat-shaded colour (alpha 1 = takes lighting) for the renderer's palette convention.</summary>
    public static Vector4 Lit(string? text)
    {
        Vector3 rgb = ParseOrMagenta(text);
        return new Vector4(rgb, 1f);
    }

    /// <summary>Formats as <c>#RRGGBB</c>.</summary>
    public static string Format(Vector3 rgb)
    {
        int r = (int)MathF.Round(Math.Clamp(rgb.X, 0f, 1f) * 255f);
        int g = (int)MathF.Round(Math.Clamp(rgb.Y, 0f, 1f) * 255f);
        int b = (int)MathF.Round(Math.Clamp(rgb.Z, 0f, 1f) * 255f);
        return $"#{r:X2}{g:X2}{b:X2}";
    }
}

/// <summary>Either a value or a list of errors. Used where failure is expected and must not throw (loading files).</summary>
/// <typeparam name="T">Success value.</typeparam>
/// <typeparam name="TError">Error type.</typeparam>
public sealed class Result<T, TError>
    where T : class
{
    private Result(T? value, TError[] errors)
    {
        Value = value;
        Errors = errors;
    }

    /// <summary>The value, when <see cref="IsOk"/>.</summary>
    public T? Value { get; }

    /// <summary>What went wrong (empty on success).</summary>
    public IReadOnlyList<TError> Errors { get; }

    /// <summary>True when there is a value and no errors.</summary>
    public bool IsOk => Value is not null && Errors.Count == 0;

    /// <summary>A success.</summary>
    public static Result<T, TError> Ok(T value) => new(value, []);

    /// <summary>A failure.</summary>
    public static Result<T, TError> Fail(IEnumerable<TError> errors) => new(null, [.. errors]);
}
