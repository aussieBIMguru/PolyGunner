using System.Numerics;
using ImGuiNET;
using PolyGunner.Game.Data;
using PolyGunner.Game.Editing;

namespace PolyGunner.Editor;

/// <summary>
/// ImGui widgets that edit document data through <see cref="EditorDocument.Edit"/>, so every change is undoable.
/// One drag of a widget is one undo step: edits continue while the widget stays active.
/// </summary>
internal static class Widgets
{
    public static void Float(EditorDocument doc, string label, float value, Action<float> set, float speed = 1f, float min = 0f, float max = 0f, string format = "%.1f")
    {
        float v = value;
        if (ImGui.DragFloat(label, ref v, speed, min, max, format))
        {
            if (max > min)
            {
                v = Math.Clamp(v, min, max);
            }

            doc.Edit(label, ImGui.IsItemActive(), _ => set(v));
        }

        EndIfDone(doc);
    }

    public static void Int(EditorDocument doc, string label, int value, Action<int> set, int min = int.MinValue, int max = int.MaxValue)
    {
        int v = value;
        if (ImGui.InputInt(label, ref v))
        {
            v = Math.Clamp(v, min, max);
            doc.Edit(label, ImGui.IsItemActive(), _ => set(v));
        }

        EndIfDone(doc);
    }

    public static void Vector2Field(EditorDocument doc, string label, Vector2 value, Action<Vector2> set, float speed = 0.1f)
    {
        Vector2 v = value;
        if (ImGui.DragFloat2(label, ref v, speed, 0f, 0f, "%.1f"))
        {
            doc.Edit(label, ImGui.IsItemActive(), _ => set(v));
        }

        EndIfDone(doc);
    }

    public static void Vector3Field(EditorDocument doc, string label, Vector3 value, Action<Vector3> set, float speed = 0.05f)
    {
        Vector3 v = value;
        if (ImGui.DragFloat3(label, ref v, speed, 0f, 0f, "%.2f"))
        {
            doc.Edit(label, ImGui.IsItemActive(), _ => set(v));
        }

        EndIfDone(doc);
    }

    public static void Text(EditorDocument doc, string label, string value, Action<string> set, uint maxLength = 128)
    {
        string v = value;
        if (ImGui.InputText(label, ref v, maxLength))
        {
            doc.Edit(label, ImGui.IsItemActive(), _ => set(v));
        }

        EndIfDone(doc);
    }

    public static void Check(EditorDocument doc, string label, bool value, Action<bool> set)
    {
        bool v = value;
        if (ImGui.Checkbox(label, ref v))
        {
            doc.Edit(label, false, _ => set(v));
        }
    }

    public static void Enum<T>(EditorDocument doc, string label, T value, Action<T> set)
        where T : struct, System.Enum
    {
        T[] values = System.Enum.GetValues<T>();
        string[] names = [.. values.Select(v => v.ToString())];
        int index = Array.IndexOf(values, value);
        if (ImGui.Combo(label, ref index, names, names.Length) && index >= 0)
        {
            T chosen = values[index];
            doc.Edit(label, false, _ => set(chosen));
        }
    }

    /// <summary>A choice from a list of strings (e.g. pilot ids).</summary>
    public static void Choice(EditorDocument doc, string label, string value, IReadOnlyList<string> options, Action<string> set)
    {
        string[] names = [.. options];
        int index = Array.IndexOf(names, value);
        if (index < 0)
        {
            names = [.. names, value];
            index = names.Length - 1;
        }

        if (ImGui.Combo(label, ref index, names, names.Length) && index >= 0)
        {
            string chosen = names[index];
            doc.Edit(label, false, _ => set(chosen));
        }
    }

    /// <summary>A #RRGGBB colour.</summary>
    public static void Colour(EditorDocument doc, string label, string hex, Action<string> set)
    {
        Vector3 rgb = HexColour.TryParse(hex, out Vector3 parsed) ? parsed : new Vector3(1f, 0f, 1f);
        if (ImGui.ColorEdit3(label, ref rgb, ImGuiColorEditFlags.DisplayHex))
        {
            string formatted = HexColour.Format(rgb);
            doc.Edit(label, ImGui.IsItemActive(), _ => set(formatted));
        }

        EndIfDone(doc);
    }

    /// <summary>A colour that can be switched off (null).</summary>
    public static void OptionalColour(EditorDocument doc, string label, string? hex, string fallback, Action<string?> set)
    {
        bool on = hex is not null;
        if (ImGui.Checkbox($"##{label}.on", ref on))
        {
            bool enabled = on;
            doc.Edit(label + ".on", false, _ => set(enabled ? fallback : null));
        }

        ImGui.SameLine();
        if (hex is not null)
        {
            Colour(doc, label, hex, v => set(v));
        }
        else
        {
            ImGui.TextDisabled(label.Split("##")[0] + " (off)");
        }
    }

    public static void Help(string text)
    {
        ImGui.SameLine();
        ImGui.TextDisabled("(?)");
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip(text);
        }
    }

    private static void EndIfDone(EditorDocument doc)
    {
        if (ImGui.IsItemDeactivatedAfterEdit())
        {
            doc.EndGesture();
        }
    }
}
