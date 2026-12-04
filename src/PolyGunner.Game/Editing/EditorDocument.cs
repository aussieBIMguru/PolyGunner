using PolyGunner.Game.Data;

namespace PolyGunner.Game.Editing;

/// <summary>
/// The whole campaign as JSON text: what undo stores and restores. Text compares exactly, so "nothing changed"
/// is easy to spot, and restoring can never share objects with the live campaign.
/// </summary>
public sealed record CampaignSnapshot(string Campaign, string Galaxy, IReadOnlyDictionary<string, string> Levels)
{
    /// <summary>Takes a snapshot.</summary>
    public static CampaignSnapshot Of(Campaign campaign) => new(
        CampaignJson.Write(campaign.Info),
        CampaignJson.Write(campaign.Galaxy),
        campaign.Levels.ToDictionary(p => p.Key, p => CampaignJson.Write(p.Value), StringComparer.Ordinal));

    /// <summary>Rebuilds a campaign from the snapshot.</summary>
    public Campaign Restore()
    {
        var campaign = new Campaign
        {
            Info = System.Text.Json.JsonSerializer.Deserialize(Campaign, CampaignJson.Default.CampaignFile)!,
            Galaxy = System.Text.Json.JsonSerializer.Deserialize(Galaxy, CampaignJson.Default.GalaxyFile)!,
        };

        foreach ((string id, string json) in Levels)
        {
            campaign.Levels[id] = System.Text.Json.JsonSerializer.Deserialize(json, CampaignJson.Default.LevelFile)!;
        }

        return campaign;
    }

    /// <summary>True if both snapshots hold the same text.</summary>
    public bool SameAs(CampaignSnapshot other) =>
        Campaign == other.Campaign && Galaxy == other.Galaxy && Levels.Count == other.Levels.Count &&
        Levels.All(p => other.Levels.TryGetValue(p.Key, out string? json) && json == p.Value);
}

/// <summary>
/// The campaign open in the editor: the data, where it's saved, undo and redo, the dirty flag, which level is open,
/// the selection and the distance cursor. Pure: the ImGui panels call into it, and tests drive it directly.
/// </summary>
/// <remarks>
/// Every edit goes through <see cref="Edit"/>, which snapshots the campaign first. A run of edits with the same key
/// (one drag of a slider, one drag in the viewport) is a single undo step.
/// </remarks>
public sealed class EditorDocument
{
    /// <summary>Most undo steps kept.</summary>
    public const int MaxUndo = 200;

    private readonly List<CampaignSnapshot> _undo = [];
    private readonly List<CampaignSnapshot> _redo = [];
    private readonly List<PlacementRef> _selection = [];
    private CampaignSnapshot _saved;
    private string? _coalesceKey;
    private int _dirtyRevision = -1;
    private bool _dirty;

    /// <summary>Opens <paramref name="campaign"/>, saved at <paramref name="folder"/> (null: never saved).</summary>
    public EditorDocument(Campaign campaign, string? folder)
    {
        Campaign = campaign;
        Folder = folder;
        _saved = CampaignSnapshot.Of(campaign);
        LevelId = campaign.Levels.Keys.FirstOrDefault();
    }

    /// <summary>The campaign being edited. Replaced wholesale by undo and redo, so don't hold on to its objects.</summary>
    public Campaign Campaign { get; private set; }

    /// <summary>Where the campaign is saved, or null if it never has been.</summary>
    public string? Folder { get; private set; }

    /// <summary>The level open in the viewport, if any.</summary>
    public string? LevelId { get; private set; }

    /// <summary>The open level, if any.</summary>
    public LevelFile? Level => LevelId is not null && Campaign.Levels.TryGetValue(LevelId, out LevelFile? level) ? level : null;

    /// <summary>The rail distance the cursor is at (play-test starts here).</summary>
    public float Cursor { get; set; }

    /// <summary>True if there are changes since the last save (worked out once per revision).</summary>
    public bool IsDirty
    {
        get
        {
            if (_dirtyRevision != Revision)
            {
                _dirty = !CampaignSnapshot.Of(Campaign).SameAs(_saved);
                _dirtyRevision = Revision;
            }

            return _dirty;
        }
    }

    /// <summary>The selected items in the open level.</summary>
    public IReadOnlyList<PlacementRef> Selection => _selection;

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    /// <summary>Bumped whenever the data changes (views rebuild their caches when it moves).</summary>
    public int Revision { get; private set; }

    /// <summary>
    /// Makes a change. The campaign is snapshotted first unless this continues the previous edit
    /// (<paramref name="continuing"/> with the same <paramref name="key"/>, e.g. a slider still being dragged).
    /// </summary>
    /// <param name="key">What is being edited, e.g. "inspector.at" or "viewport.drag".</param>
    /// <param name="continuing">True while the same gesture is still going on.</param>
    /// <param name="apply">The change itself.</param>
    public void Edit(string key, bool continuing, Action<Campaign> apply)
    {
        if (!(continuing && key == _coalesceKey))
        {
            Push(_undo, CampaignSnapshot.Of(Campaign));
            _redo.Clear();
        }

        _coalesceKey = continuing ? key : null;
        apply(Campaign);
        Revision++;
    }

    /// <summary>Ends any edit run (the next edit is its own undo step).</summary>
    public void EndGesture() => _coalesceKey = null;

    /// <summary>Steps back one edit.</summary>
    public bool Undo() => Step(_undo, _redo);

    /// <summary>Steps forward one undone edit.</summary>
    public bool Redo() => Step(_redo, _undo);

    /// <summary>Opens a level (clearing the selection).</summary>
    public void OpenLevel(string? levelId)
    {
        LevelId = levelId is not null && Campaign.Levels.ContainsKey(levelId) ? levelId : Campaign.Levels.Keys.FirstOrDefault();
        _selection.Clear();
        Cursor = 0f;
    }

    // ---- Selection -------------------------------------------------------------------------------

    /// <summary>Selects exactly these items.</summary>
    public void Select(IEnumerable<PlacementRef> items)
    {
        _selection.Clear();
        AddToSelection(items);
    }

    /// <summary>Adds items to the selection, or removes ones already in it when <paramref name="toggle"/> is set.</summary>
    public void AddToSelection(IEnumerable<PlacementRef> items, bool toggle = false)
    {
        foreach (PlacementRef item in items)
        {
            if (_selection.Contains(item))
            {
                if (toggle)
                {
                    _selection.Remove(item);
                }
            }
            else
            {
                _selection.Add(item);
            }
        }
    }

    public void ClearSelection() => _selection.Clear();

    // ---- Commands ----------------------------------------------------------------------------------

    /// <summary>Places a palette item at <paramref name="at"/> and selects it.</summary>
    public PlacementRef? Place(PaletteItem item, float at)
    {
        if (Level is null)
        {
            return null;
        }

        PlacementRef placed = default;
        Edit("place", false, _ => placed = Placements.Add(Level!, item, at));
        Select([placed]);
        return placed;
    }

    /// <summary>Deletes the selection.</summary>
    public int DeleteSelection()
    {
        if (Level is null || _selection.Count == 0)
        {
            return 0;
        }

        int removed = 0;
        List<PlacementRef> doomed = [.. _selection];
        Edit("delete", false, _ => removed = Placements.Delete(Level!, doomed));
        _selection.Clear();
        return removed;
    }

    /// <summary>Duplicates the selection a little further along and selects the copies.</summary>
    public void DuplicateSelection(float offset = 50f)
    {
        if (Level is null || _selection.Count == 0)
        {
            return;
        }

        List<PlacementRef> copies = [];
        List<PlacementRef> originals = [.. _selection];
        Edit("duplicate", false, _ => copies = Placements.Duplicate(Level!, originals, offset));
        Select(copies);
    }

    /// <summary>Moves every selected item by <paramref name="delta"/> along the rail (one undo step per drag).</summary>
    public void MoveSelection(float delta, bool continuing)
    {
        if (Level is null || _selection.Count == 0 || delta == 0f)
        {
            return;
        }

        Edit("move", continuing, _ =>
        {
            foreach (PlacementRef item in _selection.Where(i => Placements.Exists(Level!, i)))
            {
                Placements.SetAt(Level!, item, Placements.GetAt(Level!, item) + delta);
            }
        });
    }

    // ---- Levels --------------------------------------------------------------------------------------

    /// <summary>Adds a level (a short weaving rail with a goal) and opens it.</summary>
    public string AddLevel(string name, EnvironmentPreset preset = EnvironmentPreset.GrasslandDay)
    {
        string id = UniqueLevelId(name);
        Edit("add-level", false, c =>
        {
            var level = new LevelFile { Id = id, Name = name };
            LevelEditing.ApplyPreset(level, preset);
            level.Rail.ControlPoints = LevelEditing.WeavingRail(12, id.GetHashCode(StringComparison.Ordinal) & 0xFFFF);
            float length = LevelEditing.RailLength(level);
            level.Placements.Checkpoints.Goal = MathF.Floor((length - 60f) / 10f) * 10f;
            c.Levels[id] = level;
        });
        OpenLevel(id);
        return id;
    }

    /// <summary>Copies the open level under a new id and opens the copy.</summary>
    public string? DuplicateLevel()
    {
        if (Level is null)
        {
            return null;
        }

        LevelFile copy = CampaignJson.Clone(Level);
        string id = UniqueLevelId(copy.Id + "-copy");
        Edit("duplicate-level", false, c => c.Levels[id] = copy with { Id = id, Name = copy.Name + " Copy" });
        OpenLevel(id);
        return id;
    }

    /// <summary>Deletes the open level (galaxy nodes pointing at it are left for the validator to flag).</summary>
    public void DeleteLevel()
    {
        if (LevelId is null)
        {
            return;
        }

        string id = LevelId;
        Edit("delete-level", false, c => c.Levels.Remove(id));
        OpenLevel(null);
    }

    /// <summary>A level id not yet used, made from <paramref name="name"/>.</summary>
    public string UniqueLevelId(string name)
    {
        string slug = new([.. name.ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '-')]);
        slug = string.Join('-', slug.Split('-', StringSplitOptions.RemoveEmptyEntries));
        if (slug.Length == 0)
        {
            slug = "level";
        }

        string id = slug;
        for (int n = 2; Campaign.Levels.ContainsKey(id); n++)
        {
            id = $"{slug}-{n}";
        }

        return id;
    }

    // ---- Saving -------------------------------------------------------------------------------------

    /// <summary>Saves to <paramref name="folder"/> (or the current folder). Returns any errors; none means saved.</summary>
    public IReadOnlyList<LoadError> Save(string? folder = null)
    {
        string? target = folder ?? Folder;
        if (target is null)
        {
            return [new LoadError(string.Empty, string.Empty, "No folder to save to.")];
        }

        IReadOnlyList<LoadError> errors = CampaignStore.Save(Campaign, target);
        if (errors.Count == 0)
        {
            Folder = target;
            _saved = CampaignSnapshot.Of(Campaign);
            _dirtyRevision = -1;
        }

        return errors;
    }

    /// <summary>A deep copy of the campaign as it is now (for play-testing unsaved changes).</summary>
    public Campaign Copy() => CampaignSnapshot.Of(Campaign).Restore();

    private bool Step(List<CampaignSnapshot> from, List<CampaignSnapshot> to)
    {
        if (from.Count == 0)
        {
            return false;
        }

        Push(to, CampaignSnapshot.Of(Campaign));
        CampaignSnapshot snapshot = from[^1];
        from.RemoveAt(from.Count - 1);
        Campaign = snapshot.Restore();
        _coalesceKey = null;
        Revision++;

        // Indices may point at items that no longer exist.
        if (LevelId is not null && !Campaign.Levels.ContainsKey(LevelId))
        {
            OpenLevel(null);
        }
        else if (Level is { } level)
        {
            _selection.RemoveAll(s => !Placements.Exists(level, s));
        }

        return true;
    }

    private static void Push(List<CampaignSnapshot> stack, CampaignSnapshot snapshot)
    {
        stack.Add(snapshot);
        if (stack.Count > MaxUndo)
        {
            stack.RemoveAt(0);
        }
    }
}
