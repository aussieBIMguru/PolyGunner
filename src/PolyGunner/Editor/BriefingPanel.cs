using System.Numerics;
using ImGuiNET;
using PolyGunner.Game.Crew;
using PolyGunner.Game.Data;
using PolyGunner.Game.Editing;

namespace PolyGunner.Editor;

/// <summary>
/// The Inspector's Briefing tab: the level's briefing lines (speaker, text with a live character count, hold
/// time), reorder / add / delete, the planet zoom time, and a Preview button that plays it.
/// </summary>
internal static class BriefingPanel
{
    private static readonly Vector4 _over = new(1f, 0.35f, 0.3f, 1f);

    /// <summary>Draws the tab for <paramref name="level"/>; <paramref name="preview"/> plays it.</summary>
    public static void Draw(EditorDocument doc, LevelFile level, Action preview)
    {
        BriefingData briefing = level.Briefing;
        CampaignSettings settings = doc.Campaign.Info.Settings;

        if (ImGui.Button("Preview briefing"))
        {
            preview();
        }

        ImGui.SameLine();
        ImGui.TextDisabled("(Esc returns)");

        Widgets.Float(doc, "Planet zoom##briefing", briefing.PlanetZoomSeconds, v => briefing.PlanetZoomSeconds = v, 0.05f, 0.2f, 10f, "%.1f s");
        Widgets.Text(doc, "Planet name##briefing", level.PlanetName ?? string.Empty, v => level.PlanetName = v.Length == 0 ? null : v, 40);
        Widgets.Help($"Blank uses the galaxy body's name ({doc.Campaign.PlanetNameFor(level with { PlanetName = null })}).");

        // Speakers: the commanders, whoever leads, then the squad.
        List<string> speakers = [.. Commanders.All.Select(c => c.Id), BriefingLine.LeadSpeaker, settings.LeadPilot, .. settings.Wingmates];
        speakers = [.. speakers.Distinct()];

        ImGui.SeparatorText($"Lines ({briefing.Lines.Count})");
        for (int i = 0; i < briefing.Lines.Count; i++)
        {
            BriefingLine line = briefing.Lines[i];
            int index = i;
            ImGui.PushID($"line{i}");

            ImGui.TextDisabled($"{i + 1}.");
            ImGui.SameLine();
            ImGui.SetNextItemWidth(120f);
            Widgets.Choice(doc, "##speaker", line.Speaker, speakers, v => line.Speaker = v);
            ImGui.SameLine();
            if (ImGui.ArrowButton("##up", ImGuiDir.Up) && index > 0)
            {
                doc.Edit("briefing.move", false, _ => (briefing.Lines[index - 1], briefing.Lines[index]) = (briefing.Lines[index], briefing.Lines[index - 1]));
            }

            ImGui.SameLine();
            if (ImGui.ArrowButton("##down", ImGuiDir.Down) && index < briefing.Lines.Count - 1)
            {
                doc.Edit("briefing.move", false, _ => (briefing.Lines[index + 1], briefing.Lines[index]) = (briefing.Lines[index], briefing.Lines[index + 1]));
            }

            ImGui.SameLine();
            if (ImGui.SmallButton("x"))
            {
                doc.Edit("briefing.delete", false, _ => briefing.Lines.RemoveAt(index));
                ImGui.PopID();
                break;
            }

            string text = line.Text;
            ImGui.SetNextItemWidth(-1f);
            if (ImGui.InputTextMultiline("##text", ref text, 256, new Vector2(-1f, ImGui.GetTextLineHeight() * 3.2f)))
            {
                string v = text.Replace('\n', ' ');
                doc.Edit("briefing.text", ImGui.IsItemActive(), _ => line.Text = v);
            }

            if (ImGui.IsItemDeactivated())
            {
                doc.EndGesture();
            }

            bool over = line.Text.Length > BriefingLine.MaxLength;
            ImGui.TextColored(over ? _over : new Vector4(0.6f, 0.65f, 0.7f, 1f), $"{line.Text.Length}/{BriefingLine.MaxLength}");
            ImGui.SameLine();
            ImGui.SetNextItemWidth(110f);
            Widgets.Float(doc, "hold##hold", line.Hold, v => line.Hold = v, 0.05f, 0.3f, 15f, "%.1f s");
            ImGui.Separator();
            ImGui.PopID();
        }

        if (ImGui.Button("Add line"))
        {
            string speaker = briefing.Lines.Count == 0 ? Commanders.Hale.Id : briefing.Lines[^1].Speaker;
            doc.Edit("briefing.add", false, _ => briefing.Lines.Add(new BriefingLine { Speaker = speaker, Text = "..." }));
        }
    }
}
