using System.Numerics;
using PolyGunner.Engine.Audio;
using PolyGunner.Engine.Core;
using PolyGunner.Engine.Input;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Crew;
using PolyGunner.Game.Data;
using PolyGunner.Game.Hud;
using PolyGunner.Game.Scenes;
using Silk.NET.OpenGL;

namespace PolyGunner.Game.Flow;

/// <summary>
/// The scene manager: runs one screen at a time and moves between them with the <see cref="ScreenWipe"/>.
/// A campaign goes Title → Galaxy map → Briefing → Level → Level clear → Galaxy map …, with Game over → Title and
/// Campaign complete → Title. A single-level session (play-testing) just replays its level.
/// </summary>
/// <remarks>
/// The editor also uses it to preview one level's briefing (<see cref="ForBriefing"/>).
/// </remarks>
public sealed class GameFlow : IScene
{
    private const float CoverSeconds = 0.45f;
    private const float RevealSeconds = 0.6f;

    private readonly Campaign _campaign;
    private readonly AudioPlayer? _audio;
    private readonly ScreenWipe _wipe = new();
    private readonly string? _singleLevelId;
    private readonly float _singleLevelStart;
    private readonly bool _playtest;
    private readonly bool _briefingOnly;

    private GL? _gl;
    private SoundBoard? _sounds;
    private IScene? _current;
    private Func<IScene>? _pending;
    private RunState? _run;

    private GameFlow(Campaign campaign, AudioPlayer? audio, string? singleLevelId, float singleLevelStart, bool playtest, bool briefingOnly = false)
    {
        _campaign = campaign;
        _audio = audio;
        _singleLevelId = singleLevelId;
        _singleLevelStart = singleLevelStart;
        _playtest = playtest;
        _briefingOnly = briefingOnly;
    }

    /// <summary>The editor's briefing preview: one level's briefing, then finished.</summary>
    public static GameFlow ForBriefing(Campaign campaign, string levelId, AudioPlayer? audio) =>
        new(campaign, audio, levelId, 0f, true, briefingOnly: true);

    /// <summary>A full play-through of <paramref name="campaign"/>, starting at the title.</summary>
    public static GameFlow ForCampaign(Campaign campaign, AudioPlayer? audio) => new(campaign, audio, null, 0f, false);

    /// <summary>One level on a loop, from <paramref name="startDistance"/> (the play-test and <c>--level</c> launch).</summary>
    public static GameFlow ForLevel(Campaign campaign, string levelId, AudioPlayer? audio, float startDistance = 0f, bool playtest = true) =>
        new(campaign, audio, levelId, startDistance, playtest);

    /// <summary>A campaign run that skips the title, map and briefing and opens on the hangar scramble (the <c>--launch</c> launch).</summary>
    public static GameFlow ForLaunch(Campaign campaign, AudioPlayer? audio) => new(campaign, audio, null, 0f, false) { _startWithLaunch = true };

    private bool _startWithLaunch;

    /// <summary>True in an exported game: levels ignore the debug keys.</summary>
    public bool ReleaseMode { get; set; }

    /// <summary>The game's name on the title screen (an exported game's title); null shows "POLYGUNNER".</summary>
    public string? GameTitle { get; set; }

    /// <summary>A sound board owned by the caller (the editor keeps one across play-tests). Null: the flow makes its own.</summary>
    public SoundBoard? SharedSounds { get; set; }

    /// <summary>
    /// True once a play-test session is over (after the level-clear screen, or a game over). Only play-tests finish;
    /// a campaign or <c>--level</c> session runs until the window closes.
    /// </summary>
    public bool IsFinished { get; private set; }

    /// <summary>The screen showing now.</summary>
    public IScene? Current => _current;

    /// <summary>The run in progress, if any.</summary>
    public RunState? Run => _run;

    /// <inheritdoc />
    public Vector3 ClearColour => _current?.ClearColour ?? Vector3.Zero;

    /// <inheritdoc />
    public void Load(GL gl)
    {
        _gl = gl;
        if (SharedSounds is not null)
        {
            _sounds = SharedSounds;
        }
        else if (_audio is not null)
        {
            _sounds = new SoundBoard(_audio);
        }

        if (_briefingOnly)
        {
            Show(CreateBriefingPreview);
        }
        else if (_singleLevelId is not null)
        {
            Show(CreateSingleLevel);
        }
        else if (_startWithLaunch)
        {
            _run = new RunState(_campaign.Info);
            Show(CreateLaunch);
        }
        else
        {
            Show(CreateTitle);
        }
    }

    /// <inheritdoc />
    public void Update(float deltaSeconds, InputState input)
    {
        _wipe.Update(deltaSeconds);

        if (_pending is not null)
        {
            if (_wipe.IsCovered)
            {
                Swap(_pending);
                _pending = null;
                _wipe.Reveal(RevealSeconds);
            }

            // Keep the outgoing scene animating under the shutters.
            _current?.Update(deltaSeconds, input);
            UpdateCalmMusic(deltaSeconds);
            return;
        }

        if (_current is null)
        {
            return;
        }

        _current.Update(deltaSeconds, input);
        UpdateCalmMusic(deltaSeconds);

        // The scramble ends on a white flash and the level opens out of it: no shutters in between.
        if (_current is LaunchScene { IsDone: true })
        {
            Swap(CreateLaunchedLevel);
            _wipe.SetClear();
            return;
        }

        Func<IScene>? next = NextAfter(_current);
        if (next is not null)
        {
            _pending = next;
            _wipe.Cover(CoverSeconds);
        }
    }

    /// <inheritdoc />
    public void Render(RenderContext context) => _current?.Render(context);

    /// <inheritdoc />
    public void RenderHud(HudRenderer hud)
    {
        _current?.RenderHud(hud);
        _wipe.Draw(hud);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _current?.Dispose();
        _current = null;
        _sounds?.Silence();
    }

    /// <summary>Esc in a play-test: leave the level straight away.</summary>
    public void RequestExit()
    {
        if (_current is ILevelSession level)
        {
            level.RequestExit();
        }

        IsFinished = true;
    }

    /// <summary>
    /// The map and the briefings play the galaxy's track (chosen on the editor's Galaxy page). It carries on from the map
    /// into the briefing; levels start their own track.
    /// </summary>
    private void UpdateCalmMusic(float deltaSeconds)
    {
        if (_sounds is null || _current is not (GalaxyMapScene or BriefingScene))
        {
            return;
        }

        _sounds.SelectTrack(_campaign.Galaxy.Music);
        _sounds.UpdateCalmMusic(deltaSeconds);
    }

    // ---- Transitions ------------------------------------------------------------------------------

    private void Show(Func<IScene> create)
    {
        Swap(create);
        _wipe.SetClear();
    }

    private void Swap(Func<IScene> create)
    {
        _current?.Dispose();
        _sounds?.Silence();
        _current = create();
        _current.Load(_gl!);
    }

    /// <summary>Where to go once <paramref name="scene"/> is done, or null to stay.</summary>
    private Func<IScene>? NextAfter(IScene scene)
    {
        switch (scene)
        {
            case ILevelSession level when level.IsFinished:
                return AfterLevel(level);

            case GalaxyMapScene map when map.IsDone:
                return AfterMap(map);

            case BriefingScene briefing when briefing.IsDone:
                return _briefingOnly ? CreateFinished : ShouldLaunch() ? CreateLaunch : CreateLevel;

            case TitleScene title when title.IsDone:
                return StartRun;

            case MenuScreen menu when menu.IsDone:
                return _menuNext?.Invoke(menu);

            default:
                return null;
        }
    }

    private Func<MenuScreen, Func<IScene>?>? _menuNext;

    private Func<IScene> AfterLevel(ILevelSession level)
    {
        if (_singleLevelId is not null)
        {
            // A play-test goes back to the editor afterwards; a --level session replays.
            Func<IScene> then = _playtest ? CreateFinished : CreateSingleLevel;
            if (level.Outcome == LevelOutcome.Cleared && level.Result is { } result)
            {
                return () => CreateLevelClear(result, then);
            }

            return level.Outcome == LevelOutcome.GameOver && _playtest
                ? () => Menu("GAME OVER", [], _ => then)
                : then;
        }

        RunState run = _run!;
        return level.Outcome switch
        {
            LevelOutcome.Cleared when level.Result is { } result => () =>
            {
                run.ClearLevel(result);
                return CreateLevelClear(result, run.IsCampaignComplete(_campaign.Galaxy) ? CreateCampaignComplete : CreateMap);
            },
            LevelOutcome.GameOver => CreateGameOver,
            _ => CreateMap,
        };
    }

    // ---- Screens ----------------------------------------------------------------------------------

    private MenuScreen Menu(string title, IReadOnlyList<MenuLine> lines, Func<MenuScreen, Func<IScene>?> next,
        IReadOnlyList<string>? options = null, string prompt = "PRESS FIRE", bool allowCancel = false)
    {
        _menuNext = next;
        return new MenuScreen(title, lines, options, _sounds, prompt) { AllowCancel = allowCancel };
    }

    /// <summary>The animated title screen (the art logo, the vortex and the dogfight); Fire or Start begins a run.</summary>
    private IScene CreateTitle()
    {
        _run = null;
        string gameTitle = (GameTitle ?? "PolyGunner").ToUpperInvariant();
        string campaignTitle = _campaign.Info.Title.ToUpperInvariant();
        return new TitleScene(gameTitle, campaignTitle == gameTitle ? null : campaignTitle, _sounds);
    }

    /// <summary>A fresh run, straight onto the galaxy map.</summary>
    private IScene StartRun()
    {
        _run = new RunState(_campaign.Info);
        return CreateMap();
    }

    /// <summary>The galaxy map: launch the first level, or choose and fly the next route.</summary>
    private IScene CreateMap() => new GalaxyMapScene(_campaign, _run!, _sounds);

    /// <summary>Where the map leads once the player has committed.</summary>
    private Func<IScene> AfterMap(GalaxyMapScene map)
    {
        RunState run = _run!;
        if (map.Chosen is { } route)
        {
            run.MoveTo(_campaign.Galaxy, route.ToNodeId);
            return CreateBriefing;
        }

        return run.NeedsToPlayCurrent ? CreateBriefing : CreateCampaignComplete;
    }

    /// <summary>The briefing for the level at the current node.</summary>
    private IScene CreateBriefing()
    {
        LevelFile? level = CurrentLevel();
        return level is null
            ? CreateMissingLevel()
            : new BriefingScene(_campaign, level, _run?.Settings ?? _campaign.Info.Settings, _sounds);
    }

    /// <summary>The editor's briefing preview: just the briefing for one level.</summary>
    private IScene CreateBriefingPreview() =>
        _campaign.Levels.TryGetValue(_singleLevelId!, out LevelFile? level)
            ? new BriefingScene(_campaign, level, _campaign.Info.Settings, _sounds)
            : CreateFinished();

    private IScene CreateLevel() => CreateLevel(launched: false);

    private IScene CreateLaunchedLevel() => CreateLevel(launched: true);

    private IScene CreateLevel(bool launched)
    {
        LevelFile? level = CurrentLevel();
        if (level is null)
        {
            return CreateMissingLevel();
        }

        return CreateLevelSession(level, new LevelSessionOptions { Run = _run, Sounds = _sounds, DebugKeys = !ReleaseMode, LaunchArrival = launched });
    }

    /// <summary>
    /// True when the hangar scramble plays before this level: the first mission of a run, a rail level, and the
    /// campaign has it switched on.
    /// </summary>
    private bool ShouldLaunch() =>
        _run is { ClearedNodes.Count: 0 } run && run.Settings.LaunchSequence && CurrentLevel() is { Mode: LevelMode.Rail };

    /// <summary>The squad scrambling out of the carrier's launch bay.</summary>
    private IScene CreateLaunch() => new LaunchScene(SquadSetup.From(_run!.Settings), _sounds);

    /// <summary>The scene for a level, by how it plays: on the rail, or a free-flight dogfight.</summary>
    private ILevelSession CreateLevelSession(LevelFile level, LevelSessionOptions options) => level.Mode == LevelMode.Dogfight
        ? new DogfightScene(level, _audio, options)
        : new LevelScene(level, _audio, options);

    private IScene CreateSingleLevel()
    {
        if (!_campaign.Levels.TryGetValue(_singleLevelId!, out LevelFile? level))
        {
            return Menu("NO SUCH LEVEL", [new(_singleLevelId!, MenuLine.Red)], _ => null);
        }

        _run = new RunState(_campaign.Info);
        return CreateLevelSession(level, new LevelSessionOptions
        {
            Run = _run,
            StartDistance = _singleLevelStart,
            Playtest = _playtest,
            Sounds = _sounds,
        });
    }

    private IScene CreateLevelClear(LevelResult result, Func<IScene> then)
    {
        List<MenuLine> lines =
        [
            new(result.LevelName.ToUpperInvariant(), MenuLine.Blue),
            MenuLine.Gap,
            new($"HITS {result.Hits:000}", MenuLine.White, 2),
        ];

        if (result.ShotsFired > 0)
        {
            lines.Add(new($"HIT RATE {MathF.Round(result.HitRate * 100f):0}%  ({result.ShotsHit}/{result.ShotsFired})", MenuLine.White));
        }

        lines.Add(MenuLine.Gap);

        // Crew notes: who's fine, who's hurt, who's sitting the next one out, who's back.
        foreach (WingmateResult wingmate in result.Wingmates)
        {
            string name = wingmate.PilotId.ToUpperInvariant();
            (string note, Vector4 colour) = wingmate.Status switch
            {
                WingmateStatus.Downed => ($"{name} DOWN - OUT NEXT MISSION", MenuLine.Red),
                WingmateStatus.Resting => ($"{name} RESTED - BACK NEXT MISSION", MenuLine.Grey),
                WingmateStatus.Damaged => ($"{name} REPAIRED  KILLS {wingmate.Kills}", MenuLine.Gold),
                _ => ($"{name} OK  KILLS {wingmate.Kills}", MenuLine.Green),
            };
            lines.Add(new(note, colour));
        }

        lines.Add(MenuLine.Gap);
        lines.Add(new($"BONUS +{result.Bonus}", MenuLine.Gold));
        if (_run is not null && _singleLevelId is null)
        {
            lines.Add(new($"TOTAL {_run.TotalHits}", MenuLine.Grey));
        }

        return Menu("LEVEL CLEAR", lines, _ => then);
    }

    /// <summary>The end of a play-test: a blank screen while the editor takes over.</summary>
    private IScene CreateFinished()
    {
        IsFinished = true;
        return new MenuScreen(string.Empty, [], sounds: null, prompt: string.Empty);
    }

    private IScene CreateGameOver() =>
        Menu("GAME OVER", [MenuLine.Gap, new($"HITS {_run?.TotalHits ?? 0}", MenuLine.Grey)], _ => CreateTitle);

    private IScene CreateCampaignComplete() =>
        Menu("CAMPAIGN COMPLETE", [
            MenuLine.Gap,
            new(_campaign.Info.Title.ToUpperInvariant(), MenuLine.Blue),
            MenuLine.Gap,
            .. _campaign.Info.Epilogue.Select(line => line.Length == 0 ? MenuLine.Gap : new MenuLine(line.ToUpperInvariant(), MenuLine.White)),
            .. _campaign.Info.Epilogue.Count > 0 ? [MenuLine.Gap] : Array.Empty<MenuLine>(),
            new($"TOTAL HITS {_run?.TotalHits ?? 0}", MenuLine.Gold, 2),
        ], _ => CreateTitle);

    private IScene CreateMissingLevel() =>
        Menu("MISSING LEVEL", [new($"NODE {_run?.CurrentNodeId} HAS NO LEVEL", MenuLine.Red)], _ => CreateTitle);

    private LevelFile? CurrentLevel()
    {
        NodeData? node = _campaign.Galaxy.Nodes.FirstOrDefault(n => n.Id == _run?.CurrentNodeId);
        return node is not null && _campaign.Levels.TryGetValue(node.LevelId, out LevelFile? level) ? level : null;
    }
}
