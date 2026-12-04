using System.Diagnostics;
using System.Numerics;
using ImGuiNET;
using PolyGunner.Game.Data;

namespace PolyGunner.Editor;

/// <summary>File → Export Game: a title and an output folder, validation first, then the build, campaign and manifest.</summary>
internal sealed partial class EditorScene
{
    private void OpenExport()
    {
        _exportTitle = _doc.Campaign.Info.Title;
        string slug = new([.. _exportTitle.Select(c => char.IsLetterOrDigit(c) ? c : '-')]);
        _exportFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PolyGunner Exports",
            slug.Trim('-').Length > 0 ? slug.Trim('-') : "Game");
        _exportResult = null;
        _openExport = true;
    }

    private void DrawExportModal()
    {
        bool open = true;
        ImGui.SetNextWindowSize(new Vector2(560f, 0f), ImGuiCond.Appearing);
        if (!ImGui.BeginPopupModal("Export game", ref open))
        {
            return;
        }

        if (_exportResult is { Ok: true })
        {
            ImGui.TextColored(new Vector4(0.4f, 1f, 0.5f, 1f), $"Exported \"{_exportTitle}\" ({_exportResult.FilesCopied} build files).");
            ImGui.TextWrapped(_exportFolder);
            ImGui.Spacing();
            if (ImGui.Button("Open folder"))
            {
                OpenFolder(_exportFolder);
            }

            ImGui.SameLine();
            if (ImGui.Button("Close"))
            {
                ImGui.CloseCurrentPopup();
            }

            ImGui.EndPopup();
            return;
        }

        ImGui.TextWrapped("Makes a play-only copy of the game with this campaign, exactly as it is now (saved or not). " +
                          "It starts at the title screen with the editor off.");
        ImGui.Spacing();
        ImGui.InputText("Game title", ref _exportTitle, 64);
        ImGui.InputText("Output folder", ref _exportFolder, 400);
        Widgets.Help("A new or empty folder, or an earlier export to replace.");

        if (_exportResult is { Ok: false } failed)
        {
            ImGui.Spacing();
            ImGui.TextColored(new Vector4(1f, 0.45f, 0.4f, 1f), "Not exported:");
            foreach (string problem in failed.Problems.Take(12))
            {
                ImGui.BulletText(problem);
            }

            if (failed.Problems.Count > 12)
            {
                ImGui.TextDisabled($"...and {failed.Problems.Count - 12} more (see the Validation panel).");
            }
        }

        ImGui.Spacing();
        if (ImGui.Button("Export"))
        {
            _exportResult = GameExporter.Export(_doc.Copy(), AppContext.BaseDirectory, _exportFolder, _exportTitle);
            Notify(_exportResult.Ok ? $"Exported to {_exportFolder}" : "Export blocked; see the export window.");
        }

        ImGui.SameLine();
        if (ImGui.Button("Cancel"))
        {
            ImGui.CloseCurrentPopup();
        }

        ImGui.EndPopup();
    }

    private void OpenFolder(string folder)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = folder, UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or FileNotFoundException)
        {
            Notify($"Couldn't open the folder: {ex.Message}");
        }
    }
}
