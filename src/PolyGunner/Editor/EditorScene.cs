using System.Numerics;
using System.Text.RegularExpressions;
using ImGuiNET;
using PolyGunner.Engine.Audio;
using PolyGunner.Engine.Core;
using PolyGunner.Engine.Input;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Data;
using PolyGunner.Game.Editing;
using PolyGunner.Game.Flow;
using Silk.NET.OpenGL;

namespace PolyGunner.Editor;

/// <summary>What the centre view and Inspector are showing.</summary>
internal enum EditorPage
{
    Level,
    Squad,
    Galaxy,
}

/// <summary>
/// The Game Maker: an ImGui shell over the engine with a main menu, the Campaign tree, Palette, level Viewport,
/// Inspector and Validation panels in a fixed tiled layout, and play-testing straight from the cursor with the
/// current unsaved data. Esc in a play-test returns here with the view and selection as they were.
/// </summary>
internal sealed partial class EditorScene : IGuiScene
{
    private const float LeftWidth = 230f;
    private const float RightWidth = 340f;
    private const float BottomHeight = 150f;
    private const float StatusHeight = 24f;
    private const float MessageSeconds = 4f;

    private readonly AudioPlayer? _audio;
    private EditorDocument _doc;
    private GL? _gl;
    private EditorMeshes? _meshes;
    private LevelViewport? _viewport;
    private SquadPanel? _squadPanel;
    private GalaxyView? _galaxy;
    private EditorPage _page = EditorPage.Level;
    private SoundBoard? _sounds;
    private MusicPicker _music = new(null);
    private GameFlow? _playtest;

    private int _issuesRevision = -1;
    private IReadOnlyList<ValidationIssue> _issues = [];
    private string _message = string.Empty;
    private float _messageTime;
    private bool _wantsQuit;

    // ---- Modals --------------------------------------------------------------------------------------
    private enum Pending
    {
        None,
        Quit,
        Open,
        New,
    }

    private Pending _pending;
    private string? _pendingFolder;
    private bool _openUnsavedModal;
    private bool _openSaveAs;
    private bool _openOpen;
    private string _saveAsName = "MyCampaign";
    private string _newLevelName = "New Level";
    private bool _openNewLevel;
    private bool _openExport;
    private bool _openShare;
    private bool _openImport;
    private bool _showRequestApplied;
    private string _sharePath = string.Empty;
    private string _importPath = string.Empty;
    private string _exportTitle = string.Empty;
    private string _exportFolder = string.Empty;
    private ExportResult? _exportResult;

    public EditorScene(EditorDocument document, AudioPlayer? audio)
    {
        _doc = document;
        _audio = audio;
    }

    /// <inheritdoc />
    public Vector3 ClearColour => _playtest?.ClearColour ?? new Vector3(0.1f, 0.11f, 0.13f);

    /// <inheritdoc />
    public bool ShowsGui => _playtest is null;

    /// <inheritdoc />
    public bool AllowsDebugKeys => _playtest is not null;

    /// <inheritdoc />
    public bool WantsQuit => _wantsQuit;

    /// <inheritdoc />
    public string WindowTitle =>
        $"PolyGunner Editor - {_doc.Campaign.Info.Title}{(_doc.IsDirty ? " *" : string.Empty)} ({_doc.Folder ?? "unsaved"})";

    /// <inheritdoc />
    public void Load(GL gl)
    {
        _gl = gl;
        _meshes = new EditorMeshes(gl);
        _viewport = new LevelViewport(gl, _meshes);
        _squadPanel = new SquadPanel(gl, _meshes);
        _galaxy = new GalaxyView(gl);
        if (_audio is not null)
        {
            _sounds = new SoundBoard(_audio);
            _sounds.Silence();
        }

        _music = new MusicPicker(_sounds);
    }

    /// <inheritdoc />
    public void Update(float deltaSeconds, InputState input)
    {
        if (_playtest is null)
        {
            _music.Update(deltaSeconds);
            return;
        }

        _playtest.Update(deltaSeconds, input);
        if (_playtest.IsFinished)
        {
            StopPlaytest();
        }
    }

    /// <inheritdoc />
    public void Render(RenderContext context) => _playtest?.Render(context);

    /// <inheritdoc />
    public void RenderHud(HudRenderer hud) => _playtest?.RenderHud(hud);

    /// <inheritdoc />
    public bool HandleEscape()
    {
        if (_playtest is not null)
        {
            _playtest.RequestExit();
            return true;
        }

        if (_viewport is not null)
        {
            _viewport.Tool = null;
        }

        _galaxy?.CancelTool();
        return true; // Esc never quits the editor; use File > Quit or close the window
    }

    /// <inheritdoc />
    public bool ConfirmClose()
    {
        if (!_doc.IsDirty || _wantsQuit)
        {
            return true;
        }

        _pending = Pending.Quit;
        _openUnsavedModal = true;
        return false;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _playtest?.Dispose();
        _playtest = null;
        _viewport?.Dispose();
        _squadPanel?.Dispose();
        _galaxy?.Dispose();
        _meshes?.Dispose();
        _sounds?.Silence();
    }

    // ================================================================================================
    // GUI
    // ================================================================================================

    /// <inheritdoc />
    public void DrawGui(RenderContext context, float deltaSeconds)
    {
        if (_viewport is null)
        {
            return;
        }

        _messageTime -= deltaSeconds;
        ApplyShowRequest();
        float menuHeight = DrawMenu();
        Vector2 display = ImGui.GetIO().DisplaySize;
        float bodyTop = menuHeight;
        float bodyHeight = display.Y - menuHeight - StatusHeight;
        float centreWidth = display.X - LeftWidth - RightWidth;
        const ImGuiWindowFlags fixedFlags = ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoBringToFrontOnFocus;

        float campaignHeight = MathF.Floor(bodyHeight * 0.42f);
        Panel("Campaign", new Vector2(0f, bodyTop), new Vector2(LeftWidth, campaignHeight), fixedFlags, DrawCampaignTree);
        Panel("Palette", new Vector2(0f, bodyTop + campaignHeight), new Vector2(LeftWidth, bodyHeight - campaignHeight), fixedFlags, DrawPalette);
        Panel("Inspector", new Vector2(display.X - RightWidth, bodyTop), new Vector2(RightWidth, bodyHeight), fixedFlags, () =>
        {
            switch (_page)
            {
                case EditorPage.Squad:
                    SquadPanel.DrawSettings(_doc);
                    break;
                case EditorPage.Galaxy:
                    _galaxy?.DrawInspector(_doc);
                    break;
                default:
                    InspectorPanel.Draw(_doc, _viewport, StartBriefingPreview, _music);
                    break;
            }
        });
        Panel("Validation", new Vector2(LeftWidth, bodyTop + bodyHeight - BottomHeight), new Vector2(centreWidth, BottomHeight), fixedFlags, DrawValidation);

        ImGui.SetNextWindowPos(new Vector2(LeftWidth, bodyTop));
        ImGui.SetNextWindowSize(new Vector2(centreWidth, bodyHeight - BottomHeight));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(2f, 2f));
        if (ImGui.Begin(ViewportTitle(), fixedFlags | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse))
        {
            switch (_page)
            {
                case EditorPage.Squad:
                    _squadPanel?.DrawPreview(_doc, context, deltaSeconds);
                    break;
                case EditorPage.Galaxy:
                    _galaxy?.Draw(_doc, context, deltaSeconds);
                    break;
                default:
                    _viewport.Draw(_doc, context, deltaSeconds);
                    break;
            }
        }

        ImGui.End();
        ImGui.PopStyleVar();

        DrawStatusBar(new Vector2(0f, display.Y - StatusHeight), new Vector2(display.X, StatusHeight));
        HandleShortcuts();
        DrawModals();
    }

    private string ViewportTitle() => _page switch
    {
        EditorPage.Squad => "Squad and ship###Viewport",
        EditorPage.Galaxy => "Galaxy map###Viewport",
        _ => _doc.Level is { } level ? $"Level: {level.Name} [{level.Id}]###Viewport" : "Level###Viewport",
    };

    private static void Panel(string title, Vector2 position, Vector2 size, ImGuiWindowFlags flags, Action body)
    {
        ImGui.SetNextWindowPos(position);
        ImGui.SetNextWindowSize(size);
        if (ImGui.Begin(title, flags))
        {
            body();
        }

        ImGui.End();
    }

    private float DrawMenu()
    {
        float height = 0f;
        if (!ImGui.BeginMainMenuBar())
        {
            return height;
        }

        height = ImGui.GetWindowSize().Y;
        if (ImGui.BeginMenu("File"))
        {
            if (ImGui.MenuItem("New campaign"))
            {
                Request(Pending.New, null);
            }

            if (ImGui.MenuItem("Open..."))
            {
                _openOpen = true;
            }

            if (ImGui.MenuItem("Save", "Ctrl+S"))
            {
                Save();
            }

            if (ImGui.MenuItem("Save as..."))
            {
                _openSaveAs = true;
            }

            ImGui.Separator();
            if (ImGui.MenuItem("Share campaign..."))
            {
                _sharePath = Path.Combine(CampaignPackage.SharedFolder(), CampaignPackage.FileNameFor(_doc.Campaign.Info.Title));
                _openShare = true;
            }

            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip($"Save this campaign as one {CampaignPackage.Extension} file to send to someone.");
            }

            if (ImGui.MenuItem("Import campaign..."))
            {
                _importPath = string.Empty;
                _openImport = true;
            }

            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip($"Add a shared {CampaignPackage.Extension} file to your campaigns and open it.");
            }

            ImGui.Separator();
            if (ImGui.MenuItem("Export Game..."))
            {
                OpenExport();
            }

            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip("Build a standalone, play-only copy of this campaign.");
            }

            ImGui.Separator();
            if (ImGui.MenuItem("Quit"))
            {
                Request(Pending.Quit, null);
            }

            ImGui.EndMenu();
        }

        if (ImGui.BeginMenu("Edit"))
        {
            if (ImGui.MenuItem("Undo", "Ctrl+Z", false, _doc.CanUndo))
            {
                _doc.Undo();
            }

            if (ImGui.MenuItem("Redo", "Ctrl+Y", false, _doc.CanRedo))
            {
                _doc.Redo();
            }

            ImGui.Separator();
            if (ImGui.MenuItem("Duplicate", "Ctrl+D", false, _doc.Selection.Count > 0))
            {
                _doc.DuplicateSelection();
            }

            if (ImGui.MenuItem("Delete", "Del", false, _doc.Selection.Count > 0))
            {
                _doc.DeleteSelection();
            }

            if (ImGui.MenuItem("Select none", null, false, _doc.Selection.Count > 0))
            {
                _doc.ClearSelection();
            }

            ImGui.EndMenu();
        }

        if (ImGui.BeginMenu("View") && _viewport is not null)
        {
            if (ImGui.MenuItem("Rail plan inset", null, _viewport.ShowPlan)) _viewport.ShowPlan = !_viewport.ShowPlan;
            if (ImGui.MenuItem("Box front inset", null, _viewport.ShowFront)) _viewport.ShowFront = !_viewport.ShowFront;
            if (ImGui.MenuItem("Pilot's eye preview", null, _viewport.ShowPilotsEye)) _viewport.ShowPilotsEye = !_viewport.ShowPilotsEye;
            ImGui.Separator();
            if (ImGui.MenuItem("Zoom to 400 units"))
            {
                _viewport.View.UnitsAcross = StraightView.DefaultUnitsAcross;
                _viewport.View.CentreOn(_doc.Cursor);
            }

            if (ImGui.MenuItem("Whole level") && _viewport.Rail is { } rail)
            {
                _viewport.View.UnitsAcross = Math.Clamp(rail.Length * 1.05f, StraightView.MinUnitsAcross, StraightView.MaxUnitsAcross);
                _viewport.View.Start = -rail.Length * 0.02f;
            }

            ImGui.EndMenu();
        }

        if (ImGui.BeginMenu("Play"))
        {
            if (ImGui.MenuItem("Play from cursor", "F5", false, _doc.Level is not null))
            {
                StartPlaytest(_doc.Cursor);
            }

            if (ImGui.MenuItem("Play level from start", "Shift+F5", false, _doc.Level is not null))
            {
                StartPlaytest(0f);
            }

            if (ImGui.MenuItem("Play campaign"))
            {
                StartCampaign();
            }

            ImGui.EndMenu();
        }

        ImGui.EndMainMenuBar();
        return height;
    }

    // ---- Panels ---------------------------------------------------------------------------------------

    private void DrawCampaignTree()
    {
        ImGui.TextColored(new Vector4(0.6f, 0.8f, 1f, 1f), _doc.Campaign.Info.Title);
        ImGui.Separator();
        if (ImGui.Selectable("Squad and ship", _page == EditorPage.Squad))
        {
            _page = EditorPage.Squad;
        }

        if (ImGui.Selectable("Galaxy map", _page == EditorPage.Galaxy))
        {
            _page = EditorPage.Galaxy;
        }

        if (ImGui.TreeNodeEx("Levels", ImGuiTreeNodeFlags.DefaultOpen))
        {
            foreach ((string id, LevelFile level) in _doc.Campaign.Levels)
            {
                bool selected = _page == EditorPage.Level && id == _doc.LevelId;
                if (ImGui.Selectable($"{level.Name}##{id}", selected))
                {
                    _page = EditorPage.Level;
                    if (id != _doc.LevelId)
                    {
                        _doc.OpenLevel(id);
                    }
                }

                if (ImGui.IsItemHovered())
                {
                    ImGui.SetTooltip($"{id}: {LevelEditing.RailLength(level):0} units, {LevelEditing.DurationSeconds(level) / 60f:0.0} min");
                }
            }

            ImGui.TreePop();
        }

        if (ImGui.SmallButton("New"))
        {
            _openNewLevel = true;
        }

        ImGui.SameLine();
        if (ImGui.SmallButton("Duplicate") && _doc.Level is not null)
        {
            _doc.DuplicateLevel();
        }

        ImGui.SameLine();
        if (ImGui.SmallButton("Delete") && _doc.Level is not null)
        {
            ImGui.OpenPopup("##deleteLevel");
        }

        if (ImGui.BeginPopup("##deleteLevel"))
        {
            ImGui.Text($"Delete {_doc.Level?.Name}?");
            if (ImGui.Button("Delete level"))
            {
                _doc.DeleteLevel();
                ImGui.CloseCurrentPopup();
            }

            ImGui.EndPopup();
        }
    }

    private void DrawPalette()
    {
        if (_viewport is null)
        {
            return;
        }

        if (_page == EditorPage.Galaxy && _galaxy is not null)
        {
            DrawGalaxyPalette(_galaxy);
            return;
        }

        string? group = null;
        foreach (PaletteItem item in Placements.Palette)
        {
            string itemGroup = item.Kind switch
            {
                PlacementKind.Wave => "Enemies",
                PlacementKind.Tail or PlacementKind.CrewEvent or PlacementKind.Assist => "Crew and chasers",
                PlacementKind.Prop => "Props",
                _ => "Level",
            };

            if (itemGroup != group)
            {
                ImGui.SeparatorText(itemGroup);
                group = itemGroup;
            }

            bool active = _viewport.Tool == item;
            if (ImGui.Selectable(item.Label, active))
            {
                _viewport.Tool = active ? null : item;
            }
        }

        ImGui.Spacing();
        ImGui.TextWrapped("Pick an item, then click in the view to place it. Placement snaps to 10 units; hold Alt to place freely.");
    }

    private void DrawGalaxyPalette(GalaxyView galaxy)
    {
        ImGui.SeparatorText("Bodies");
        foreach (BodyKind kind in Enum.GetValues<BodyKind>())
        {
            if (ImGui.Selectable($"Add {kind switch { BodyKind.AsteroidBelt => "asteroid belt", _ => kind.ToString().ToLowerInvariant() }}"))
            {
                galaxy.AddBody(_doc, kind);
            }
        }

        ImGui.SeparatorText("Nodes and routes");
        if (ImGui.Selectable(galaxy.SelectedBody is null ? "Add node (free)" : "Add node on selected body"))
        {
            galaxy.AddNodeOn(_doc, galaxy.SelectedBody);
        }

        if (ImGui.Selectable("Link tool", galaxy.LinkTool))
        {
            galaxy.LinkTool = !galaxy.LinkTool;
            galaxy.LinkFrom = null;
        }

        if (ImGui.Selectable("Delete selected (Del)"))
        {
            galaxy.DeleteSelected(_doc);
        }

        ImGui.SeparatorText("Map music");
        ImGui.PushItemWidth(-1f);
        GalaxyFile galaxyFile = _doc.Campaign.Galaxy;
        _music.Draw(_doc, "##mapMusic", galaxyFile.Music, v => _doc.Campaign.Galaxy.Music = v);
        ImGui.PopItemWidth();
        Widgets.Help("Plays on the galaxy map and carries on through the briefings.");

        ImGui.SeparatorText("View");
        if (ImGui.Selectable("Frame all"))
        {
            galaxy.FrameAll(_doc.Campaign.Galaxy);
        }

        bool animate = galaxy.Animate;
        if (ImGui.Checkbox("Animate", ref animate))
        {
            galaxy.Animate = animate;
        }

        ImGui.Spacing();
        ImGui.TextWrapped("New bodies and free nodes go where the camera is looking. Routes are one-way: link tool, click A then B.");
    }

    private void DrawValidation()
    {
        if (_issuesRevision != _doc.Revision)
        {
            _issues = CampaignValidator.Validate(_doc.Campaign);
            _issuesRevision = _doc.Revision;
        }

        if (_issues.Count == 0)
        {
            ImGui.TextColored(new Vector4(0.4f, 1f, 0.5f, 1f), "No problems found.");
            return;
        }

        for (int i = 0; i < _issues.Count; i++)
        {
            ValidationIssue issue = _issues[i];
            bool error = issue.Severity == IssueSeverity.Error;
            ImGui.PushStyleColor(ImGuiCol.Text, error ? new Vector4(1f, 0.45f, 0.4f, 1f) : new Vector4(1f, 0.85f, 0.4f, 1f));
            string where = issue.Target.LevelId is { } levelId ? $"[{levelId}] " : $"[{issue.Target.Area}] ";
            if (ImGui.Selectable($"{(error ? "Error" : "Warning")}: {where}{issue.Message}##issue{i}"))
            {
                JumpTo(issue);
            }

            ImGui.PopStyleColor();
        }
    }

    /// <summary>Opens the level an issue is about and selects the item its path names, if it can.</summary>
    private void JumpTo(ValidationIssue issue)
    {
        if (issue.Target.Area == IssueArea.Galaxy || issue.Target.Path == "startNodeId")
        {
            // Galaxy issues name things as nodes[id] or bodies[id]: open the map and select it.
            _page = EditorPage.Galaxy;
            Match named = Regex.Match(issue.Target.Path, @"^(nodes|bodies)\[(.+)\]");
            if (_galaxy is not null && named.Success)
            {
                if (named.Groups[1].Value == "nodes")
                {
                    _galaxy.SelectedNode = named.Groups[2].Value;
                }
                else
                {
                    _galaxy.SelectedBody = named.Groups[2].Value;
                }
            }

            return;
        }

        if (issue.Target.Area == IssueArea.Campaign)
        {
            _page = EditorPage.Squad;
            return;
        }

        if (issue.Target.LevelId is not { } levelId || !_doc.Campaign.Levels.ContainsKey(levelId))
        {
            return;
        }

        if (_doc.LevelId != levelId)
        {
            _doc.OpenLevel(levelId);
        }

        Match match = PathPattern().Match(issue.Target.Path);
        if (!match.Success || _doc.Level is not { } level)
        {
            return;
        }

        PlacementKind? kind = match.Groups[1].Value switch
        {
            "props" => PlacementKind.Prop,
            "waves" => PlacementKind.Wave,
            "tails" => PlacementKind.Tail,
            "crewEvents" => PlacementKind.CrewEvent,
            "assists" => PlacementKind.Assist,
            "scatterZones" => PlacementKind.ScatterZone,
            _ => null,
        };

        if (kind is { } k && int.TryParse(match.Groups[2].Value, out int index))
        {
            var item = new PlacementRef(k, index);
            if (Placements.Exists(level, item))
            {
                _doc.Select([item]);
                _doc.Cursor = Placements.GetAt(level, item);
                _viewport?.Reveal(_doc.Cursor);
            }
        }
    }

    [GeneratedRegex(@"(props|waves|tails|crewEvents|assists|scatterZones)\[(\d+)\]")]
    private static partial Regex PathPattern();

    private void DrawStatusBar(Vector2 position, Vector2 size)
    {
        ImGui.SetNextWindowPos(position);
        ImGui.SetNextWindowSize(size);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(8f, 4f));
        if (ImGui.Begin("##status", ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoBringToFrontOnFocus))
        {
            if (_doc.Level is { } level)
            {
                float length = LevelEditing.RailLength(level);
                float minutes = LevelEditing.DurationSeconds(level) / 60f;
                int enemies = level.Placements.Waves.Sum(w => Math.Max(1, w.Count)) + level.Placements.Tails.Sum(t => Math.Max(1, t.Count));
                int items = Placements.All(level).Count();
                ImGui.Text($"Length {length:0}  |  {minutes:0.0} min at {level.Rail.BaseSpeed:0}/s  |  {enemies} enemies  |  {items / MathF.Max(0.1f, minutes):0.0} items/min  |  cursor {_doc.Cursor:0}  |  {_doc.Selection.Count} selected");
            }

            if (_messageTime > 0f)
            {
                ImGui.SameLine(ImGui.GetWindowWidth() - ImGui.CalcTextSize(_message).X - 12f);
                ImGui.TextColored(new Vector4(0.5f, 1f, 0.6f, 1f), _message);
            }
        }

        ImGui.End();
        ImGui.PopStyleVar();
    }

    // ---- Keys -----------------------------------------------------------------------------------------

    private void HandleShortcuts()
    {
        ImGuiIOPtr io = ImGui.GetIO();
        bool ctrl = io.KeyCtrl;
        if (ctrl && ImGui.IsKeyPressed(ImGuiKey.S, false))
        {
            Save();
        }

        if (io.WantTextInput)
        {
            return;
        }

        if (ctrl && ImGui.IsKeyPressed(ImGuiKey.Z, false))
        {
            if (io.KeyShift)
            {
                _doc.Redo();
            }
            else
            {
                _doc.Undo();
            }
        }

        if (ctrl && ImGui.IsKeyPressed(ImGuiKey.Y, false))
        {
            _doc.Redo();
        }

        if (ctrl && ImGui.IsKeyPressed(ImGuiKey.D, false))
        {
            _doc.DuplicateSelection();
        }

        if (ImGui.IsKeyPressed(ImGuiKey.Delete, false))
        {
            if (_page == EditorPage.Galaxy)
            {
                _galaxy?.DeleteSelected(_doc);
            }
            else if (_viewport is { Focus: ViewportFocus.RailPoint, SelectedRailPoint: >= 0 })
            {
                _viewport.DeleteRailPoint(_doc);
            }
            else
            {
                _doc.DeleteSelection();
            }
        }

        if (ImGui.IsKeyPressed(ImGuiKey.F5, false) && _doc.Level is not null)
        {
            StartPlaytest(io.KeyShift ? 0f : _doc.Cursor);
        }
    }

    // ---- Files and modals -------------------------------------------------------------------------------

    private void Request(Pending action, string? folder)
    {
        if (_doc.IsDirty)
        {
            _pending = action;
            _pendingFolder = folder;
            _openUnsavedModal = true;
        }
        else
        {
            Perform(action, folder);
        }
    }

    private void Perform(Pending action, string? folder)
    {
        switch (action)
        {
            case Pending.Quit:
                _wantsQuit = true;
                break;
            case Pending.Open when folder is not null:
                OpenCampaign(folder);
                break;
            case Pending.New:
            {
                var campaign = new Campaign { Info = new CampaignFile { Id = "new-campaign", Title = "New Campaign" } };
                _doc = new EditorDocument(campaign, null);
                _doc.AddLevel("Level 1");
                Notify("New campaign. Save as... to choose a folder.");
                break;
            }
        }

        _pending = Pending.None;
        _pendingFolder = null;
    }

    private void OpenCampaign(string folder)
    {
        Result<Campaign, LoadError> loaded = CampaignStore.Load(folder);
        if (!loaded.IsOk)
        {
            Notify($"Couldn't open {Path.GetFileName(folder)}: {loaded.Errors.FirstOrDefault()?.Message}");
            return;
        }

        _doc = new EditorDocument(loaded.Value!, folder);
        EditorPreferencesStore.Save(new EditorPreferences { LastCampaign = folder });
        Notify($"Opened {Path.GetFileName(folder)}");
    }

    private void Save()
    {
        if (_doc.Folder is null)
        {
            _openSaveAs = true;
            return;
        }

        IReadOnlyList<LoadError> errors = _doc.Save();
        Notify(errors.Count == 0 ? $"Saved to {_doc.Folder}" : $"Save failed: {errors[0].Message}");
        if (errors.Count == 0)
        {
            EditorPreferencesStore.Save(new EditorPreferences { LastCampaign = _doc.Folder });
        }
    }

    private void DrawModals()
    {
        if (_openUnsavedModal)
        {
            ImGui.OpenPopup("Unsaved changes");
            _openUnsavedModal = false;
        }

        if (_openSaveAs)
        {
            ImGui.OpenPopup("Save campaign as");
            _openSaveAs = false;
        }

        if (_openOpen)
        {
            ImGui.OpenPopup("Open campaign");
            _openOpen = false;
        }

        if (_openNewLevel)
        {
            ImGui.OpenPopup("New level");
            _openNewLevel = false;
        }

        if (_openExport)
        {
            ImGui.OpenPopup("Export game");
            _openExport = false;
        }

        if (_openShare)
        {
            ImGui.OpenPopup("Share campaign");
            _openShare = false;
        }

        if (_openImport)
        {
            ImGui.OpenPopup("Import campaign");
            _openImport = false;
        }

        DrawExportModal();
        DrawShareModals();

        bool open = true;
        if (ImGui.BeginPopupModal("Unsaved changes", ref open, ImGuiWindowFlags.AlwaysAutoResize))
        {
            ImGui.Text("This campaign has unsaved changes.");
            if (ImGui.Button("Save"))
            {
                Save();
                if (!_doc.IsDirty)
                {
                    Perform(_pending, _pendingFolder);
                }

                ImGui.CloseCurrentPopup();
            }

            ImGui.SameLine();
            if (ImGui.Button("Discard"))
            {
                Pending action = _pending;
                string? folder = _pendingFolder;
                if (action == Pending.Quit)
                {
                    _wantsQuit = true;
                }
                else
                {
                    Perform(action, folder);
                }

                ImGui.CloseCurrentPopup();
            }

            ImGui.SameLine();
            if (ImGui.Button("Cancel"))
            {
                _pending = Pending.None;
                ImGui.CloseCurrentPopup();
            }

            ImGui.EndPopup();
        }

        open = true;
        if (ImGui.BeginPopupModal("Save campaign as", ref open, ImGuiWindowFlags.AlwaysAutoResize))
        {
            ImGui.Text($"Folder name under {CampaignLocator.CampaignsRoot()}:");
            ImGui.InputText("##saveAsName", ref _saveAsName, 64);
            if (ImGui.Button("Save") && _saveAsName.Trim().Length > 0 && _saveAsName.IndexOfAny(Path.GetInvalidFileNameChars()) < 0)
            {
                string folder = Path.Combine(CampaignLocator.CampaignsRoot(), _saveAsName.Trim());
                IReadOnlyList<LoadError> errors = _doc.Save(folder);
                Notify(errors.Count == 0 ? $"Saved to {folder}" : $"Save failed: {errors[0].Message}");
                if (errors.Count == 0)
                {
                    EditorPreferencesStore.Save(new EditorPreferences { LastCampaign = folder });
                }

                ImGui.CloseCurrentPopup();
            }

            ImGui.SameLine();
            if (ImGui.Button("Cancel"))
            {
                ImGui.CloseCurrentPopup();
            }

            ImGui.EndPopup();
        }

        open = true;
        if (ImGui.BeginPopupModal("Open campaign", ref open, ImGuiWindowFlags.AlwaysAutoResize))
        {
            string root = CampaignLocator.CampaignsRoot();
            string[] folders = Directory.Exists(root)
                ? [.. Directory.GetDirectories(root).Where(d => File.Exists(Path.Combine(d, "campaign.json"))).OrderBy(d => d, StringComparer.OrdinalIgnoreCase)]
                : [];
            if (folders.Length == 0)
            {
                ImGui.TextDisabled($"No campaigns in {root}");
            }

            foreach (string folder in folders)
            {
                if (ImGui.Selectable(Path.GetFileName(folder)))
                {
                    ImGui.CloseCurrentPopup();
                    Request(Pending.Open, folder);
                }
            }

            if (ImGui.Button("Cancel"))
            {
                ImGui.CloseCurrentPopup();
            }

            ImGui.EndPopup();
        }

        open = true;
        if (ImGui.BeginPopupModal("New level", ref open, ImGuiWindowFlags.AlwaysAutoResize))
        {
            ImGui.InputText("Name##newLevel", ref _newLevelName, 64);
            if (ImGui.Button("Create") && _newLevelName.Trim().Length > 0)
            {
                _doc.AddLevel(_newLevelName.Trim());
                ImGui.CloseCurrentPopup();
            }

            ImGui.SameLine();
            if (ImGui.Button("Cancel"))
            {
                ImGui.CloseCurrentPopup();
            }

            ImGui.EndPopup();
        }
    }

    private void Notify(string message)
    {
        _message = message;
        _messageTime = MessageSeconds;
        Console.WriteLine(message);
    }

    // ---- Play-testing -------------------------------------------------------------------------------------

    private void StartPlaytest(float at)
    {
        if (_gl is null || _doc.LevelId is not { } levelId)
        {
            return;
        }

        Begin(GameFlow.ForLevel(_doc.Copy(), levelId, _audio, at, playtest: true));
    }

    private void StartBriefingPreview()
    {
        if (_gl is null || _doc.LevelId is not { } levelId)
        {
            return;
        }

        Begin(GameFlow.ForBriefing(_doc.Copy(), levelId, _audio));
    }

    private void StartCampaign()
    {
        if (_gl is null)
        {
            return;
        }

        Begin(GameFlow.ForCampaign(_doc.Copy(), _audio));
    }

    private void Begin(GameFlow flow)
    {
        // One sound board for the editor's lifetime: OpenAL sources are created once, not per play-test.
        _music.Stop();
        flow.SharedSounds = _sounds;
        try
        {
            flow.Load(_gl!);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            flow.Dispose();
            Notify($"Can't play: {ex.Message}");
            return;
        }

        _playtest = flow;
    }

    private void StopPlaytest()
    {
        _playtest?.Dispose();
        _playtest = null;
        _sounds?.Silence();

        // The view, cursor and selection live here, untouched by the play-test, so they come back as they were.
    }
    /// <summary>Share (pack this campaign into one file) and Import (unpack a shared file and open it).</summary>
    private void DrawShareModals()
    {
        bool open = true;
        ImGui.SetNextWindowSize(new Vector2(620f, 0f));
        if (ImGui.BeginPopupModal("Share campaign", ref open, ImGuiWindowFlags.AlwaysAutoResize))
        {
            ImGui.TextWrapped("Saves the whole campaign (galaxy map, every level and its briefing) as one file. Anyone with PolyGunner can open it to play or edit.");
            ImGui.SetNextItemWidth(-40f);
            ImGui.InputText("File##share", ref _sharePath, 400);
            if (ImGui.Button("Save file") && _sharePath.Trim().Length > 0)
            {
                string file = _sharePath.Trim();
                if (!CampaignPackage.IsPackage(file))
                {
                    file += CampaignPackage.Extension;
                }

                IReadOnlyList<LoadError> errors = CampaignPackage.Pack(_doc.Copy(), file);
                Notify(errors.Count == 0 ? $"Shared as {file}" : $"Share failed: {errors[0].Message}");
                if (errors.Count == 0)
                {
                    OpenFolder(Path.GetDirectoryName(file)!);
                }

                ImGui.CloseCurrentPopup();
            }

            ImGui.SameLine();
            if (ImGui.Button("Cancel##share"))
            {
                ImGui.CloseCurrentPopup();
            }

            ImGui.EndPopup();
        }

        open = true;
        ImGui.SetNextWindowSize(new Vector2(620f, 0f));
        if (ImGui.BeginPopupModal("Import campaign", ref open, ImGuiWindowFlags.AlwaysAutoResize))
        {
            string downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            string[] found = [.. new[] { CampaignPackage.SharedFolder(), downloads }
                .Where(Directory.Exists)
                .SelectMany(d => Directory.GetFiles(d, "*" + CampaignPackage.Extension))
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .Take(12)];
            ImGui.TextWrapped($"Pick a shared campaign, or paste the path of a {CampaignPackage.Extension} file. It's copied into {CampaignLocator.CampaignsRoot()}.");
            foreach (string file in found)
            {
                if (ImGui.Selectable(Path.GetFileName(file), _importPath == file))
                {
                    _importPath = file;
                }
            }

            if (found.Length == 0)
            {
                ImGui.TextDisabled("(none in Documents\\PolyGunner\\Shared or Downloads)");
            }

            ImGui.SetNextItemWidth(-40f);
            ImGui.InputText("File##import", ref _importPath, 400);
            if (ImGui.Button("Import") && File.Exists(_importPath.Trim().Trim('"')))
            {
                Result<string, LoadError> imported = CampaignPackage.Import(_importPath.Trim().Trim('"'), CampaignLocator.CampaignsRoot());
                if (imported.IsOk)
                {
                    Request(Pending.Open, imported.Value!);
                }
                else
                {
                    Notify($"Import failed: {imported.Errors.FirstOrDefault()?.Message}");
                }

                ImGui.CloseCurrentPopup();
            }

            ImGui.SameLine();
            if (ImGui.Button("Cancel##import"))
            {
                ImGui.CloseCurrentPopup();
            }

            ImGui.EndPopup();
        }
    }
    /// <summary>
    /// For documentation screenshots: <c>POLYGUNNER_EDITOR_SHOW</c> opens the editor on a given view, for example
    /// <c>page=galaxy</c>, <c>level=nova-blockade;tab=briefing</c> or <c>dialog=export</c> (also share, import, saveas,
    /// open). Read once, on the first frame. Unknown parts are ignored.
    /// </summary>
    private void ApplyShowRequest()
    {
        if (_showRequestApplied)
        {
            return;
        }

        _showRequestApplied = true;
        string? request = Environment.GetEnvironmentVariable("POLYGUNNER_EDITOR_SHOW");
        if (string.IsNullOrWhiteSpace(request))
        {
            return;
        }

        foreach (string part in request.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] pair = part.Split('=', 2, StringSplitOptions.TrimEntries);
            string value = pair.Length > 1 ? pair[1] : string.Empty;
            switch (pair[0].ToLowerInvariant())
            {
                case "page":
                    _page = value.ToLowerInvariant() switch
                    {
                        "galaxy" => EditorPage.Galaxy,
                        "squad" => EditorPage.Squad,
                        _ => EditorPage.Level,
                    };
                    break;
                case "level" when _doc.Campaign.Levels.ContainsKey(value):
                    _page = EditorPage.Level;
                    _doc.OpenLevel(value);
                    break;
                case "tab":
                    InspectorPanel.ShowTab = value;
                    break;
                case "dialog":
                    switch (value.ToLowerInvariant())
                    {
                        case "export":
                            OpenExport();
                            break;
                        case "share":
                            _sharePath = Path.Combine(CampaignPackage.SharedFolder(), CampaignPackage.FileNameFor(_doc.Campaign.Info.Title));
                            _openShare = true;
                            break;
                        case "import":
                            _openImport = true;
                            break;
                        case "saveas":
                            _openSaveAs = true;
                            break;
                        case "open":
                            _openOpen = true;
                            break;
                    }

                    break;
            }
        }
    }
}
