using System.Numerics;
using PolyGunner.Engine.Audio;
using PolyGunner.Engine.Core;
using PolyGunner.Engine.Input;
using PolyGunner.Engine.Physics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Crew;
using PolyGunner.Game.Data;
using PolyGunner.Game.Enemies;
using PolyGunner.Game.Flight;
using PolyGunner.Game.Flow;
using PolyGunner.Game.Hud;
using PolyGunner.Game.Meshes;
using PolyGunner.Game.World;
using Silk.NET.Input;
using Silk.NET.OpenGL;

namespace PolyGunner.Game.Scenes;

/// <summary>How a level scene finished.</summary>
public enum LevelOutcome
{
    /// <summary>Still flying.</summary>
    Playing,

    /// <summary>Flew through the goal.</summary>
    Cleared,

    /// <summary>Out of lives.</summary>
    GameOver,

    /// <summary>The player asked to leave (Esc in a play-test).</summary>
    Exit,
}

/// <summary>How a level is being played.</summary>
public sealed record LevelSessionOptions
{
    /// <summary>The run it belongs to (lives, laser tier, wingmate health). Null: a stand-alone run with default settings.</summary>
    public RunState? Run { get; init; }

    /// <summary>Rail distance to start from (play-testing from the editor's cursor).</summary>
    public float StartDistance { get; init; }

    /// <summary>True when launched from the editor: Esc leaves, and debug keys are on.</summary>
    public bool Playtest { get; init; }

    /// <summary>A sound board shared across scenes (the flow owns it). Null: the scene makes its own.</summary>
    public SoundBoard? Sounds { get; init; }

    /// <summary>False in an exported game: the debug keys (End, F7–F12, Backspace) do nothing.</summary>
    public bool DebugKeys { get; init; } = true;

    /// <summary>
    /// True when the level follows the hangar scramble (<see cref="LaunchScene"/>): it opens out of a white flash on a
    /// boost, with the wingmates streaking ahead and peeling away before the roll call.
    /// </summary>
    public bool LaunchArrival { get; init; }
}

/// <summary>
/// One rail level, built from a <see cref="LevelFile"/>: the rail and scenery, scripted enemy waves, lasers, pickups
/// and sound, the crew (chases, rescues, assists, comms, the crash sequence), and the level flow: checkpoint rings,
/// lives with respawn at the last checkpoint, boss-zone warnings and the goal.
/// </summary>
/// <remarks>
/// Debug keys handled here: End clear the level now, Insert knock 12 off everything open to fire, F7 god mode, F8 cycle laser tier, F9 toggle enemy spawns,
/// F10 trigger a crew event (chase, rescue, assist in turn), F11 crash, Backspace restart from the start of the rail.
/// </remarks>
public sealed class LevelScene : ILevelSession
{
    private const float PropsBehind = 15f;
    private const int MaxCollisionIterations = 12;
    private const float FaceOnThreshold = 0.35f;
    private const float FaceOnPushStep = 0.75f;
    private const float TrailInterval = 0.06f;

    // ---- Opening and respawn transitions -----------------------------------------------------
    private const float OpeningBlackSeconds = 0.8f;
    private const float OpeningRevealSeconds = 1.1f;
    private const float OpeningLetterboxSeconds = 3.8f;
    private const float TitleSeconds = 2.6f;
    private const float RespawnCoverSeconds = 0.45f;
    private const float RespawnRevealSeconds = 0.7f;
    private const float GameOverDelay = 2.5f;
    private const float ClearFlyOnSeconds = 1.2f;
    private const float BannerSeconds = 3.2f;
    private const float RingRadius = 9.5f;
    private const float RingCentreY = 0.75f;

    private static readonly SceneLighting _lighting = new(new Vector3(-0.4f, -1f, -0.35f), 0.35f);
    private static readonly Vector4 _flashWhite = Palette.Glow(1f, 1f, 1f);

    private readonly LevelRuntime _level;
    private readonly RailPath _rail;
    private readonly PlayerShip _ship;
    private readonly ChaseCamera _chase = new();
    private readonly AudioPlayer? _audio;
    private readonly List<Mesh> _meshes = [];
    private readonly Dictionary<EnemyKind, (Mesh[] Normal, Mesh[] Flash)> _enemyMeshes = [];
    private readonly List<Mesh> _asteroidMeshes = [];
    private readonly Dictionary<PilotId, (Mesh Normal, Mesh Flash)> _wingmateMeshes = [];
    private readonly List<CrewMarker> _crewMarkers = [];
    private readonly ScreenWipe _wipe = new();
    private readonly ShieldAlarm _alarm = new();
    private float _openingTime;

    private PropField _props = new([]);
    private CombatWorld? _combat;
    private Squadron? _squad;
    private SoundBoard? _sounds;
    private Mesh? _allyLaserMesh;
    private float _trailTimer;
    private bool _crashRequested;
    private bool _debugClear;
    private CrewEventKind _debugEvent = CrewEventKind.Chase;

    private Mesh? _shipMesh;
    private readonly EnvironmentRenderer _environment;
    private Mesh? _pillarMesh;
    private Mesh? _blockMesh;
    private Mesh? _archMesh;
    private Mesh? _postMesh;
    private Mesh? _gateMesh;
    private Mesh? _riseTowerMesh;
    private Mesh? _crossBarMesh;
    private Mesh? _plasmaLaserMesh;
    private Mesh? _laserMesh;
    private Mesh? _plasmaMesh;
    private Mesh? _deflectedMesh;
    private Mesh? _chargeMesh;
    private Mesh? _enemyBoltMesh;
    private Mesh? _hotShardMesh;
    private Mesh? _debrisShardMesh;
    private Mesh? _fireballMesh;
    private Mesh? _smallRingMesh;
    private Mesh? _largeRingMesh;
    private Mesh? _upgradeMesh;

    private Mesh? _midwayRingMesh;
    private Mesh? _preBossRingMesh;

    // ---- Round 7: landmarks, lava, bombs, night and weather ---------------------------------------
    private readonly List<Mesh> _boulderMeshes = [];
    private readonly List<Mesh> _skyscraperMeshes = [];
    private Mesh? _hillMesh;
    private Mesh? _hangarMesh;
    private readonly List<Mesh> _canopyMeshes = [];
    private readonly List<Mesh> _tallTreeMeshes = [];
    private Mesh? _stationMesh;
    private Mesh? _stationAlarmMesh;
    private Mesh? _lavaMesh;
    private Mesh? _bombPickupMesh;
    private WeatherRenderer _weather;
    private readonly List<PointLight> _lights = [];

    // ---- Round 8: fog zones, boss pilots, bosses that reshape the world ------------------------------
    private FogField _fog;
    private FogState _fogState;
    private float _bossFogWeight;
    private readonly BossPilotDirector? _pilotDirector;
    private bool _playerHitThisStep;
    private int _environmentVersion;
    private EnvironmentData? _pendingEnvironment;
    private EnvironmentData _liveEnvironment;
    private float _environmentFlash;
    private GL? _gl;
    private readonly List<(float Distance, PointLight Light)> _lightCandidates = [];
    private float _bombFlash;

    private float _time;
    private float _hitFlash;
    private ReticleScreen _reticles;

    // ---- Level flow -------------------------------------------------------------------------------
    private readonly LevelSessionOptions _options;
    private readonly RunState _run;
    private readonly LevelProgress _progress;
    private Dictionary<PilotId, int> _checkpointHealth = [];
    private readonly SquadSetup _squadSetup;
    private string? _banner;
    private float _bannerTime;
    private int _sirensLeft;
    private float _sirenTimer;
    private float _outcomeTimer;
    private int _crashesCounted;

    // ---- Out of the hangar scramble: the level opens on a white flash and a boost ------------------
    private const float ArrivalSeconds = 2.6f;
    private const float ArrivalFlashSeconds = 0.7f;
    private static readonly Vector3[] _arrivalSlots = [new(-5f, 1.5f, 10f), new(5f, 1.5f, 13f), new(0f, 3f, 18f)];
    private float _arrivalTime = -1f;

    // ---- The end: a boss fight (if the level has one), then the squad forms up and blasts off ------
    private readonly BossFight? _boss;
    private VictoryOutro? _outro;
    private bool _bossMusicOn;

    /// <summary>Creates the scene for a level. With no audio player it runs silently.</summary>
    public LevelScene(LevelFile level, AudioPlayer? audio = null, LevelSessionOptions? options = null)
    {
        _audio = audio;
        _options = options ?? new LevelSessionOptions();
        _run = _options.Run ?? new RunState(new CampaignFile());
        _level = LevelBuilder.Build(level);
        _rail = _level.Rail;
        float start = Math.Clamp(_options.StartDistance, 0f, MathF.Max(0f, _level.Goal - 1f));
        _progress = new LevelProgress(level.Placements.Checkpoints, start);
        _boss = _level.HasBoss ? new BossFight(level.Boss) : null;

        // The squad and ship class come from the run's campaign settings.
        _squadSetup = SquadSetup.From(_run.Settings);

        // Space levels have no ground to bounce on: a crash tumbles and blows up in mid-air.
        FlightTuning tuning = ShipClasses.Flight(_squadSetup.ShipClass) with { CruiseSpeed = level.Rail.BaseSpeed };
        if (!_level.HasGround)
        {
            tuning = tuning with { CrashMaxSeconds = 1.5f };
        }

        _ship = new PlayerShip(tuning);
        _environment = new EnvironmentRenderer(level.Environment, _rail);
        _weather = new WeatherRenderer(level.Environment.Weather);
        _liveEnvironment = level.Environment;
        _fog = new FogField(level.Environment);
        _fogState = _fog.At(start);
        if (_boss is not null)
        {
            PilotId? pilot = BossPilots.Resolve(level.Boss, level.BossPilot);
            _pilotDirector = pilot is null ? null : new BossPilotDirector(pilot, level.BossPilot, Roster.Profile(_squadSetup.Lead).SpokenName);
        }
    }

    /// <inheritdoc />
    public Vector3 ClearColour => _fogState.HidesSky ? _fogState.Colour : _environment.ClearColour;

    /// <summary>The fog where the player is (tests read it).</summary>
    public FogState Fog => _fogState;

    /// <summary>How the level has gone so far.</summary>
    public LevelOutcome Outcome { get; private set; }

    /// <summary>
    /// True once the scene is ready to hand over: straight away for a game over or exit, after a short victory
    /// fly-on past the goal for a clear.
    /// </summary>
    public bool IsFinished => Outcome switch
    {
        LevelOutcome.Playing => false,
        LevelOutcome.Cleared => _outcomeTimer >= ClearFlyOnSeconds,
        _ => true,
    };

    /// <summary>The level's results, once <see cref="Outcome"/> is Cleared.</summary>
    public LevelResult? Result { get; private set; }

    /// <summary>The level being played.</summary>
    public LevelFile Level => _level.Level;

    /// <summary>The run this level belongs to.</summary>
    public RunState Run => _run;

    /// <summary>The player's ship (tests and the editor's play-test read it).</summary>
    public PlayerShip Ship => _ship;

    /// <inheritdoc />
    public void Load(GL gl)
    {
        _gl = gl;
        _props = _level.Props;
        _combat = new CombatWorld(_rail, _props, _level.Waves, ShipClasses.Weapons(_squadSetup.ShipClass)) { HasGround = _level.HasGround };
        _squad = new Squadron(_level.CrewCues, squad: _squadSetup) { AssistsEnabled = _level.Level.RandomAssists };
        if (_options.Sounds is not null)
        {
            _sounds = _options.Sounds;
        }
        else if (_audio is not null)
        {
            _sounds = new SoundBoard(_audio);
        }

        Mesh Upload(MeshData data)
        {
            Mesh mesh = Mesh.Upload(gl, data);
            _meshes.Add(mesh);
            return mesh;
        }

        // ---- World -----------------------------------------------------------------------
        _shipMesh = Upload(ShipMeshes.ForClass(_squadSetup.ShipClass, Roster.Profile(_squadSetup.Lead).Livery));
        _environment.Load(gl, _progress.CheckpointDistance);
        _pillarMesh = Upload(TerrainMeshes.Pillar(Palette.Hex(0x9AA3B5), Palette.Hex(0xE0A030)));
        _blockMesh = Upload(TerrainMeshes.Pillar(Palette.Hex(0x8A5A44), Palette.Hex(0xD04030)));
        _archMesh = Upload(TerrainMeshes.Arch(Palette.Hex(0xB5874F), Palette.Hex(0xD9D9D9)));
        _postMesh = Upload(TerrainMeshes.Pillar(Palette.Hex(0xC8CCD4), Palette.Hex(0xE04030)));
        _gateMesh = Upload(TerrainMeshes.Gate(Palette.Hex(0x7A8494), Palette.Glow(1f, 0.8f, 0.2f)));
        _riseTowerMesh = Upload(TerrainMeshes.RiseTower(Palette.Hex(0x7A6A8A), Palette.Hex(0xE0B020), Palette.Hex(0x202020)));
        _crossBarMesh = Upload(TerrainMeshes.CrossBar(Palette.Hex(0x8A8E99), Palette.Hex(0xB0B4C0), Palette.Glow(1f, 0.35f, 0.2f)));
        for (int i = 0; i < 3; i++)
        {
            _asteroidMeshes.Add(Upload(TerrainMeshes.Asteroid(i + 1, Palette.Hex(0x8A7E70), Palette.Hex(0x5A5048))));
        }

        // Landmarks: rocks and hills take their tops from the ground; skyscraper windows light up in the dark.
        EnvironmentData environment = _level.Level.Environment;
        List<string> ground = environment.Ground.Colours;
        Vector3 groundA = HexColour.ParseOrMagenta(ground.Count > 0 ? ground[0] : "#5A7A44");
        Vector3 groundB = HexColour.ParseOrMagenta(ground.Count > 1 ? ground[1] : ground.FirstOrDefault() ?? "#4A6A38");
        for (int i = 0; i < 3; i++)
        {
            _boulderMeshes.Add(Upload(LandmarkMeshes.Boulder(i + 11, Palette.Hex(0x84786C), Palette.Hex(0x5C524A))));
            _skyscraperMeshes.Add(Upload(LandmarkMeshes.Skyscraper(i + 5, Palette.Hex(i switch { 0 => 0x5A6270, 1 => 0x6A6458, _ => 0x4E5A66 }),
                Palette.Hex(0x8A92A0), environment.IsDark)));
        }

        _hillMesh = Upload(LandmarkMeshes.Hill(new Vector4(groundA * 0.9f, 1f), new Vector4(groundB * 0.75f, 1f), Palette.Hex(0x6A6058)));
        _hangarMesh = Upload(LandmarkMeshes.Hangar(Palette.Hex(0x5C6470), Palette.Hex(0x7A8290), Palette.Hex(0x3A4048),
            Palette.Hex(0xE0B020), Palette.Hex(0x202020), Palette.Glow(1f, 0.95f, 0.75f)));
        for (int i = 0; i < 3; i++)
        {
            _canopyMeshes.Add(Upload(Round8PropMeshes.CanopyCrown(31 + (i * 7))));
            _tallTreeMeshes.Add(Upload(Round8PropMeshes.TallTree(41 + (i * 5))));
        }

        _stationMesh = Upload(Round8PropMeshes.StationSection(alarm: false));
        _stationAlarmMesh = Upload(Round8PropMeshes.StationSection(alarm: true));
        _weather.Load(gl);

        // ---- Enemies, every frame of each with a white hit-flash twin ------------------------
        foreach (EnemyKind kind in Enum.GetValues<EnemyKind>())
        {
            MeshData[] frames = EnemyMeshes.Frames(kind);
            _enemyMeshes[kind] = ([.. frames.Select(Upload)], [.. frames.Select(f => Upload(f.Recoloured(_flashWhite)))]);
        }

        // ---- Wingmates: the squad's ship class in each pilot's colours ----------------------------
        foreach (PilotId member in _squadSetup.Wingmates)
        {
            MeshData data = ShipMeshes.ForClass(_squadSetup.ShipClass, Roster.Profile(member).Livery);
            _wingmateMeshes[member] = (Upload(data), Upload(data.Recoloured(_flashWhite)));
        }

        // ---- Shots, debris and pickups (full-bright so they read at a glance) -------------------
        _laserMesh = Upload(EffectMeshes.Octahedron(Palette.Glow(0.4f, 1f, 0.4f), Palette.Glow(0.8f, 1f, 0.8f)));
        _plasmaLaserMesh = Upload(EffectMeshes.Octahedron(Palette.Glow(0.35f, 0.6f, 1f), Palette.Glow(0.8f, 0.9f, 1f)));
        _deflectedMesh = Upload(EffectMeshes.Octahedron(Palette.Glow(0.3f, 1f, 1f), Palette.Glow(1f, 1f, 1f)));
        _chargeMesh = Upload(EffectMeshes.Octahedron(Palette.Glow(1f, 0.95f, 0.4f), Palette.Glow(1f, 0.6f, 0.15f)));
        _allyLaserMesh = Upload(EffectMeshes.Octahedron(Palette.Glow(1f, 0.65f, 0.2f), Palette.Glow(1f, 0.9f, 0.6f)));
        _enemyBoltMesh = Upload(EffectMeshes.Octahedron(Palette.Glow(1f, 0.25f, 0.55f), Palette.Glow(1f, 0.85f, 0.9f)));
        _plasmaMesh = Upload(EffectMeshes.Octahedron(Palette.Glow(0.35f, 1f, 0.55f), Palette.Glow(0.9f, 1f, 0.9f)));
        _hotShardMesh = Upload(EffectMeshes.Shard(Palette.Glow(1f, 0.6f, 0.1f), Palette.Glow(1f, 0.9f, 0.3f)));
        _debrisShardMesh = Upload(EffectMeshes.Shard(Palette.Hex(0x50545C), Palette.Hex(0x2A2C30)));
        _fireballMesh = Upload(EffectMeshes.Octahedron(Palette.Glow(1f, 0.85f, 0.3f), Palette.Glow(1f, 0.5f, 0.1f)));
        _smallRingMesh = Upload(EffectMeshes.Ring(1.2f, 0.18f, 10, Palette.Hex(0xD8DCE8), Palette.Glow(0.7f, 0.85f, 1f)));
        _largeRingMesh = Upload(EffectMeshes.Ring(1.8f, 0.25f, 12, Palette.Hex(0xF0C040), Palette.Glow(1f, 0.85f, 0.3f)));
        _upgradeMesh = Upload(EffectMeshes.Octahedron(Palette.Glow(0.3f, 0.5f, 1f), Palette.Glow(0.85f, 0.95f, 1f)));
        _lavaMesh = Upload(EffectMeshes.Octahedron(Palette.Glow(1f, 0.45f, 0.08f), Palette.Glow(1f, 0.85f, 0.3f)));
        _bombPickupMesh = Upload(EffectMeshes.Octahedron(Palette.Glow(1f, 0.3f, 0.2f), Palette.Glow(1f, 0.95f, 0.85f)));

        // ---- Level flow: checkpoint rings ------------------------------------------------------------
        _midwayRingMesh = Upload(EffectMeshes.Ring(RingRadius, 0.6f, 16, Palette.Hex(0xC0C8D8), Palette.Glow(0.4f, 0.8f, 1f)));
        _preBossRingMesh = Upload(EffectMeshes.Ring(RingRadius, 0.6f, 16, Palette.Hex(0xD8B060), Palette.Glow(1f, 0.45f, 0.3f)));

        // ---- Carry the run in: lives and laser from the run, wingmates as they were ---------------------
        _ship.LaserTier = _run.LaserTier;
        _checkpointHealth = RunWingmateHealth();
        StartAt(_progress.CheckpointDistance);
        BeginLevel();
        if (_options.LaunchArrival && _progress.CheckpointDistance <= 0f)
        {
            _arrivalTime = 0f;
        }
        Console.WriteLine($"{_level.Level.Name}: {_rail.Length:0} units, {_props.Props.Count} props, {_combat.Script.Waves.Count} enemy waves, {_squad.Cues.Count} crew cues");
        Console.WriteLine(_audio?.IsAvailable == true ? "Audio: OpenAL ready" : "Audio: silent");
    }

    /// <inheritdoc />
    public void Update(float deltaSeconds, InputState input)
    {
        if (_combat is null || _squad is null)
        {
            return;
        }

        if (_options.DebugKeys)
        {
            HandleDebugKeys(input, _combat, _squad);
        }

        _time += deltaSeconds;
        _hitFlash = MathF.Max(0f, _hitFlash - (deltaSeconds * 4f));
        if (_arrivalTime >= 0f)
        {
            if (_arrivalTime == 0f)
            {
                _combat.Sounds.Play(Sfx.Boost, 1f, 0.95f);
            }

            _arrivalTime += deltaSeconds;
        }

        // Remember the state edges that trigger sounds.
        BoostMode boostBefore = _ship.BoostMode;
        bool rollingBefore = _ship.IsDeflecting;
        bool rechargingBefore = _ship.Boost.IsRecharging;

        // In the outro the autopilot flies and the guns fall silent.
        float groundY = _level.HasGround ? RailSpace.GroundY(_rail, _ship.RailDistance) : float.NegativeInfinity;
        FlightControls controls = _outro?.Controls(_ship) ?? FlightControls.From(input);
        _ship.Update(deltaSeconds, controls, groundY);
        if (_crashRequested)
        {
            _crashRequested = false;
            _ship.ForceCrash();
        }

        _combat.Context.Darkness = _liveEnvironment.Darkness;
        CombatStepResult combat = _combat.Update(deltaSeconds, _ship, _outro is null && input.IsHeld(GameAction.Fire));
        _playerHitThisStep = combat.PlayerHit;
        foreach (string announcement in _combat.Context.Announcements)
        {
            ShowBanner(announcement);
        }

        _combat.Context.Announcements.Clear();
        _run.Bombs += _combat.TakeBombsCollected();
        _bombFlash = MathF.Max(0f, _bombFlash - (deltaSeconds * 2.5f));
        if (input.WasPressed(GameAction.Bomb) && _outro is null && _ship.IsFlying && _run.Bombs > 0)
        {
            _run.Bombs--;
            _combat.DetonateSmartBomb(_ship);
            _bombFlash = 1f;
            _chase.Shake(0.5f);
        }

        if (combat.PlayerHit)
        {
            _hitFlash = 1f;
            _chase.Shake(0.6f);
        }

        if (combat.BigExplosion)
        {
            _chase.Shake(0.4f);
        }

        if (_ship.IsFlying && !_ship.IsUntouchable)
        {
            ResolveCollisions(_combat.Sounds);
        }

        // Ship events now hold this step's crash, bounce, explosion or respawn, wherever they came from.
        if (_ship.Crashes > _crashesCounted)
        {
            _crashesCounted = _ship.Crashes;
            OnCrashed();
        }

        ShowCrashEffects(deltaSeconds, _ship.Events, _combat);
        if (_ship.Events.HasFlag(ShipEvents.Respawned))
        {
            RespawnAtCheckpoint();
        }

        UpdateTransitions(deltaSeconds, _ship.Events);
        UpdateProgress(deltaSeconds, _combat);
        UpdateBoss(deltaSeconds, _combat);

        _outro?.Update(deltaSeconds, _ship, _squad);
        _squad.Update(deltaSeconds, _ship, _combat);
        if (_outro is { IsBlastingOff: true } && !_chase.IsFrozen)
        {
            _chase.IsFrozen = true;
            _combat.Sounds.Play(Sfx.Boost, 1f, 0.85f);
        }

        if (_outro is { IsFinished: true } && Outcome == LevelOutcome.Playing)
        {
            Outcome = LevelOutcome.Cleared;
        }

        _chase.Update(deltaSeconds, _rail, _ship);
        bool arrivalBoost = _arrivalTime is >= 0f and < 1.4f;
        _environment.Update(deltaSeconds, _ship.RailDistance, arrivalBoost ? BoostMode.Boost : _ship.BoostMode);
        _weather.Update(deltaSeconds);
        UpdateFogAndWorld(deltaSeconds);
        if (_weather.ThunderNow)
        {
            _combat.Sounds.Play(Sfx.Thunder, 0.8f, 0.85f + (0.3f * Hash.Unit((int)(_time * 10f), 7, 1)));
        }

        PlayFlightSounds(_combat.Sounds, boostBefore, rollingBefore, rechargingBefore);
        _alarm.Update(deltaSeconds, _ship, _combat.Sounds);

        if (_sounds is not null)
        {
            _sounds.Flush(_combat.Sounds);
            _sounds.UpdateEngine(_ship);
            _sounds.UpdateMusic(deltaSeconds, _ship);
        }
        else
        {
            _combat.Sounds.Clear();
        }
    }

    /// <inheritdoc />
    public void Render(RenderContext context)
    {
        if (_combat is null || _shipMesh is null || _pillarMesh is null ||
            _blockMesh is null || _archMesh is null)
        {
            return;
        }

        FlatRenderer flat = context.Flat;
        Camera camera = _chase.Camera;
        ApplyPendingEnvironment();

        // A dark level dims the sun; lightning and a smart bomb flash it bright again for a moment; black fog dims it.
        EnvironmentData environment = _liveEnvironment;
        float flash = MathF.Max(MathF.Max(_weather.Flash, _bombFlash), _environmentFlash);
        float brightness = MathF.Min(1.6f, (environment.LightBrightness * (1f - (0.75f * _fogState.Darken))) + (flash * 1.1f));
        flat.Begin(camera, context.Aspect, context.TargetSize, _lighting with { Brightness = brightness }, context.Settings, _fogState.Fade);

        // Sky and backdrop first (unlit by the scene's point lights), then the ground, clouds and stars around the player.
        // Thick fog swallows the sky as well.
        float distance = _ship.RailDistance;
        _environment.DrawBackground(flat, camera.Position, fogged: _fogState.HidesSky);
        float drawLimit = distance + _fogState.CullDistance;
        if (environment.IsDark || _fogState.Darken > 0.05f)
        {
            GatherLights(camera.Position, drawLimit);
            flat.SetPointLights(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_lights));
        }

        _environment.DrawForeground(flat, camera.Position, distance);

        // Props from just behind the camera out to the pop-in distance (long ones, like a hangar, from further back).
        float propTime = _combat.Context.Time;
        foreach (Prop prop in _props.Range(distance - PropsBehind - _props.MaxReach, drawLimit))
        {
            Mesh mesh = prop.Kind switch
            {
                PropKind.Arch => _archMesh,
                PropKind.Block => _blockMesh,
                PropKind.Post => _postMesh!,
                PropKind.Gate => _gateMesh!,
                PropKind.RiseTower => _riseTowerMesh!,
                PropKind.CrossBar => _crossBarMesh!,
                PropKind.Asteroid => _asteroidMeshes[(int)(prop.Phase * 997f) % _asteroidMeshes.Count],
                PropKind.Boulder => _boulderMeshes[(int)(MathF.Abs(prop.Position.X + prop.Position.Z) * 0.37f) % _boulderMeshes.Count],
                PropKind.Hill => _hillMesh!,
                PropKind.Skyscraper => _skyscraperMeshes[(int)(prop.Phase * 997f) % _skyscraperMeshes.Count],
                PropKind.Hangar => _hangarMesh!,
                PropKind.Canopy => _canopyMeshes[(int)(prop.Phase * 997f) % _canopyMeshes.Count],
                PropKind.TallTree => _tallTreeMeshes[(int)(prop.Phase * 997f) % _tallTreeMeshes.Count],
                PropKind.Station => _stationMesh!,
                PropKind.StationAlarm => _stationAlarmMesh!,
                _ => _pillarMesh,
            };
            flat.Draw(mesh, prop.ModelAt(propTime));
        }

        DrawCheckpoints(flat, distance - PropsBehind, drawLimit + 60f);

        Matrix4x4 viewProjection = camera.View * camera.Projection(context.Aspect);

        DrawEnemies(flat, drawLimit);
        DrawWingmates(flat, drawLimit, viewProjection);
        DrawLaunchArrival(flat);
        DrawPickups(flat, drawLimit);
        DrawProjectiles(flat, drawLimit);
        DrawExplosions(flat);

        // Ship blinks while invulnerable, and is gone once it has blown up.
        bool visible = _ship.State != ShipState.Wrecked &&
                       (!_ship.IsInvulnerable || ((int)(_ship.InvulnerableTime * 15f) & 1) == 0);
        if (visible)
        {
            RailFrame frame = _rail.Evaluate(distance);
            RailFrame shipFrame = frame with { Position = frame.ToWorld(_ship.Offset) };
            Matrix4x4 model = Matrix4x4.CreateFromYawPitchRoll(_ship.Yaw, _ship.Pitch, _ship.Roll) * shipFrame.ToMatrix();
            flat.Draw(_shipMesh, model);
        }

        DrawChargeBall(flat);
        _weather.Draw(flat, camera.Position);

        // Reticles are projected with this redraw's camera so they line up with the 20 Hz picture.
        (Vector3 near, Vector3 far) = _combat.ReticlePoints(_ship);
        bool nearOk = ReticleScreen.TryProject(RailSpace.ToWorld(_rail, near), viewProjection, out Vector2 nearScreen);
        bool farOk = ReticleScreen.TryProject(RailSpace.ToWorld(_rail, far), viewProjection, out Vector2 farScreen);
        _reticles = new ReticleScreen(nearScreen, farScreen, nearOk && farOk);
    }

    /// <inheritdoc />
    public void RenderHud(HudRenderer hud)
    {
        float goal = MathF.Max(1f, _level.Goal);
        (float?, float?) rings = (_progress.Midway / goal, _progress.PreBoss / goal);
        // Lightning, smart bombs and a boss reshaping the world wash the screen white for a moment.
        float flash = MathF.Max(MathF.Max(_weather.Flash * 0.45f, _bombFlash * 0.8f), _environmentFlash);
        if (flash > 0.01f)
        {
            hud.Rect(0, 0, HudRenderer.CanvasWidth, HudRenderer.CanvasHeight, new Vector4(0.92f, 0.95f, 1f, flash));
        }

        FlightHud.Draw(hud, _ship, MathF.Min(1f, _ship.RailDistance / goal), _hitFlash, _time, _alarm.Level, rings, _run.Lives, _run.Bombs,
            shieldWarningY: _boss is { ShowsHealthBar: true } ? 60f : 18f); // below the boss bar, its objective and the tail warning
        DrawBanner(hud);
        DrawBossBar(hud);
        if (_combat is not null && _ship.IsFlying)
        {
            CombatHud.Draw(hud, _reticles, _combat, _ship, _time, _boss is { ShowsHealthBar: true } ? 50f : 28f); // under the boss bar and its objective
        }

        if (_squad is not null)
        {
            CommsHud.Draw(hud, _squad, _crewMarkers, _time);
        }

        _wipe.Draw(hud);
        DrawTitleCard(hud);

        // Out of the hangar: the launch flash fades off the screen.
        if (_arrivalTime is >= 0f and < ArrivalFlashSeconds)
        {
            float fade = 1f - (_arrivalTime / ArrivalFlashSeconds);
            hud.Rect(0, 0, HudRenderer.CanvasWidth, HudRenderer.CanvasHeight, new Vector4(1f, 1f, 1f, fade * fade));
        }
    }

    /// <summary>
    /// Straight after the hangar scramble: the wingmates who launched first streak away ahead of the player on their
    /// burners, spreading and climbing out of view before the roll call.
    /// </summary>
    private void DrawLaunchArrival(FlatRenderer flat)
    {
        if (_arrivalTime is < 0f or >= ArrivalSeconds || _squad is null)
        {
            return;
        }

        float t = _arrivalTime;
        int slot = 0;
        foreach (Wingmate wingmate in _squad.Wingmates)
        {
            if (wingmate.IsOut || slot >= _arrivalSlots.Length)
            {
                continue;
            }

            Vector3 s = _arrivalSlots[slot++];
            float ahead = s.Z + (22f * t) + (26f * t * t);
            var offset = new Vector2(_ship.Offset.X + (s.X * (1f + (0.8f * t))), _ship.Offset.Y + s.Y + (3.5f * t * t));
            float at = _ship.RailDistance + ahead;
            RailFrame frame = _rail.Evaluate(MathF.Min(at, _rail.Length));
            Vector3 world = frame.ToWorld(offset);
            Matrix4x4 model = Matrix4x4.CreateRotationX(0.12f + (0.08f * t)) * RailSpace.Orient(world, frame.Forward, frame.Up);
            flat.Draw(_wingmateMeshes[wingmate.Member].Normal, model);
        }
    }

    /// <summary>The boss's name over a health bar across the top of the screen, while the fight is on.</summary>
    private void DrawBossBar(HudRenderer hud)
    {
        if (_boss is not { ShowsHealthBar: true } boss)
        {
            return;
        }

        const float width = 260f, height = 7f, top = 26f;
        float x = (HudRenderer.CanvasWidth - width) / 2f;
        float fill = boss.HealthFraction;
        bool exposed = boss.IsVulnerableNow;
        var shadow = new Vector4(0f, 0f, 0f, 0.7f);
        var bar = exposed && ((int)(_time * 6f) & 1) == 0 ? new Vector4(1f, 0.65f, 0.2f, 1f) : new Vector4(0.95f, 0.2f, 0.2f, 1f);

        PixelFont.Draw(hud, (HudRenderer.CanvasWidth - PixelFont.Measure(boss.Name)) / 2f, top - 11f, boss.Name, new Vector4(1f, 0.85f, 0.4f, 1f), 1, shadow);
        hud.Rect(x - 1f, top - 1f, width + 2f, height + 2f, new Vector4(0f, 0f, 0f, 0.6f));
        hud.Rect(x, top, width * fill, height, bar);
        hud.Frame(x - 2f, top - 2f, width + 4f, height + 4f, 1f, new Vector4(1f, 0.85f, 0.4f, 0.9f));

        // The boss's objective (a countdown, parts left) under the bar.
        if (boss.Objective is { Length: > 0 } objective)
        {
            PixelFont.Draw(hud, (HudRenderer.CanvasWidth - PixelFont.Measure(objective)) / 2f, top + height + 4f, objective,
                new Vector4(0.85f, 0.95f, 1f, 1f), 1, shadow);
        }
    }

    /// <summary>The level name over the black at the start, staying a moment as the shutters open.</summary>
    private void DrawTitleCard(HudRenderer hud)
    {
        if (_openingTime >= TitleSeconds)
        {
            return;
        }

        float fade = Math.Clamp((TitleSeconds - _openingTime) / 0.5f, 0f, 1f);
        var title = new Vector4(1f, 0.85f, 0.3f, fade);
        var subtitle = new Vector4(0.85f, 0.9f, 1f, fade);
        var shadow = new Vector4(0f, 0f, 0f, 0.6f * fade);

        string name = _level.Level.Name.ToUpperInvariant();
        string strap = $"{Roster.Profile(_squadSetup.Lead).Name.ToUpperInvariant()} SQUADRON - ALL WINGS";
        float y = (HudRenderer.CanvasHeight / 2f) - 14f;
        PixelFont.Draw(hud, (HudRenderer.CanvasWidth - PixelFont.Measure(name, 3)) / 2f, y, name, title, 3, shadow);
        PixelFont.Draw(hud, (HudRenderer.CanvasWidth - PixelFont.Measure(strap)) / 2f, y + 22f, strap, subtitle, 1, shadow);
    }

    // ---- Drawing combat -----------------------------------------------------------------------

    private void DrawEnemies(FlatRenderer flat, float drawLimit)
    {
        foreach (Enemy enemy in _combat!.Enemies)
        {
            if (!enemy.IsActive || !enemy.IsVisible || enemy.Position.Z > drawLimit)
            {
                continue;
            }

            (Mesh[] normal, Mesh[] flash) = _enemyMeshes[enemy.MeshKind];
            int meshFrame = Math.Clamp(enemy.Frame, 0, normal.Length - 1);
            bool flashing = enemy.HitFlash > 0f && ((int)(_time * 30f) & 1) == 0;

            // Turn to face back down the rail toward the player (or along the flight path, for fighters
            // seen from behind; big ships fly with the rail), then apply the enemy's own attitude.
            RailFrame frame = _rail.Evaluate(enemy.Position.Z);
            Vector3 world = frame.ToWorld(new Vector2(enemy.Position.X, enemy.Position.Y));
            Vector3 forward = enemy.AlignsWithRail ? frame.Forward
                : enemy.FacesTravel && enemy.Heading.LengthSquared() > 1e-4f ? RailSpace.DirectionToWorld(frame, enemy.Heading)
                : -frame.Forward;
            Matrix4x4 facing = RailSpace.Orient(world, forward, frame.Up);
            Matrix4x4 model = Matrix4x4.CreateScale(enemy.VisualScale) *
                              Matrix4x4.CreateFromYawPitchRoll(enemy.Yaw, enemy.Pitch, enemy.Roll) * facing;

            flat.Draw(flashing ? flash[meshFrame] : normal[meshFrame], model);
        }
    }

    /// <summary>Wingmates on screen, pointing along their flight path; also records where their name tags go.</summary>
    private void DrawWingmates(FlatRenderer flat, float drawLimit, Matrix4x4 viewProjection)
    {
        _crewMarkers.Clear();

        foreach (Wingmate wingmate in _squad!.Wingmates)
        {
            if (!wingmate.IsOnScreen || wingmate.Position.Z > drawLimit)
            {
                continue;
            }

            RailFrame frame = _rail.Evaluate(wingmate.Position.Z);
            Vector3 world = frame.ToWorld(new Vector2(wingmate.Position.X, wingmate.Position.Y));
            Vector3 forward = RailSpace.DirectionToWorld(frame, wingmate.Velocity);
            Matrix4x4 model = Matrix4x4.CreateRotationZ(wingmate.Roll) * RailSpace.Orient(world, forward, frame.Up);

            (Mesh normal, Mesh flash) = _wingmateMeshes[wingmate.Member];
            bool flashing = wingmate.HitFlash > 0f && ((int)(_time * 30f) & 1) == 0;
            flat.Draw(flashing ? flash : normal, model);

            if (!wingmate.IsFalling && ReticleScreen.TryProject(world, viewProjection, out Vector2 screen))
            {
                _crewMarkers.Add(new CrewMarker(wingmate.Member, screen));
            }
        }
    }

    private void DrawProjectiles(FlatRenderer flat, float drawLimit)
    {
        foreach (ref readonly Projectile shot in _combat!.Projectiles.Active)
        {
            if (shot.Position.Z > drawLimit)
            {
                continue;
            }

            RailFrame frame = _rail.Evaluate(shot.Position.Z);
            Vector3 world = frame.ToWorld(new Vector2(shot.Position.X, shot.Position.Y));

            switch (shot.Kind)
            {
                case ProjectileKind.Laser:
                case ProjectileKind.PlasmaLaser:
                case ProjectileKind.Deflected:
                case ProjectileKind.AllyLaser:
                {
                    // Stretched along the direction of travel.
                    Vector3 direction = RailSpace.DirectionToWorld(frame, shot.Velocity);
                    (Mesh mesh, Vector3 scale) = shot.Kind switch
                    {
                        ProjectileKind.PlasmaLaser => (_plasmaLaserMesh!, new Vector3(0.25f, 0.25f, 3.2f)),
                        ProjectileKind.Deflected => (_deflectedMesh!, new Vector3(0.35f, 0.35f, 1.6f)),
                        ProjectileKind.AllyLaser => (_allyLaserMesh!, new Vector3(0.14f, 0.14f, 2.6f)),
                        _ => (_laserMesh!, new Vector3(0.14f, 0.14f, 2.6f)),
                    };
                    flat.Draw(mesh, Matrix4x4.CreateScale(scale) * RailSpace.Orient(world, direction, frame.Up));
                    break;
                }

                case ProjectileKind.ChargeShot:
                {
                    float size = 1.2f + (0.2f * MathF.Sin(shot.Age * 40f));
                    flat.Draw(_chargeMesh!, Matrix4x4.CreateScale(size) * Spin(shot.Age * 8f) * Matrix4x4.CreateTranslation(world));
                    break;
                }

                case ProjectileKind.EnemyPlasma:
                {
                    // Plasma: a fat green ball, throbbing as it comes.
                    float size = (shot.Radius * 1.1f) + (0.3f * MathF.Sin(shot.Age * 18f));
                    flat.Draw(_plasmaMesh!, Matrix4x4.CreateScale(size) * Spin(shot.Age * 4f) * Matrix4x4.CreateTranslation(world));
                    break;
                }

                case ProjectileKind.EnemyLava:
                {
                    // Lava: a molten glob stretched along its arc, wobbling.
                    Vector3 direction = RailSpace.DirectionToWorld(frame, shot.Velocity);
                    float size = shot.Radius * (1f + (0.15f * MathF.Sin(shot.Age * 22f)));
                    flat.Draw(_lavaMesh!, Matrix4x4.CreateScale(size, size, size * 1.7f) * RailSpace.Orient(world, direction, frame.Up));
                    break;
                }

                default:
                {
                    // Enemy bolts: big, spinning, pulsing - impossible to miss.
                    float size = 0.85f + (0.15f * MathF.Sin(shot.Age * 25f));
                    flat.Draw(_enemyBoltMesh!, Matrix4x4.CreateScale(size) * Spin(shot.Age * 6f) * Matrix4x4.CreateTranslation(world));
                    break;
                }
            }
        }
    }

    private void DrawExplosions(FlatRenderer flat)
    {
        ExplosionField explosions = _combat!.Explosions;

        foreach (Shard shard in explosions.Shards)
        {
            Vector3 world = RailSpace.ToWorld(_rail, shard.Position);
            Matrix4x4 model = Matrix4x4.CreateScale(shard.Scale) *
                              Matrix4x4.CreateFromAxisAngle(shard.Axis, shard.Angle) *
                              Matrix4x4.CreateTranslation(world);
            flat.Draw(shard.Hot ? _hotShardMesh! : _debrisShardMesh!, model);
        }

        foreach (Flash flash in explosions.Flashes)
        {
            Vector3 world = RailSpace.ToWorld(_rail, flash.Position);
            flat.Draw(_fireballMesh!, Matrix4x4.CreateScale(flash.Radius) * Spin(flash.Age * 5f) * Matrix4x4.CreateTranslation(world));
        }
    }

    private void DrawPickups(FlatRenderer flat, float drawLimit)
    {
        foreach (Pickup pickup in _combat!.Pickups)
        {
            if (pickup.Position.Z > drawLimit)
            {
                continue;
            }

            RailFrame frame = _rail.Evaluate(pickup.Position.Z);
            Vector3 bob = new(0f, MathF.Sin(pickup.Age * 3f) * 0.3f, 0f);
            Vector3 world = frame.ToWorld(new Vector2(pickup.Position.X + bob.X, pickup.Position.Y + bob.Y));
            Matrix4x4 facing = RailSpace.Orient(world, -frame.Forward, frame.Up);
            Matrix4x4 spin = Matrix4x4.CreateRotationY(pickup.Age * 2.5f);

            switch (pickup.Kind)
            {
                case PickupKind.SmallShield:
                    flat.Draw(_smallRingMesh!, spin * facing);
                    break;
                case PickupKind.LargeShield:
                    flat.Draw(_largeRingMesh!, spin * facing);
                    break;
                case PickupKind.Bomb:
                    // A smart bomb: a fat red gem, blinking.
                    float pulse = ((int)(pickup.Age * 6f) & 1) == 0 ? 1.25f : 1.05f;
                    flat.Draw(_bombPickupMesh!, Matrix4x4.CreateScale(pulse) * spin * facing);
                    break;
                default:
                    flat.Draw(_upgradeMesh!, Matrix4x4.CreateScale(0.9f, 1.4f, 0.9f) * spin * facing);
                    break;
            }
        }
    }

    /// <summary>A glowing ball in front of the nose while the charge builds.</summary>
    private void DrawChargeBall(FlatRenderer flat)
    {
        PlayerGun gun = _combat!.Gun;
        if (!gun.IsCharging || (gun.IsCharged && ((int)(_time * 20f) & 1) == 1))
        {
            return;
        }

        Vector3 point = RailSpace.Of(_ship) + (_combat.AimDirection(_ship) * 3f);
        float size = 0.25f + (0.75f * gun.Charge);
        flat.Draw(_chargeMesh!, Matrix4x4.CreateScale(size) * Spin(_time * 10f) * Matrix4x4.CreateTranslation(RailSpace.ToWorld(_rail, point)));
    }

    private static Matrix4x4 Spin(float angle) => Matrix4x4.CreateFromYawPitchRoll(angle, angle * 0.7f, angle * 0.3f);

    /// <summary>
    /// The point lights for a dark level: the ship's headlight glow, every shot, lava blob and fireball, the lights
    /// enemies carry (their own, or a dim one so nothing is a black hole), and the lightning or bomb flash. Only the
    /// <see cref="FlatRenderer.MaxPointLights"/> nearest the camera are kept.
    /// </summary>
    private void GatherLights(Vector3 camera, float drawLimit)
    {
        _lightCandidates.Clear();
        void Add(Vector3 railPoint, Vector3 colour, float radius)
        {
            Vector3 world = RailSpace.ToWorld(_rail, railPoint);
            _lightCandidates.Add((Vector3.DistanceSquared(world, camera), new PointLight(world, colour, radius)));
        }

        if (_ship.State != ShipState.Wrecked)
        {
            Add(RailSpace.Of(_ship) + new Vector3(0f, 0.5f, 6f), new Vector3(0.75f, 0.85f, 1f), 26f);
        }

        foreach (ref readonly Projectile shot in _combat!.Projectiles.Active)
        {
            if (shot.Position.Z > drawLimit)
            {
                continue;
            }

            (Vector3 colour, float radius) = shot.Kind switch
            {
                ProjectileKind.Laser => (new Vector3(0.4f, 1f, 0.4f), 9f),
                ProjectileKind.PlasmaLaser => (new Vector3(0.4f, 0.6f, 1f), 11f),
                ProjectileKind.AllyLaser => (new Vector3(1f, 0.65f, 0.25f), 8f),
                ProjectileKind.ChargeShot => (new Vector3(1f, 0.9f, 0.4f), 16f),
                ProjectileKind.Deflected => (new Vector3(0.4f, 1f, 1f), 9f),
                ProjectileKind.EnemyPlasma => (new Vector3(0.4f, 1f, 0.55f), 12f),
                ProjectileKind.EnemyLava => (new Vector3(1f, 0.5f, 0.1f), 14f),
                _ => (new Vector3(1f, 0.3f, 0.55f), 9f),
            };
            Add(shot.Position, colour, radius);
        }

        foreach (Flash flash in _combat.Explosions.Flashes)
        {
            Add(flash.Position, new Vector3(1f, 0.7f, 0.3f), 10f + (flash.Radius * 6f));
        }

        foreach (Enemy enemy in _combat.Enemies)
        {
            if (!enemy.IsActive || enemy.Position.Z > drawLimit || enemy.Position.Z < _ship.RailDistance - 20f)
            {
                continue;
            }

            if (enemy.Light is { } light)
            {
                Add(enemy.Position + enemy.LightOffset, new Vector3(light.X, light.Y, light.Z), light.W);
            }
            else if (enemy.IsVisible && enemy.Parent is null && !EnemyKinds.IsObstacle(enemy.Kind))
            {
                // Running lights: enough to see the shape coming.
                Add(enemy.Position, new Vector3(1f, 0.55f, 0.45f), 7f + (enemy.Radius * 2f));
            }
        }

        _lightCandidates.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        _lights.Clear();
        for (int i = 0; i < _lightCandidates.Count && _lights.Count < FlatRenderer.MaxPointLights; i++)
        {
            _lights.Add(_lightCandidates[i].Light);
        }
    }

    // ---- Simulation helpers -------------------------------------------------------------------

    private void HandleDebugKeys(InputState input, CombatWorld combat, Squadron squad)
    {
        if (input.ConsumePress(Key.F10))
        {
            bool started = squad.Trigger(_debugEvent, _ship, combat);
            Console.WriteLine(started ? $"Crew event: {_debugEvent}" : $"Crew event {_debugEvent}: nobody available (or nothing to shoot)");
            _debugEvent = _debugEvent switch
            {
                CrewEventKind.Chase => CrewEventKind.Rescue,
                CrewEventKind.Rescue => CrewEventKind.Assist,
                _ => CrewEventKind.Chase,
            };
        }

        if (input.ConsumePress(Key.End) && Outcome == LevelOutcome.Playing)
        {
            _debugClear = true; // clear the level now, as if the goal had been reached
        }

        if (input.ConsumePress(Key.F11))
        {
            _crashRequested = true; // applied after the ship's update, so this step's events include it
        }

        if (input.ConsumePress(Key.F7))
        {
            _ship.GodMode = !_ship.GodMode;
            Console.WriteLine($"God mode {(_ship.GodMode ? "on" : "off")}");
        }

        if (input.ConsumePress(Key.F8))
        {
            _ship.LaserTier = _ship.LaserTier == LaserTier.Plasma ? LaserTier.Single : _ship.LaserTier.Upgraded();
            Console.WriteLine($"Laser tier: {_ship.LaserTier}");
        }

        if (input.ConsumePress(Key.F9))
        {
            combat.SpawningEnabled = !combat.SpawningEnabled;
            Console.WriteLine($"Enemy spawns {(combat.SpawningEnabled ? "on" : "off")}");
        }

        if (input.ConsumePress(Key.Insert))
        {
            // Knock a chunk off everything that can be hurt right now (a boss's open parts most of all).
            foreach (Enemy enemy in combat.Enemies.ToList())
            {
                if (enemy.IsHittable && enemy.StopsShots && !enemy.IsShielded)
                {
                    enemy.TakeDamage(12);
                }
            }
        }

        if (input.ConsumePress(Key.F12) && _sounds is not null)
        {
            _sounds.MusicMuted = !_sounds.MusicMuted;
            Console.WriteLine($"Music {(_sounds.MusicMuted ? "off" : "on")}");
        }

        if (input.ConsumePress(Key.Backspace))
        {
            Restart();
        }
    }

    /// <summary>
    /// Cinematic transitions: the level opens from black behind letterbox bars; a crash brings the bars in,
    /// and the shutters close just before the respawn and open on it.
    /// </summary>
    private void UpdateTransitions(float deltaSeconds, ShipEvents events)
    {
        float before = _openingTime;
        _openingTime += deltaSeconds;

        if (before < OpeningBlackSeconds && _openingTime >= OpeningBlackSeconds)
        {
            _wipe.Reveal(OpeningRevealSeconds);
        }

        if (before < OpeningLetterboxSeconds && _openingTime >= OpeningLetterboxSeconds && _ship.IsFlying)
        {
            _wipe.ShowLetterbox(false);
        }

        if (events.HasFlag(ShipEvents.Crashed))
        {
            _wipe.ShowLetterbox(true);
        }

        bool respawnDue = _ship.State == ShipState.Wrecked && !_ship.HoldRespawn &&
                          _ship.CrashTime >= _ship.Tuning.RespawnDelay - RespawnCoverSeconds - 0.1f;
        if (respawnDue && !_wipe.IsClosing)
        {
            _wipe.Cover(RespawnCoverSeconds);
        }

        if (events.HasFlag(ShipEvents.Respawned))
        {
            _wipe.Reveal(RespawnRevealSeconds);
            _wipe.ShowLetterbox(false);
            _chase.Snap(_rail, _ship);
        }

        _wipe.Update(deltaSeconds);
    }

    /// <summary>Start of a run: black screen and title card, music from the top, alarms quiet.</summary>
    private void BeginLevel()
    {
        _openingTime = 0f;
        _wipe.SetCovered();
        _wipe.SnapLetterbox(true);
        _alarm.Reset();
        _hitFlash = 0f;
        _sounds?.StartMusic(_level.Level.Environment.Music);

        // Render the boss theme now, so switching to it mid-level doesn't stall a frame.
        if (_boss is not null)
        {
            _sounds?.PreloadTrack(string.IsNullOrWhiteSpace(_level.Level.BossMusic) ? MusicTracks.BossThemeFor(_boss.BossId) : _level.Level.BossMusic);
        }
    }

    /// <summary>
    /// The crash sequence's sound and debris: a bang as the shield goes, a fire trail as the ship tumbles,
    /// sparks and a thud on each bounce, then a big explosion. Wingmates shot out of the fight trail fire too.
    /// </summary>
    private void ShowCrashEffects(float deltaSeconds, ShipEvents events, CombatWorld combat)
    {
        Vector3 ship = RailSpace.Of(_ship);
        var drift = new Vector3(0f, 0f, _ship.Speed * 0.8f);
        SoundQueue sounds = combat.Sounds;

        if (events.HasFlag(ShipEvents.Crashed))
        {
            sounds.Play(Sfx.Crash);
            combat.Explosions.Explode(ship, drift, 1f);
            _hitFlash = 1f;
            _chase.Shake(1f);
        }

        if (events.HasFlag(ShipEvents.Bounced))
        {
            sounds.Play(Sfx.Bump, 1f, 0.8f);
            sounds.Play(Sfx.ExplosionSmall, 0.6f, 1.2f);
            combat.Explosions.Spark(ship, drift, 1.8f);
            _chase.Shake(0.7f);
        }

        if (events.HasFlag(ShipEvents.Exploded))
        {
            sounds.Play(Sfx.ExplosionLarge);
            sounds.Play(Sfx.Crash, 0.8f, 0.7f);
            combat.Explosions.Explode(ship, new Vector3(0f, 0f, _ship.Speed), 4f);
            _chase.Shake(1f);
        }

        // Fire trails.
        _trailTimer -= deltaSeconds;
        if (_trailTimer > 0f)
        {
            return;
        }

        _trailTimer = TrailInterval;
        if (_ship.State == ShipState.Crashing)
        {
            combat.Explosions.Spark(ship, drift, 0.7f);
        }

        foreach (Wingmate wingmate in _squad!.Wingmates)
        {
            if (wingmate.IsOnScreen && wingmate.IsFalling)
            {
                combat.Explosions.Spark(wingmate.Position, wingmate.Velocity * 0.8f, 0.6f);
            }
        }
    }

    /// <summary>One-shot sounds for flight events: boost, brake, barrel roll, boost recharged.</summary>
    private void PlayFlightSounds(SoundQueue sounds, BoostMode boostBefore, bool rollingBefore, bool rechargingBefore)
    {
        if (_ship.BoostMode != boostBefore)
        {
            if (_ship.BoostMode == BoostMode.Boost)
            {
                sounds.Play(Sfx.Boost);
            }
            else if (_ship.BoostMode == BoostMode.Brake)
            {
                sounds.Play(Sfx.Brake);
            }
        }

        if (_ship.IsDeflecting && !rollingBefore)
        {
            sounds.Play(Sfx.BarrelRoll);
        }

        if (rechargingBefore && !_ship.Boost.IsRecharging)
        {
            sounds.Play(Sfx.BoostReady);
        }

    }

    /// <summary>Debug restart (Backspace): back to where this session started, wingmates as they came in.</summary>
    private void Restart()
    {
        _ship.ResetToStart();
        _ship.HoldRespawn = false;
        _crashesCounted = _ship.Crashes;
        _checkpointHealth = RunWingmateHealth();
        _progress.ResetTo(_options.StartDistance);
        Outcome = LevelOutcome.Playing;
        _outro = null;
        _boss?.Restart();
        _pilotDirector?.Reset();
        _ship.GodMode = false;
        _ship.IsUntouchable = false;
        if (_bossMusicOn)
        {
            _bossMusicOn = false;
            _sounds?.SwitchMusic(_level.Level.Environment.Music, 0.8f);
        }

        if (_squad is not null)
        {
            _squad.EventsEnabled = true;
            foreach (Wingmate wingmate in _squad.Wingmates)
            {
                wingmate.IsInvulnerable = false;
            }
        }

        if (_combat is not null)
        {
            _combat.SpawningEnabled = true;
        }

        StartAt(_options.StartDistance);
        BeginLevel();
    }

    // ---- Level flow ---------------------------------------------------------------------------------

    /// <summary>Leaves the level (Esc in a play-test).</summary>
    public void RequestExit()
    {
        if (Outcome == LevelOutcome.Playing)
        {
            Outcome = LevelOutcome.Exit;
        }
    }

    /// <summary>Wingmate health as the run brought them in.</summary>
    private Dictionary<PilotId, int> RunWingmateHealth() =>
        _run.WingmateHealth.ToDictionary(p => new PilotId(p.Key), p => p.Value);

    /// <summary>Puts the ship, spawns and crew cues at <paramref name="distance"/>, with wingmates as at the checkpoint.</summary>
    private void StartAt(float distance)
    {
        _ship.PlaceAt(distance);
        _combat?.Reset(distance, keepHits: true);
        _squad?.Reset(distance, _checkpointHealth);
        _chase.Snap(_rail, _ship);
    }

    /// <summary>
    /// The mission is won: the ship and every wingmate become untouchable straight away, a ship that was going down is
    /// pulled out of it (and the life it cost is given back), and anything still shooting is cleared away, so nothing
    /// can crash the squad out during the closing scenes.
    /// </summary>
    private void SecureVictory(CombatWorld combat)
    {
        _ship.GodMode = true;
        _ship.IsUntouchable = true;
        if (_ship.Recover())
        {
            if (_ship.Crashes == _crashesCounted)
            {
                _run.AddLife(); // the crash that was under way cost a life: give it back
            }

            _crashesCounted = _ship.Crashes;
            _chase.Snap(_rail, _ship);
            if (_wipe.IsClosing)
            {
                _wipe.Reveal(RespawnRevealSeconds);
            }
        }

        foreach (Wingmate wingmate in _squad?.Wingmates ?? [])
        {
            wingmate.IsInvulnerable = true;
        }

        combat.ClearHostiles();
    }

    /// <summary>The shield gave out: a life goes. Out of lives, the wreck stays down and the game is over.</summary>
    private void OnCrashed()
    {
        if (_run.LoseLife())
        {
            _ship.HoldRespawn = true;
        }
    }

    /// <summary>Back in at the last checkpoint: spawns and crew cues after it run again; wingmates as they were there.</summary>
    private void RespawnAtCheckpoint()
    {
        float checkpoint = _progress.CheckpointDistance;
        _progress.ResetTo(checkpoint);
        _boss?.Reset(); // the fight starts afresh when they reach the goal again
        _pilotDirector?.Reset();
        StartAt(checkpoint);
        _banner = null;
        if (_bossMusicOn)
        {
            // Back to the level's own track until the boss comes in again.
            _bossMusicOn = false;
            _sounds?.SwitchMusic(_level.Level.Environment.Music, 0.8f);
        }
    }

    /// <summary>Rings, the goal, and the delay before a game over.</summary>
    private void UpdateProgress(float deltaSeconds, CombatWorld combat)
    {
        _bannerTime += deltaSeconds;
        UpdateSiren(deltaSeconds, combat.Sounds);

        if (Outcome != LevelOutcome.Playing)
        {
            _outcomeTimer += deltaSeconds;
            return;
        }

        if (_ship.State == ShipState.Wrecked && _ship.HoldRespawn && _ship.CrashTime >= GameOverDelay)
        {
            Outcome = LevelOutcome.GameOver;
            return;
        }

        if (!_ship.IsFlying || _outro is not null)
        {
            return;
        }

        ProgressEvents events = _progress.Update(_ship.RailDistance);

        if (events.HasFlag(ProgressEvents.MidwayPassed) || events.HasFlag(ProgressEvents.PreBossPassed))
        {
            // Checkpoint: remember the wingmates as they are now, top up the shield, chime.
            _checkpointHealth = _squad!.Wingmates.ToDictionary(w => w.Member, w => w.Health);
            _ship.RestoreShield(combat.Tuning.SmallShieldAmount);
            combat.Sounds.Play(Sfx.RingPass);
            combat.Sounds.Play(Sfx.VoiceCheckpoint);
            ShowBanner("CHECKPOINT");
        }

        if (_debugClear)
        {
            // Debug: skip straight to the victory, boss or no boss.
            _debugClear = false;
            combat.ClearHostiles();
            StartOutro(combat, "MISSION COMPLETE");
            return;
        }

        if (!events.HasFlag(ProgressEvents.GoalReached))
        {
            return;
        }

        if (_boss is { Phase: BossPhase.Waiting } boss)
        {
            // The end of the level is where the boss comes in; the rail runs on for as long as the fight takes.
            boss.Start(combat, _ship);
            combat.Sounds.Play(Sfx.VoiceBossApproaching);
            ShowBanner("WARNING  " + boss.Name);
            _sirensLeft = 3;
            _sirenTimer = 0f;

            // The boss's own theme (or the level's override) kicks in.
            string? theme = string.IsNullOrWhiteSpace(_level.Level.BossMusic) ? MusicTracks.BossThemeFor(boss.BossId) : _level.Level.BossMusic;
            if (theme is not null)
            {
                _sounds?.SwitchMusic(theme, 0.4f);
                _bossMusicOn = true;
            }
        }
        else if (_boss is null)
        {
            StartOutro(combat, "MISSION COMPLETE");
        }
    }

    /// <summary>The boss fight, once it's on: banners as it goes, and the outro once the boss is gone.</summary>
    private void UpdateBoss(float deltaSeconds, CombatWorld combat)
    {
        if (_boss is null || _outro is not null || Outcome != LevelOutcome.Playing)
        {
            return;
        }

        BossEvents events = _boss.Update(deltaSeconds, combat, _ship, _squad);
        foreach (BossCallout callout in _boss.Callouts)
        {
            ShowBanner(callout.Text);
            if (callout.Sirens > 0)
            {
                _sirensLeft = callout.Sirens;
                _sirenTimer = 0f;
            }
        }

        // The boss's pilot, if it has one, on the radio.
        if (_pilotDirector is not null && _squad is not null)
        {
            bool defeated = _boss.Phase is BossPhase.Defeated or BossPhase.Done;
            _pilotDirector.Update(deltaSeconds, _squad.Comms, _boss.Phase == BossPhase.Fighting, defeated, _boss.HealthFraction,
                _playerHitThisStep && _ship.IsFlying, _boss.Callouts.Count > 0);
        }

        if (events.HasFlag(BossEvents.Defeated))
        {
            ShowBanner(_boss.Name + " DESTROYED");
            _chase.Shake(1f);
            SecureVictory(combat); // won: from here on nothing can hurt the squad
        }

        if (events.HasFlag(BossEvents.Finished))
        {
            _chase.Shake(1f);
            StartOutro(combat, "MISSION COMPLETE");
        }
    }

    /// <summary>
    /// The fog where the player is (the level's zones, and the boss's own fog eased in and out), and a boss that
    /// reshapes the world: its new environment is picked up here and built at the next redraw.
    /// </summary>
    private void UpdateFogAndWorld(float deltaSeconds)
    {
        _environmentFlash = MathF.Max(0f, _environmentFlash - (deltaSeconds * 1.5f));
        BossEnemy? boss = _boss is { Phase: BossPhase.Fighting } fight ? fight.Boss : null;
        _environmentFlash = MathF.Max(_environmentFlash, boss?.ScreenFlash ?? 0f);
        float target = boss?.FogOverrideWeight ?? 0f;
        _bossFogWeight += (target - _bossFogWeight) * (1f - MathF.Exp(-1.5f * deltaSeconds));
        _fogState = _fog.At(_ship.RailDistance, boss?.FogOverride, _bossFogWeight);

        int version = boss?.EnvironmentVersion ?? 0;
        if (boss?.EnvironmentOverride is { } world && version != _environmentVersion)
        {
            _environmentVersion = version;
            _pendingEnvironment = world;
            _environmentFlash = 1f;
            _chase.Shake(0.8f);
        }
        else if (boss is null && _environmentVersion != 0 && _boss is { Phase: BossPhase.Waiting })
        {
            // Respawned before the boss: the level's own world comes back.
            _environmentVersion = 0;
            _pendingEnvironment = _level.Level.Environment;
        }
    }

    /// <summary>Builds the environment a boss asked for (needs GL, so it's done at a redraw).</summary>
    private void ApplyPendingEnvironment()
    {
        if (_pendingEnvironment is not { } world || _gl is null)
        {
            return;
        }

        _pendingEnvironment = null;
        _liveEnvironment = world;
        _environment.Rebuild(world, _ship.RailDistance);
        _weather.Dispose();
        _weather = new WeatherRenderer(world.Weather);
        _weather.Load(_gl);
        _fog = new FogField(world);
    }

    /// <summary>
    /// The level is won: record the result, then the squad forms up, reports and blasts off (the scene finishes when
    /// they're gone).
    /// </summary>
    private void StartOutro(CombatWorld combat, string banner)
    {
        if (_outro is not null || _squad is null)
        {
            return;
        }

        combat.Sounds.Play(Sfx.RingPass, 1f, 0.75f);
        combat.SpawningEnabled = false;
        _wipe.ShowLetterbox(true);
        ShowBanner(banner);
        SecureVictory(combat);
        Result = BuildResult(combat);
        _outro = new VictoryOutro(_squad, _ship);
    }

    private void UpdateSiren(float deltaSeconds, SoundQueue sounds)
    {
        if (_sirensLeft <= 0)
        {
            return;
        }

        _sirenTimer -= deltaSeconds;
        if (_sirenTimer <= 0f)
        {
            sounds.Play(Sfx.BossWarning);
            _sirensLeft--;
            _sirenTimer = 1f;
        }
    }

    private void ShowBanner(string text)
    {
        _banner = text;
        _bannerTime = 0f;
    }

    private LevelResult BuildResult(CombatWorld combat) => new()
    {
        LevelId = _level.Level.Id,
        LevelName = _level.Level.Name,
        Hits = combat.Hits,
        LaserTier = _ship.LaserTier,
        Lives = _run.Lives,
        ShotsFired = combat.ShotsFired,
        ShotsHit = combat.ShotsHit,
        Wingmates =
        [
            .. _squad!.Wingmates.Select(w => new WingmateResult(w.Member.ToString(), w.Health, w.Kills,
                WingmateResult.StatusFor(_run.WingmateHealth.GetValueOrDefault(w.Member.ToString(), Wingmate.MaxHealth), w.Health))),
        ],
    };

    /// <summary>Big centred banner text (checkpoint, boss zone, goal), blinking for a few seconds.</summary>
    private void DrawBanner(HudRenderer hud)
    {
        if (_banner is null || _bannerTime > BannerSeconds || ((int)(_bannerTime * 6f) & 1) == 1 && _bannerTime < 1.2f)
        {
            return;
        }

        bool warning = _banner.StartsWith("WARNING", StringComparison.Ordinal);
        var colour = warning ? new Vector4(1f, 0.3f, 0.25f, 1f) : new Vector4(1f, 0.9f, 0.4f, 1f);
        var shadow = new Vector4(0f, 0f, 0f, 0.7f);
        float x = (HudRenderer.CanvasWidth - PixelFont.Measure(_banner, 2)) / 2f;
        PixelFont.Draw(hud, x, 60f, _banner, colour, 2, shadow);
    }

    /// <summary>The checkpoint rings and the chequered goal gate, when in draw range.</summary>
    private void DrawCheckpoints(FlatRenderer flat, float from, float to)
    {
        void DrawRingAt(Mesh mesh, float at)
        {
            if (at < from || at > to)
            {
                return;
            }

            RailFrame frame = _rail.Evaluate(at);
            Vector3 centre = frame.ToWorld(new Vector2(0f, RingCentreY));
            Matrix4x4 spin = Matrix4x4.CreateRotationZ(_time * 0.6f);
            flat.Draw(mesh, spin * RailSpace.Orient(centre, frame.Forward, frame.Up));
        }

        if (_progress.Midway is { } midway)
        {
            DrawRingAt(_midwayRingMesh!, midway);
        }

        if (_progress.PreBoss is { } preBoss)
        {
            DrawRingAt(_preBossRingMesh!, preBoss);
        }
    }

    /// <summary>Ground and prop collisions: push the ship out, knock it back, take damage.</summary>
    private void ResolveCollisions(SoundQueue sounds)
    {
        FlightTuning tuning = _ship.Tuning;
        float radius = tuning.CollisionRadius;
        bool damaged = false;
        bool hitProp = false;

        RailFrame frame = _rail.Evaluate(_ship.RailDistance);

        // ---- Ground (y = 0), unless this is a space level ------------------------------
        Vector3 position = frame.ToWorld(_ship.Offset);
        if (_level.HasGround && position.Y - radius < 0f)
        {
            float penetration = radius - position.Y;
            damaged |= _ship.ApplyHit(frame.ToBox(Vector3.UnitY), penetration, tuning.GroundDamage);
        }

        // ---- Props (moving ones where they are right now) ----------------------------------
        float propTime = _combat?.Context.Time ?? 0f;
        for (int i = 0; i < MaxCollisionIterations; i++)
        {
            position = frame.ToWorld(_ship.Offset);
            if (!_props.TryCollide(position, radius, _ship.RailDistance, out CollisionHit hit, out Prop prop, propTime))
            {
                break;
            }

            Vector2 push = frame.ToBox(hit.Normal);
            float distance = hit.Penetration;

            // Hit a face square-on (normal along the rail): no useful sideways component,
            // so choose an escape direction from the kind of prop and nudge in steps.
            if (push.Length() < FaceOnThreshold)
            {
                push = FaceOnEscape(prop, position, frame, radius);
                distance = MathF.Max(distance, FaceOnPushStep);
            }

            bool hurt = _ship.ApplyHit(push, distance, tuning.ObstacleDamage);
            damaged |= hurt;
            hitProp |= hurt;
        }

        // ---- Hulls and crates (in rail space, so the push comes straight out in box terms) ------
        for (int i = 0; i < MaxCollisionIterations && _combat is not null; i++)
        {
            if (!_combat.TryCollideSolids(RailSpace.Of(_ship), radius, out CollisionHit hit))
            {
                break;
            }

            var push = new Vector2(hit.Normal.X, hit.Normal.Y);
            float distance = hit.Penetration;
            if (push.Length() < FaceOnThreshold)
            {
                // Flew into the end of it: slide off sideways, away from the middle of the screen.
                push = new Vector2(_ship.Offset.X >= 0f ? 1f : -1f, 0f);
                distance = MathF.Max(distance, FaceOnPushStep);
            }

            bool hurt = _ship.ApplyHit(Vector2.Normalize(push), distance, tuning.ObstacleDamage);
            damaged |= hurt;
            hitProp |= hurt;
        }

        if (damaged)
        {
            _hitFlash = 1f;
            _chase.Shake(hitProp ? 1f : 0.8f);

            // Buildings get a harsh crunch (with a little debris); the ground a gritty scrape.
            if (hitProp)
            {
                sounds.Play(Sfx.Impact, 1f, 0.92f + (0.16f * (_time % 1f)));
                _combat?.Explosions.Spark(RailSpace.Of(_ship), new Vector3(0f, 0f, _ship.Speed * 0.6f), 1.3f);
            }
            else
            {
                sounds.Play(Sfx.Bump);
            }
        }
    }

    /// <summary>Which way to shove the ship after flying straight into a prop's face.</summary>
    private static Vector2 FaceOnEscape(Prop prop, Vector3 shipPosition, RailFrame frame, float radius)
    {
        float lateral = Vector3.Dot(shipPosition - prop.Position, frame.Right);

        switch (prop.Kind)
        {
            case PropKind.Block:
                return Vector2.UnitY; // pop up over it

            case PropKind.Arch:
            {
                float lintelBottom = prop.Position.Y + (TerrainMeshes.ArchOpeningHeight * prop.Scale.Y);
                if (shipPosition.Y + radius >= lintelBottom)
                {
                    // Lintel: drop into the opening, or climb over if already near the top.
                    float lintelMiddle = prop.Position.Y + (0.9f * prop.Scale.Y);
                    return shipPosition.Y < lintelMiddle ? -Vector2.UnitY : Vector2.UnitY;
                }

                // Leg: back toward the opening in the middle.
                return new Vector2(lateral >= 0f ? -1f : 1f, 0f);
            }

            case PropKind.Gate:
            {
                // Frame: back toward the middle of the opening, along whichever axis is further out.
                float vertical = shipPosition.Y - prop.Position.Y;
                return MathF.Abs(lateral) / MathF.Max(prop.Scale.X, 0.1f) >= MathF.Abs(vertical) / MathF.Max(prop.Scale.Y, 0.1f)
                    ? new Vector2(lateral >= 0f ? -1f : 1f, 0f)
                    : new Vector2(0f, vertical >= 0f ? -1f : 1f);
            }

            case PropKind.CrossBar:
            {
                // A level bar: over or under it, whichever is nearer. An upright one: round the side.
                float vertical = Vector3.Dot(shipPosition - prop.Position, frame.Up);
                return prop.Scale.X >= prop.Scale.Y
                    ? new Vector2(0f, vertical >= 0f ? 1f : -1f)
                    : new Vector2(lateral >= 0f ? 1f : -1f, 0f);
            }

            case PropKind.Asteroid:
            {
                // Glance off, away from the rock's middle.
                var away = new Vector2(lateral, Vector3.Dot(shipPosition - prop.Position, frame.Up));
                return away.LengthSquared() > 1e-4f ? Vector2.Normalize(away) : Vector2.UnitY;
            }

            default:
                // Tower: away from its centre.
                return new Vector2(lateral >= 0f ? 1f : -1f, 0f);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _sounds?.Silence();
        foreach (Mesh mesh in _meshes)
        {
            mesh.Dispose();
        }

        _meshes.Clear();
        _enemyMeshes.Clear();
        _wingmateMeshes.Clear();
        _environment.Dispose();
        _weather.Dispose();
    }
}
