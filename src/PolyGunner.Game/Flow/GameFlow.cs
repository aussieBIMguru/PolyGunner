using System.Numerics;
using PolyGunner.Engine.Audio;
using PolyGunner.Engine.Core;
using PolyGunner.Engine.Input;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Audio;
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
/// The galaxy map and briefing are text stand-ins until their real screens land (R4 P5 and P6).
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

    private GL? _gl;
    private SoundBoard? _sounds;
    private IScene? _current;
    private Func<IScene>? _pending;
    private RunState? _run;

    private GameFlow(Campaign campaign, AudioPlayer? audio, string? singleLevelId, float singleLevelStart, bool playtest)
    {
        _campaign = campaign;
        _audio = audio;
        _singleLevelId = singleLevelId;
        _singleLevelStart = singleLevelStart;
        _playtest = playtest;
    }

    /// <summary>A full play-through of <paramref name="campaign"/>, starting at the title.</summary>
    public static GameFlow ForCampaign(Campaign campaign, AudioPlayer? audio) => new(campaign, audio, null, 0f, false);

    /// <summary>One level on a loop, from <paramref name="startDistance"/> (the play-test and <c>--level</c> launch).</summary>
    public static GameFlow ForLevel(Campaign campaign, string levelId, AudioPlayer? audio, float startDistance = 0f, bool playtest = true) =>
        new(campaign, audio, levelId, startDistance, playtest);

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

        if (_singleLevelId is not null)
        {
            Show(CreateSingleLevel);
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
            return;
        }

        if (_current is null)
        {
            return;
        }

        _current.Update(deltaSeconds, input);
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
        if (_current is LevelScene level)
        {
            level.RequestExit();
        }

        IsFinished = true;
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
            case LevelScene level when level.IsFinished:
                return AfterLevel(level);

            case MenuScreen menu when menu.IsDone:
                return _menuNext?.Invoke(menu);

            default:
                return null;
        }
    }

    private Func<MenuScreen, Func<IScene>?>? _menuNext;

    private Func<IScene> AfterLevel(LevelScene level)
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

    private IScene CreateTitle()
    {
        _run = null;
        string campaignTitle = _campaign.Info.Title.ToUpperInvariant();
        List<MenuLine> lines =
        [
            MenuLine.Gap,
            campaignTitle == "POLYGUNNER" ? MenuLine.Gap : new(campaignTitle, MenuLine.Blue, 2),
            MenuLine.Gap,
            MenuLine.Gap,
            new("ARROWS / STICK  FLY    SPACE  FIRE    K  BOMB", MenuLine.Grey),
            new("SHIFT  BOOST    CTRL  BRAKE    Q / E  BANK", MenuLine.Grey),
        ];
        return Menu("POLYGUNNER", lines, _ =>
        {
            _run = new RunState(_campaign.Info);
            return CreateMap;
        }, prompt: "PRESS START");
    }

    /// <summary>Stand-in galaxy map (R4 P5 replaces it): pick the next route as a list.</summary>
    private IScene CreateMap()
    {
        RunState run = _run!;
        GalaxyFile galaxy = _campaign.Galaxy;
        string here = NodeName(run.CurrentNodeId);

        if (run.NeedsToPlayCurrent)
        {
            List<MenuLine> start =
            [
                new($"LIVES {run.Lives}    HITS {run.TotalHits}", MenuLine.Grey),
                MenuLine.Gap,
                new("FIRST STOP", MenuLine.Grey),
                new(here, MenuLine.White, 2),
            ];
            return Menu("GALAXY MAP", start, _ => CreateBriefing, ["LAUNCH"]);
        }

        IReadOnlyList<LinkData> links = run.AvailableLinks(galaxy);
        List<MenuLine> lines =
        [
            new($"LIVES {run.Lives}    HITS {run.TotalHits}", MenuLine.Grey),
            MenuLine.Gap,
            new($"CLEARED: {here}", MenuLine.Green),
            MenuLine.Gap,
            new("CHOOSE YOUR ROUTE", MenuLine.Grey),
        ];
        List<string> options = [.. links.Select(l => NodeName(l.ToNodeId))];
        return Menu("GALAXY MAP", lines, menu =>
        {
            if (links.Count == 0)
            {
                return CreateCampaignComplete;
            }

            run.MoveTo(galaxy, links[Math.Clamp(menu.Choice, 0, links.Count - 1)].ToNodeId);
            return CreateBriefing;
        }, options.Count > 0 ? options : ["CONTINUE"]);
    }

    /// <summary>Stand-in briefing (R4 P6 replaces it): the lines as text.</summary>
    private IScene CreateBriefing()
    {
        LevelFile? level = CurrentLevel();
        if (level is null)
        {
            return CreateMissingLevel();
        }

        List<MenuLine> lines = [new(_campaign.PlanetNameFor(level).ToUpperInvariant(), MenuLine.Blue), MenuLine.Gap];
        foreach (BriefingLine line in level.Briefing.Lines)
        {
            lines.Add(new($"{line.Speaker.ToUpperInvariant()}: {line.Text}", MenuLine.White));
            lines.Add(MenuLine.Gap);
        }

        return Menu(level.Name.ToUpperInvariant(), lines, _ => CreateLevel);
    }

    private IScene CreateLevel()
    {
        LevelFile? level = CurrentLevel();
        if (level is null)
        {
            return CreateMissingLevel();
        }

        return new LevelScene(level, _audio, new LevelSessionOptions { Run = _run, Sounds = _sounds });
    }

    private IScene CreateSingleLevel()
    {
        if (!_campaign.Levels.TryGetValue(_singleLevelId!, out LevelFile? level))
        {
            return Menu("NO SUCH LEVEL", [new(_singleLevelId!, MenuLine.Red)], _ => null);
        }

        _run = new RunState(_campaign.Info);
        return new LevelScene(level, _audio, new LevelSessionOptions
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
            MenuLine.Gap,
        ];

        foreach (WingmateResult wingmate in result.Wingmates)
        {
            string status = wingmate.IsAlive ? "OK" : "DOWN";
            lines.Add(new($"{wingmate.PilotId.ToUpperInvariant(),-8} {status,-5} KILLS {wingmate.Kills}",
                wingmate.IsAlive ? MenuLine.Green : MenuLine.Red));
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
            new($"TOTAL HITS {_run?.TotalHits ?? 0}", MenuLine.Gold, 2),
        ], _ => CreateTitle);

    private IScene CreateMissingLevel() =>
        Menu("MISSING LEVEL", [new($"NODE {_run?.CurrentNodeId} HAS NO LEVEL", MenuLine.Red)], _ => CreateTitle);

    private LevelFile? CurrentLevel()
    {
        NodeData? node = _campaign.Galaxy.Nodes.FirstOrDefault(n => n.Id == _run?.CurrentNodeId);
        return node is not null && _campaign.Levels.TryGetValue(node.LevelId, out LevelFile? level) ? level : null;
    }

    private string NodeName(string nodeId)
    {
        NodeData? node = _campaign.Galaxy.Nodes.FirstOrDefault(n => n.Id == nodeId);
        if (node is null)
        {
            return nodeId.ToUpperInvariant();
        }

        return _campaign.Levels.TryGetValue(node.LevelId, out LevelFile? level)
            ? level.Name.ToUpperInvariant()
            : node.LevelId.ToUpperInvariant();
    }
}
