using ImGuiNET;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Editing;

namespace PolyGunner.Editor;

/// <summary>
/// The editor's music dropdown (track names, stored as ids) with a play / stop button to audition the choice on the
/// editor's sound board. Only one track previews at a time; leaving the page or play-testing stops it.
/// </summary>
internal sealed class MusicPicker
{
    private readonly SoundBoard? _sounds;
    private string? _previewing;

    /// <summary>Creates a picker that auditions on <paramref name="sounds"/> (null: no audio, no play button).</summary>
    public MusicPicker(SoundBoard? sounds) => _sounds = sounds;

    /// <summary>True while a track is being auditioned.</summary>
    public bool IsPreviewing => _previewing is not null;

    /// <summary>Draws the dropdown and play button. <paramref name="set"/> runs as one undoable edit.</summary>
    public void Draw(EditorDocument doc, string label, string value, Action<string> set)
    {
        IReadOnlyList<MusicTrack> tracks = MusicTracks.All;
        List<string> ids = [.. tracks.Select(t => t.Id), MusicTracks.None];
        List<string> names = [.. tracks.Select(t => t.Name), "(none)"];

        int index = ids.FindIndex(id => string.Equals(id, value, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
        {
            ids.Add(value);
            names.Add($"{value} (unknown)");
            index = ids.Count - 1;
        }

        if (_sounds is not null)
        {
            bool playing = _previewing is not null && string.Equals(_previewing, value, StringComparison.OrdinalIgnoreCase);
            if (ImGui.Button((playing ? "Stop" : "Play") + "##" + label, new System.Numerics.Vector2(40f, 0f)))
            {
                if (playing)
                {
                    Stop();
                }
                else
                {
                    Preview(value);
                }
            }

            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip(playing ? "Stop the preview." : "Listen to this track.");
            }

            ImGui.SameLine();
        }

        ImGui.SetNextItemWidth(ImGui.CalcItemWidth() - (_sounds is null ? 0f : 40f + ImGui.GetStyle().ItemSpacing.X));
        string[] items = [.. names];
        if (ImGui.Combo(label, ref index, items, items.Length) && index >= 0)
        {
            string chosen = ids[index];
            doc.Edit(label, false, _ => set(chosen));
            if (_previewing is not null)
            {
                Preview(chosen);
            }
        }

        if (ImGui.IsItemHovered() && MusicTracks.Find(value) is { } track)
        {
            ImGui.SetTooltip(track.Description);
        }
    }

    /// <summary>Keeps an audition playing at the normal level. Call every frame.</summary>
    public void Update(float deltaSeconds)
    {
        if (_previewing is not null)
        {
            _sounds?.UpdateCalmMusic(deltaSeconds);
        }
    }

    /// <summary>Stops any audition.</summary>
    public void Stop()
    {
        _previewing = null;
        _sounds?.Silence();
    }

    private void Preview(string id)
    {
        if (_sounds is null)
        {
            return;
        }

        _previewing = id;
        _sounds.SelectTrack(id, restart: true);
    }
}
