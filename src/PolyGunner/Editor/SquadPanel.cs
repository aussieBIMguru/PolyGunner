using System.Numerics;
using ImGuiNET;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Crew;
using PolyGunner.Game.Data;
using PolyGunner.Game.Editing;
using PolyGunner.Game.Flight;
using PolyGunner.Game.Hud;
using Silk.NET.OpenGL;

namespace PolyGunner.Editor;

/// <summary>
/// The campaign's squad settings: ship class, lead pilot and three wingmate slots (with validation), starting
/// lives and bombs, and a preview of the chosen ship turning with the four portraits beneath it.
/// </summary>
internal sealed class SquadPanel : IDisposable
{
    private const int PortraitScale = 4;
    private static readonly SceneLighting _lighting = new(new Vector3(-0.4f, -1f, -0.5f), 0.4f);

    private readonly EditorMeshes _meshes;
    private readonly RenderTexture _preview;
    private float _spin;

    public SquadPanel(GL gl, EditorMeshes meshes)
    {
        _meshes = meshes;
        _preview = new RenderTexture(gl);
    }

    /// <summary>Draws the settings (inspector side).</summary>
    public static void DrawSettings(EditorDocument doc)
    {
        CampaignSettings s = doc.Campaign.Info.Settings;
        string[] pilots = [.. Roster.All.Select(p => p.Value)];

        ImGui.SeparatorText("Campaign");
        Widgets.Text(doc, "Title##campaign", doc.Campaign.Info.Title, v => doc.Campaign.Info.Title = v);
        Widgets.Text(doc, "Epilogue##campaign", string.Join(" / ", doc.Campaign.Info.Epilogue),
            v => doc.Campaign.Info.Epilogue = string.IsNullOrWhiteSpace(v) ? [] : [.. v.Split('/').Select(line => line.Trim())], 512);
        ImGui.TextDisabled("Shown when the campaign is won. Separate lines with /; an empty line is a gap.");

        ImGui.SeparatorText("Ship");
        Widgets.Enum(doc, "Class##ship", s.ShipClass, v => s.ShipClass = v);
        FlightTuning flight = ShipClasses.Flight(s.ShipClass);
        ImGui.TextDisabled($"Shield {flight.MaxShield:0}, boost recharge {flight.BoostRechargeSeconds:0.0} s, gun spread {ShipClasses.Weapons(s.ShipClass).WingGunSpacing * 2f:0.0}");

        ImGui.SeparatorText("Squad");
        Widgets.Choice(doc, "Lead##squad", s.LeadPilot, pilots, v => s.LeadPilot = v);
        PilotNote(s.LeadPilot);
        while (s.Wingmates.Count < 3)
        {
            // A short list (hand-edited file) gets filled from the roster so there are always three slots.
            doc.Edit("squad.fill", false, _ => s.Wingmates.Add(Roster.All.First(p => p.Value != s.LeadPilot && !s.Wingmates.Contains(p.Value)).Value));
        }

        for (int i = 0; i < 3; i++)
        {
            int slot = i;
            string who = s.Wingmates[slot];
            bool clash = who == s.LeadPilot || s.Wingmates.Count(w => w == who) > 1 || !Roster.IsKnown(who);
            if (clash)
            {
                ImGui.PushStyleColor(ImGuiCol.FrameBg, new Vector4(0.5f, 0.12f, 0.12f, 1f));
            }

            Widgets.Choice(doc, $"Wingmate {slot + 1}##squad", who, pilots, v => s.Wingmates[slot] = v);
            if (clash)
            {
                ImGui.PopStyleColor();
                ImGui.SameLine();
                ImGui.TextColored(new Vector4(1f, 0.4f, 0.4f, 1f), "!");
                if (ImGui.IsItemHovered())
                {
                    ImGui.SetTooltip("Wingmates must be three different pilots, none of them the lead.");
                }
            }

            PilotNote(who);
        }

        ImGui.SeparatorText("Run");
        Widgets.Int(doc, "Starting lives##run", s.StartingLives, v => s.StartingLives = v, 1, 9);
        Widgets.Int(doc, "Starting bombs##run", s.StartingBombs, v => s.StartingBombs = v, 0, 9);
        Widgets.Check(doc, "Hangar launch before the first mission##run", s.LaunchSequence, v => s.LaunchSequence = v);
    }

    /// <summary>Draws the preview: the lead's ship turning, and the four portraits.</summary>
    public void DrawPreview(EditorDocument doc, RenderContext context, float deltaSeconds)
    {
        CampaignSettings s = doc.Campaign.Info.Settings;
        _spin += deltaSeconds * 0.8f;
        Vector2 avail = ImGui.GetContentRegionAvail();
        float portraitRow = (Portrait.Size * PortraitScale) + 34f;
        var size = new Vector2(MathF.Floor(avail.X), MathF.Floor(MathF.Max(120f, avail.Y - portraitRow - 8f)));

        // ---- The ship, turning ---------------------------------------------------------------------
        _preview.EnsureSize((int)size.X, (int)size.Y);
        _preview.Begin(new Vector3(0.05f, 0.06f, 0.1f));
        Matrix4x4 view = Matrix4x4.CreateLookAt(new Vector3(0f, 2.2f, 6.4f), new Vector3(0f, 0f, -0.1f), Vector3.UnitY);
        Matrix4x4 projection = Matrix4x4.CreatePerspectiveFieldOfView(0.8f, size.X / size.Y, 0.1f, 50f);
        FlatRenderer flat = context.Flat;
        flat.Begin(view, projection, Vector3.Zero, size, _lighting, 0, false);
        PilotId lead = new(s.LeadPilot);
        flat.Draw(_meshes.Ship(s.ShipClass, lead), Matrix4x4.CreateRotationY(_spin) * Matrix4x4.CreateRotationX(0.12f * MathF.Sin(_spin * 0.7f)));
        _preview.End((int)context.TargetSize.X, (int)context.TargetSize.Y);

        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        Vector2 origin = ImGui.GetCursorScreenPos();
        draw.AddImage((IntPtr)_preview.Texture, origin, origin + size, new Vector2(0f, 1f), new Vector2(1f, 0f));
        draw.AddText(origin + new Vector2(8f, 6f), 0xFFFFFFFF, $"{s.ShipClass}, flown by {s.LeadPilot}");
        ImGui.Dummy(size);

        // ---- The squad's faces -------------------------------------------------------------------------
        float cell = (Portrait.Size * PortraitScale) + 24f;
        Vector2 row = ImGui.GetCursorScreenPos() + new Vector2(MathF.Max(0f, (size.X - (cell * 4f)) * 0.5f), 6f);
        string[] squad = [s.LeadPilot, .. s.Wingmates.Take(3)];
        for (int i = 0; i < squad.Length; i++)
        {
            var at = new Vector2(row.X + (i * cell), row.Y);
            PilotProfile profile = Roster.Profile(new PilotId(squad[i]));
            DrawPortrait(draw, profile.Portrait, at, PortraitScale, blinking: ((int)(_spin * 1.3f) + i) % 7 == 0);
            draw.AddRect(at - Vector2.One, at + new Vector2(Portrait.Size * PortraitScale) + Vector2.One, ImGui.GetColorU32(profile.MarkerColour));
            string label = i == 0 ? profile.Name + " (LEAD)" : profile.Name;
            draw.AddText(at + new Vector2(0f, (Portrait.Size * PortraitScale) + 4f), ImGui.GetColorU32(profile.MarkerColour), label);
        }

        ImGui.Dummy(new Vector2(size.X, portraitRow));
    }

    /// <summary>Draws a 16×16 portrait with ImGui rectangles.</summary>
    public static void DrawPortrait(ImDrawListPtr draw, Portrait portrait, Vector2 at, int scale, bool blinking = false)
    {
        draw.AddRectFilled(at, at + new Vector2(Portrait.Size * scale), ImGui.GetColorU32(new Vector4(0.12f, 0.18f, 0.32f, 1f)));
        for (int y = 0; y < Portrait.Size; y++)
        {
            string pixels = portrait.Row(y, false, blinking);
            for (int x = 0; x < Portrait.Size; x++)
            {
                if (pixels[x] != '.' && portrait.Palette.TryGetValue(pixels[x], out Vector4 colour))
                {
                    var p = new Vector2(at.X + (x * scale), at.Y + (y * scale));
                    draw.AddRectFilled(p, p + new Vector2(scale), ImGui.GetColorU32(colour with { W = 1f }));
                }
            }
        }
    }

    public void Dispose() => _preview.Dispose();

    private static void PilotNote(string pilotId)
    {
        if (Roster.TryParse(pilotId, out PilotId pilot))
        {
            PilotProfile p = Roster.Profile(pilot);
            ImGui.PushStyleColor(ImGuiCol.Text, ImGui.GetStyle().Colors[(int)ImGuiCol.TextDisabled]);
            ImGui.TextWrapped($"{p.Species}. {p.Personality}");
            ImGui.PopStyleColor();
        }
    }
}
