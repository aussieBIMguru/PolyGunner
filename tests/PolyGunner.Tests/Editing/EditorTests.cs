using System.Numerics;
using PolyGunner.Game.Data;
using PolyGunner.Game.Editing;
using PolyGunner.Game.Enemies;
using Xunit;

namespace PolyGunner.Tests.Editing;

public class PlacementsTests
{
    private static LevelFile TestRange() => CampaignJson.Clone(DefaultCampaign.Create().Levels["test-range"]);

    [Fact]
    public void EveryPaletteItemCanBePlacedAndFoundAgain()
    {
        LevelFile level = TestRange();
        foreach (PaletteItem item in Placements.Palette)
        {
            PlacementRef placed = Placements.Add(level, item, 1230f);
            Assert.True(Placements.Exists(level, placed), item.Label);
            Assert.Equal(1230f, Placements.GetAt(level, placed));
        }
    }

    [Fact]
    public void SetAtMovesItemsAndClampsAtZero()
    {
        LevelFile level = TestRange();
        PlacementRef wave = Placements.Add(level, Placements.Palette.First(p => p.Kind == PlacementKind.Wave), 500f);
        Placements.SetAt(level, wave, 820f);
        Assert.Equal(820f, Placements.GetAt(level, wave));
        Placements.SetAt(level, wave, -50f);
        Assert.True(Placements.GetAt(level, wave) >= 0f);
    }

    [Fact]
    public void TheGoalCannotBeDeleted()
    {
        LevelFile level = TestRange();
        float goal = level.Placements.Checkpoints.Goal;
        Placements.Delete(level, [new PlacementRef(PlacementKind.Goal, 0)]);
        Assert.Equal(goal, level.Placements.Checkpoints.Goal);
    }

    [Fact]
    public void DeletingSeveralOfOneKindRemovesTheRightOnes()
    {
        LevelFile level = TestRange();
        level.Placements.Waves.Clear();
        PaletteItem dart = Placements.Palette.First(p => p.Kind == PlacementKind.Wave);
        for (int i = 0; i < 5; i++)
        {
            Placements.Add(level, dart, 100f * (i + 1));
        }

        int removed = Placements.Delete(level, [new PlacementRef(PlacementKind.Wave, 1), new PlacementRef(PlacementKind.Wave, 3)]);

        Assert.Equal(2, removed);
        Assert.Equal([100f, 300f, 500f], level.Placements.Waves.Select(w => w.At));
    }

    [Fact]
    public void DuplicatesAreDeepCopies()
    {
        LevelFile level = TestRange();
        PlacementRef wave = Placements.Add(level, Placements.Palette.First(p => p.Kind == PlacementKind.Wave), 400f);
        PlacementRef copy = Placements.Duplicate(level, [wave], 50f).Single();

        Placements.SetBox(level, copy, new Vector2(3f, 2f));

        Assert.Equal(450f, Placements.GetAt(level, copy));
        Assert.NotEqual(Placements.GetBox(level, wave), Placements.GetBox(level, copy));
    }

    [Theory]
    [InlineData(123f, 120f)]
    [InlineData(126f, 130f)]
    [InlineData(-4f, 0f)]
    public void SnapRoundsToTheGrid(float at, float expected) => Assert.Equal(expected, Placements.Snap(at));
}

public class EditorDocumentTests
{
    private static EditorDocument Open()
    {
        var doc = new EditorDocument(DefaultCampaign.Create(), null);
        doc.OpenLevel("test-range");
        return doc;
    }

    private static PaletteItem Dart => Placements.Palette.First(p => p.Kind == PlacementKind.Wave && p.Enemy == EnemyKind.Dart);

    [Fact]
    public void StartsCleanAndPlacingMakesItDirty()
    {
        EditorDocument doc = Open();
        Assert.False(doc.IsDirty);
        doc.Place(Dart, 300f);
        Assert.True(doc.IsDirty);
    }

    [Fact]
    public void UndoRestoresAndRedoReapplies()
    {
        EditorDocument doc = Open();
        int waves = doc.Level!.Placements.Waves.Count;

        doc.Place(Dart, 300f);
        Assert.Equal(waves + 1, doc.Level!.Placements.Waves.Count);

        Assert.True(doc.Undo());
        Assert.Equal(waves, doc.Level!.Placements.Waves.Count);
        Assert.False(doc.IsDirty);

        Assert.True(doc.Redo());
        Assert.Equal(waves + 1, doc.Level!.Placements.Waves.Count);
    }

    [Fact]
    public void AGestureIsOneUndoStep()
    {
        EditorDocument doc = Open();
        PlacementRef placed = doc.Place(Dart, 300f)!.Value;
        for (int i = 0; i < 10; i++)
        {
            doc.MoveSelection(10f, continuing: true);
        }

        doc.EndGesture();
        Assert.Equal(400f, Placements.GetAt(doc.Level!, placed));

        doc.Undo();
        Assert.Equal(300f, Placements.GetAt(doc.Level!, placed));
    }

    [Fact]
    public void SeparateGesturesAreSeparateSteps()
    {
        EditorDocument doc = Open();
        PlacementRef placed = doc.Place(Dart, 300f)!.Value;
        doc.MoveSelection(10f, continuing: true);
        doc.EndGesture();
        doc.MoveSelection(10f, continuing: true);
        doc.EndGesture();

        doc.Undo();
        Assert.Equal(310f, Placements.GetAt(doc.Level!, placed));
    }

    [Fact]
    public void ANewEditClearsRedo()
    {
        EditorDocument doc = Open();
        doc.Place(Dart, 300f);
        doc.Undo();
        doc.Place(Dart, 500f);
        Assert.False(doc.CanRedo);
    }

    [Fact]
    public void RevertingByHandIsClean()
    {
        EditorDocument doc = Open();
        float speed = doc.Level!.Rail.BaseSpeed;
        doc.Edit("speed", false, _ => doc.Level!.Rail.BaseSpeed = speed + 5f);
        Assert.True(doc.IsDirty);
        doc.Edit("speed", false, _ => doc.Level!.Rail.BaseSpeed = speed);
        Assert.False(doc.IsDirty);
    }

    [Fact]
    public void CopyIsIndependentOfTheDocument()
    {
        EditorDocument doc = Open();
        Campaign copy = doc.Copy();
        doc.Place(Dart, 300f);
        Assert.NotEqual(copy.Levels["test-range"].Placements.Waves.Count, doc.Level!.Placements.Waves.Count);
    }

    [Fact]
    public void AddDuplicateAndDeleteLevels()
    {
        EditorDocument doc = Open();
        string id = doc.AddLevel("My Level!");
        Assert.Equal("my-level", id);
        Assert.Equal(id, doc.LevelId);
        Assert.True(doc.Level!.Placements.Checkpoints.Goal < LevelEditing.RailLength(doc.Level!));

        string? copy = doc.DuplicateLevel();
        Assert.Equal("my-level-copy", copy);

        doc.DeleteLevel();
        Assert.False(doc.Campaign.Levels.ContainsKey("my-level-copy"));
        Assert.NotNull(doc.LevelId);

        Assert.Equal("my-level-2", doc.UniqueLevelId("my level"));
    }

    [Fact]
    public void SavesAndReloads()
    {
        string folder = Path.Combine(Path.GetTempPath(), "pg-editor-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            EditorDocument doc = Open();
            doc.Place(Dart, 777f);
            Assert.Empty(doc.Save(folder));
            Assert.False(doc.IsDirty);

            Result<Campaign, LoadError> loaded = CampaignStore.Load(folder);
            Assert.True(loaded.IsOk);
            Assert.Contains(loaded.Value!.Levels["test-range"].Placements.Waves, w => w.At == 777f);
            Assert.DoesNotContain(CampaignValidator.Validate(loaded.Value!), i => i.Severity == IssueSeverity.Error);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }
    }

    [Fact]
    public void SavingWithNoFolderFailsWithoutThrowing()
    {
        EditorDocument doc = Open();
        Assert.NotEmpty(doc.Save());
    }
}

public class StraightViewTests
{
    [Fact]
    public void OverlayAndMatricesAgree()
    {
        // The ImGui overlay is drawn with ToScreen; the meshes with View * Projection. They must line up.
        var view = new StraightView { Start = 120f, UnitsAcross = 400f, CentreY = 3f, Size = new Vector2(1000f, 500f) };
        Matrix4x4 viewProjection = view.View * view.Projection;
        Vector3[] points = [new(150f, 0f, 0f), new(400f, 8f, -10f), new(300f, -6.5f, 10f), new(519f, 20f, 4f)];
        foreach (Vector3 p in points)
        {
            Vector4 clip = Vector4.Transform(new Vector4(p, 1f), viewProjection);
            var ndc = new Vector2(clip.X / clip.W, clip.Y / clip.W);
            var fromMatrix = new Vector2((ndc.X + 1f) * 0.5f * view.Size.X, (1f - ndc.Y) * 0.5f * view.Size.Y);
            Vector2 fromOverlay = view.ToScreen(p.X, p.Y, p.Z);
            Assert.True(Vector2.Distance(fromMatrix, fromOverlay) < 0.5f, $"{p}: {fromMatrix} vs {fromOverlay}");
        }
    }

    [Fact]
    public void DistanceAtInvertsToScreen()
    {
        var view = new StraightView { Start = 900f, Size = new Vector2(800f, 400f) };
        float x = view.ToScreen(1033f, 0f).X;
        Assert.Equal(1033f, view.DistanceAt(x), 2);
    }

    [Fact]
    public void ZoomKeepsTheAnchorStill()
    {
        var view = new StraightView { Start = 0f, Size = new Vector2(800f, 400f) };
        float before = view.DistanceAt(600f);
        view.Zoom(0.5f, 600f);
        Assert.Equal(before, view.DistanceAt(600f), 2);
        Assert.Equal(200f, view.UnitsAcross, 2);
    }

    [Fact]
    public void ZoomIsClamped()
    {
        var view = new StraightView();
        view.Zoom(0.0001f, 0f);
        Assert.Equal(StraightView.MinUnitsAcross, view.UnitsAcross);
        view.Zoom(1e6f, 0f);
        Assert.Equal(StraightView.MaxUnitsAcross, view.UnitsAcross);
    }

    [Fact]
    public void RulerHasMajorTicksEvery250()
    {
        var ticks = StraightView.RulerTicks(0f, 500f, 50f, 250f).ToList();
        Assert.Equal(11, ticks.Count);
        Assert.Equal([0f, 250f, 500f], ticks.Where(t => t.Major).Select(t => t.At));
    }

    [Theory]
    [InlineData(0f, 40f, "0:00")]
    [InlineData(2400f, 40f, "1:00")]
    [InlineData(3000f, 40f, "1:15")]
    public void TimeLabels(float at, float speed, string expected) => Assert.Equal(expected, StraightView.TimeLabel(at, speed));
}
