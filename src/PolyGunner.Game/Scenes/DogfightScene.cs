using System.Numerics;
using PolyGunner.Engine.Audio;
using PolyGunner.Engine.Input;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Crew;
using PolyGunner.Game.Data;
using PolyGunner.Game.Dogfight;
using PolyGunner.Game.Flight;
using PolyGunner.Game.Flow;
using PolyGunner.Game.Hud;
using PolyGunner.Game.Meshes;
using PolyGunner.Game.World;
using Silk.NET.Input;
using Silk.NET.OpenGL;

namespace PolyGunner.Game.Scenes;

/// <summary>
/// A dogfight level (<see cref="LevelMode.Dogfight"/>): the squad against Fang Squadron's four aces in free flight over
/// the level's environment. Built from the same <see cref="LevelFile"/> and <see cref="LevelSessionOptions"/> as a rail
/// level, and finishes the same way (<see cref="Outcome"/>, <see cref="Result"/>), so the flow treats both alike. The
/// level is cleared once every ace is down; out of lives is a game over. The rail, placements and checkpoints are
/// unused.
/// </summary>
/// <remarks>
/// Debug keys handled here: End clear the level now, Insert knock out a Fangship gun, F7 god mode, F8 cycle laser tier, F11 crash, F12 music,
/// Backspace restart the fight.
/// </remarks>
public sealed class DogfightScene : ILevelSession
{
    private const float OpeningBlackSeconds = 0.8f;
    private const float OpeningRevealSeconds = 1.1f;
    private const float OpeningLetterboxSeconds = 3.8f;
    private const float TitleSeconds = 2.6f;
    private const float RespawnCoverSeconds = 0.45f;
    private const float RespawnRevealSeconds = 0.7f;
    private const float GameOverDelay = 2.5f;
    private const float BannerSeconds = 3.2f;

    /// <summary>The victory beat lasts at least this long, and until the radio falls quiet...</summary>
    private const float VictoryMinSeconds = 3f;

    /// <summary>...but no longer than this.</summary>
    private const float VictoryMaxSeconds = 9f;

    private const float NearReticle = 25f;
    private const float FarReticle = 70f;
    private const float AiShipScale = 1.25f;
    private const float StarDistance = 380f;
    private const float DustBox = 120f;
    private const int DustCount = 90;

    private static readonly SceneLighting _lighting = new(new Vector3(-0.4f, -1f, -0.35f), 0.35f);
    private static readonly Vector4 _flashWhite = Palette.Glow(1f, 1f, 1f);

    private readonly LevelFile _level;
    private readonly LevelSessionOptions _options;
    private readonly RunState _run;
    private readonly SquadSetup _squadSetup;
    private readonly AudioPlayer? _audio;
    private readonly bool _hasGround;
    private readonly EnvironmentRenderer _environment;
    private readonly DogfightCamera _camera = new();
    private readonly ScreenWipe _wipe = new();
    private readonly ShieldAlarm _alarm = new();
    private readonly List<Mesh> _meshes = [];
    private readonly Dictionary<PilotId, (Mesh Normal, Mesh Flash)> _shipMeshes = [];
    private readonly List<DogfightMarker> _markers = [];
    private readonly List<Vector2> _turretMarks = [];
    private readonly Vector3[] _stars;
    private readonly Vector3[] _dust;

    private DogfightWorld _world;
    private DogfightComms _comms;
    private SoundBoard? _sounds;
    private Mesh? _laserMesh;
    private Mesh? _hyperMesh;
    private Mesh? _allyLaserMesh;
    private Mesh? _rivalLaserMesh;
    private Mesh? _chargeMesh;
    private Mesh? _hotShardMesh;
    private Mesh? _debrisShardMesh;
    private Mesh? _fireballMesh;
    private Mesh? _starMesh;
    private Mesh? _dustMesh;
    private Mesh? _stationMesh;
    private readonly Mesh?[] _turretMeshes = new Mesh?[3];
    private Mesh? _beamMesh;
    private Mesh? _beamBrightMesh;
    private Mesh? _hubGlowMesh;

    private (Vector2 Near, Vector2 Far)? _reticle;
    private float _time;
    private float _openingTime;
    private float _hitFlash;
    private float _outcomeTimer;
    private string? _banner;
    private float _bannerTime;
    private int _crashesCounted;
    private bool _crashRequested;
    private bool _debugClear;

    /// <summary>Creates the scene for a dogfight level. With no audio player it runs silently.</summary>
    public DogfightScene(LevelFile level, AudioPlayer? audio = null, LevelSessionOptions? options = null)
    {
        _level = level;
        _audio = audio;
        _options = options ?? new LevelSessionOptions();
        _run = _options.Run ?? new RunState(new CampaignFile());
        _squadSetup = SquadSetup.From(_run.Settings);
        _hasGround = level.Environment.Ground.Mode == GroundMode.Planet;

        // Stars and clouds stream along a rail, which a dogfight doesn't have: the scene draws its own sky of stars.
        // The fade reaches across the arena in space; over a planet it stays inside the ground patch.
        EnvironmentData environment = level.Environment with
        {
            Stars = null,
            Clouds = null,
            CullDistance = _hasGround ? 190f : MathF.Max(level.Environment.CullDistance, 650f),
        };
        var rail = new RailPath([Vector3.Zero, new Vector3(0f, 0f, -1000f)]);
        _environment = new EnvironmentRenderer(environment, rail);

        var random = new Random(level.Environment.Ground.Seed + 17);
        int starCount = level.Environment.Stars is { } stars ? Math.Clamp((int)(stars.Density * 100f * stars.Layers), 60, 600) : 0;
        _stars = [.. Enumerable.Range(0, starCount).Select(_ => RandomDirection(random))];
        _dust = level.Environment.Stars is not null && !_hasGround
            ? [.. Enumerable.Range(0, DustCount).Select(_ => new Vector3(random.NextSingle(), random.NextSingle(), random.NextSingle()) * DustBox)]
            : [];

        _world = CreateWorld();
        _comms = new DogfightComms(_squadSetup);
        BeginFight();
    }

    /// <inheritdoc />
    public Vector3 ClearColour => _environment.ClearColour;

    /// <inheritdoc />
    public LevelOutcome Outcome { get; private set; }

    /// <summary>
    /// True once the scene is ready to hand over: straight away for a game over or exit; for a clear, after the victory
    /// beat (once the last words are said, within a limit).
    /// </summary>
    public bool IsFinished => Outcome switch
    {
        LevelOutcome.Playing => false,
        LevelOutcome.Cleared => _outcomeTimer >= VictoryMinSeconds && (_comms.Channel.Current is null || _outcomeTimer >= VictoryMaxSeconds),
        _ => true,
    };

    /// <inheritdoc />
    public LevelResult? Result { get; private set; }

    /// <inheritdoc />
    public LevelFile Level => _level;

    /// <summary>The run this level belongs to.</summary>
    public RunState Run => _run;

    /// <summary>The fight (tests read it).</summary>
    public DogfightWorld World => _world;

    /// <summary>The radio.</summary>
    public DogfightComms Comms => _comms;

    /// <inheritdoc />
    public void Load(GL gl)
    {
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

        void AddShip(PilotId pilot, MeshData data) => _shipMeshes[pilot] = (Upload(data), Upload(data.Recoloured(_flashWhite)));

        // ---- Ships: the squad in their liveries, the aces in their trim -----------------------------
        AddShip(_squadSetup.Lead, ShipMeshes.ForClass(_squadSetup.ShipClass, Roster.Profile(_squadSetup.Lead).Livery));
        foreach (PilotId wingmate in _squadSetup.Wingmates)
        {
            AddShip(wingmate, ShipMeshes.ForClass(_squadSetup.ShipClass, Roster.Profile(wingmate).Livery));
        }

        foreach (PilotId ace in EnemyAces.All)
        {
            AddShip(ace, DogfightMeshes.AceFighter(ace));
        }

        // ---- The Fangship, its guns, drones and tractor beam -----------------------------------------
        if (_world.Station is not null)
        {
            AddShip(DogfightWorld.DronePilot, EnemyMeshes.FangDrone());
            _stationMesh = Upload(EnemyMeshes.FangshipStation());
            for (int i = 0; i < _turretMeshes.Length; i++)
            {
                _turretMeshes[i] = Upload(EnemyMeshes.FangshipTurret(i));
            }

            _beamMesh = Upload(EnemyMeshes.TractorBeam(false));
            _beamBrightMesh = Upload(EnemyMeshes.TractorBeam(true));
            _hubGlowMesh = Upload(EffectMeshes.Octahedron(Palette.Glow(0.4f, 1f, 0.6f), Palette.Glow(0.8f, 1f, 0.85f)));
        }

        // ---- Shots, debris, stars (full-bright) --------------------------------------------------------
        _laserMesh = Upload(EffectMeshes.Octahedron(Palette.Glow(0.4f, 1f, 0.4f), Palette.Glow(0.8f, 1f, 0.8f)));
        _hyperMesh = Upload(EffectMeshes.Octahedron(Palette.Glow(0.35f, 0.6f, 1f), Palette.Glow(0.8f, 0.9f, 1f)));
        _allyLaserMesh = Upload(EffectMeshes.Octahedron(Palette.Glow(1f, 0.65f, 0.2f), Palette.Glow(1f, 0.9f, 0.6f)));
        _rivalLaserMesh = Upload(EffectMeshes.Octahedron(Palette.Glow(1f, 0.2f, 0.4f), Palette.Glow(1f, 0.75f, 0.85f)));
        _chargeMesh = Upload(EffectMeshes.Octahedron(Palette.Glow(1f, 0.95f, 0.4f), Palette.Glow(1f, 0.6f, 0.15f)));
        _hotShardMesh = Upload(EffectMeshes.Shard(Palette.Glow(1f, 0.6f, 0.1f), Palette.Glow(1f, 0.9f, 0.3f)));
        _debrisShardMesh = Upload(EffectMeshes.Shard(Palette.Hex(0x50545C), Palette.Hex(0x2A2C30)));
        _fireballMesh = Upload(EffectMeshes.Octahedron(Palette.Glow(1f, 0.85f, 0.3f), Palette.Glow(1f, 0.5f, 0.1f)));

        Vector3 starTint = HexColour.ParseOrMagenta(_level.Environment.Stars?.Colour ?? "#FFFFFF");
        _starMesh = Upload(EffectMeshes.Octahedron(new Vector4(starTint, 0f), new Vector4(starTint * 0.7f, 0f)));
        _dustMesh = Upload(EffectMeshes.Octahedron(new Vector4(starTint * 0.8f, 0f), new Vector4(starTint * 0.5f, 0f)));

        _environment.Load(gl);
        _sounds?.StartMusic(_level.Environment.Music);
        Console.WriteLine($"{_level.Name}: dogfight, {_world.Wingmates.Count} wingmates vs {_world.Aces.Count} aces, " +
                          $"arena radius {_world.Arena.Radius:0}{(_hasGround ? " over ground" : " in space")}");
        Console.WriteLine(_audio?.IsAvailable == true ? "Audio: OpenAL ready" : "Audio: silent");
    }

    /// <inheritdoc />
    public void Update(float deltaSeconds, InputState input)
    {
        if (_options.DebugKeys)
        {
            HandleDebugKeys(input);
        }

        Step(deltaSeconds, FlightControls.From(input), input.IsHeld(GameAction.Fire));
    }

    /// <summary>
    /// Advances the fight one step from plain input: the fight, lives, transitions, the outcome, the radio, camera and
    /// sound. <see cref="Update"/> reads the devices and calls this; tests call it directly (no window needed).
    /// </summary>
    public void Step(float deltaSeconds, in FlightControls controls, bool fireHeld)
    {
        _time += deltaSeconds;
        _hitFlash = MathF.Max(0f, _hitFlash - (deltaSeconds * 4f));

        PlayerShip status = _world.Status;
        BoostMode boostBefore = status.BoostMode;
        bool rollingBefore = status.IsDeflecting;
        bool rechargingBefore = status.Boost.IsRecharging;

        _world.Update(deltaSeconds, controls, fireHeld && Outcome == LevelOutcome.Playing);
        if (_crashRequested)
        {
            _crashRequested = false;
            _world.ForceCrash(); // after the update, so this step's events include it
        }

        ReactToEvents();
        if (status.Crashes > _crashesCounted)
        {
            _crashesCounted = status.Crashes;
            if (_run.LoseLife())
            {
                status.HoldRespawn = true; // out of lives: the wreck stays down
            }
        }

        UpdateTransitions(deltaSeconds);
        UpdateOutcome(deltaSeconds);

        _comms.Update(deltaSeconds, _world, _world.Sounds);
        _camera.Update(deltaSeconds, _world.Player, status.BoostMode);
        _environment.Update(deltaSeconds, 0f, status.BoostMode);

        PlayFlightSounds(_world.Sounds, boostBefore, rollingBefore, rechargingBefore);
        _alarm.Update(deltaSeconds, status, _world.Sounds);

        if (_sounds is not null)
        {
            _sounds.Flush(_world.Sounds);
            _sounds.UpdateEngine(status);
            _sounds.UpdateMusic(deltaSeconds, status);
        }
        else
        {
            _world.Sounds.Clear();
        }
    }

    /// <inheritdoc />
    public void Render(RenderContext context)
    {
        if (_starMesh is null)
        {
            return;
        }

        FlatRenderer flat = context.Flat;
        Camera camera = _camera.Camera;
        flat.Begin(camera, context.Aspect, context.TargetSize, _lighting, context.Settings, _environment.Fade);

        _environment.DrawBackground(flat, camera.Position);
        DrawStars(flat, camera.Position);
        _environment.DrawForeground(flat, camera.Position, 0f);
        DrawDust(flat, camera.Position);

        DrawStation(flat);
        DrawFighters(flat);
        DrawShots(flat);
        DrawExplosions(flat);

        // Markers and reticles are projected with this redraw's camera so they line up with the 20 Hz picture.
        Matrix4x4 view = camera.View;
        Matrix4x4 viewProjection = view * camera.Projection(context.Aspect);
        _markers.Clear();
        foreach (Fighter fighter in _world.Fighters.Where(f => !f.IsPlayer && f.IsFlying))
        {
            _markers.Add(DogfightHud.Mark(fighter, camera.Position, view, viewProjection));
        }

        Fighter player = _world.Player;
        bool nearOk = ReticleScreen.TryProject(player.Position + (player.Forward * NearReticle), viewProjection, out Vector2 near);
        bool farOk = ReticleScreen.TryProject(player.Position + (player.Forward * FarReticle), viewProjection, out Vector2 far);
        _reticle = nearOk && farOk ? (near, far) : null;

        _turretMarks.Clear();
        if (_world.Station is { } station)
        {
            foreach (StationTurret turret in station.Turrets.Where(t => t.IsUp))
            {
                if (ReticleScreen.TryProject(turret.Position, viewProjection, out Vector2 point) &&
                    Vector3.Distance(turret.Position, camera.Position) < 420f)
                {
                    _turretMarks.Add(point);
                }
            }
        }
    }

    /// <inheritdoc />
    public void RenderHud(HudRenderer hud)
    {
        int aces = Math.Max(1, _world.Aces.Count);
        float progress = _world.Station is { } station
            ? 1f - station.HealthFraction
            : (_world.Aces.Count - _world.AcesLeft) / (float)aces;
        FlightHud.Draw(hud, _world.Status, progress, _hitFlash, _time, _alarm.Level, default, _run.Lives,
            shieldWarningY: _world.Station is not null ? 40f : 18f); // below the Fangship's gun bar
        DrawBanner(hud);
        DogfightHud.Draw(hud, _world, _markers, _reticle, _time);
        DrawStationHud(hud);
        CommsHud.DrawWindow(hud, _comms.Channel, _time);

        _wipe.Draw(hud);
        DrawTitleCard(hud);
    }

    /// <inheritdoc />
    public void RequestExit()
    {
        if (Outcome == LevelOutcome.Playing)
        {
            Outcome = LevelOutcome.Exit;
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
        _shipMeshes.Clear();
        _environment.Dispose();
    }

    // ---- Setup and flow ---------------------------------------------------------------------------------

    /// <summary>The fight as the run brings it in: wingmates at their run health (those at 0 sit it out), the laser tier.</summary>
    private DogfightWorld CreateWorld() => new(new DogfightSetup
    {
        Squad = _squadSetup,
        WingmateHealth = _run.WingmateHealth.ToDictionary(p => new PilotId(p.Key), p => p.Value),
        HasGround = _hasGround,
        LaserTier = _run.LaserTier,
        Station = _level.DogfightGoal == DogfightGoal.Station,
    });

    /// <summary>
    /// Start of the fight: black screen and title card, the opening chatter, and the music from the top (once there is
    /// a sound board: <see cref="Load"/> starts it the first time).
    /// </summary>
    private void BeginFight()
    {
        _openingTime = 0f;
        _hitFlash = 0f;
        _crashesCounted = _world.Status.Crashes;
        _wipe.SetCovered();
        _wipe.SnapLetterbox(true);
        _alarm.Reset();
        _comms.Start(_world);
        _camera.Snap(_world.Player);
        _sounds?.StartMusic(_level.Environment.Music);
    }

    /// <summary>Debug restart (Backspace): a fresh fight with the squad as it came in.</summary>
    private void Restart()
    {
        _world = CreateWorld();
        _comms = new DogfightComms(_squadSetup);
        Outcome = LevelOutcome.Playing;
        Result = null;
        _outcomeTimer = 0f;
        _banner = null;
        BeginFight();
    }

    private void HandleDebugKeys(InputState input)
    {
        if (input.ConsumePress(Key.End) && Outcome == LevelOutcome.Playing)
        {
            _debugClear = true;
        }

        if (input.ConsumePress(Key.F7))
        {
            _world.Status.GodMode = !_world.Status.GodMode;
            Console.WriteLine($"God mode {(_world.Status.GodMode ? "on" : "off")}");
        }

        if (input.ConsumePress(Key.F8))
        {
            PlayerShip status = _world.Status;
            status.LaserTier = status.LaserTier == LaserTier.Hyper ? LaserTier.Single : status.LaserTier.Upgraded();
            Console.WriteLine($"Laser tier: {status.LaserTier}");
        }

        if (input.ConsumePress(Key.F11))
        {
            _crashRequested = true;
        }

        if (input.ConsumePress(Key.Insert))
        {
            _world.KnockOutTurret(); // the Fangship: next gun down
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

    /// <summary>Screen flash and camera shake for hits and nearby kills.</summary>
    private void ReactToEvents()
    {
        foreach (DogfightEvent e in _world.Events)
        {
            switch (e.Kind)
            {
                case DogfightEventKind.Hit when e.Subject.IsPlayer:
                    _hitFlash = 1f;
                    _camera.Shake(0.6f);
                    break;

                case DogfightEventKind.Downed when e.Subject.IsPlayer:
                case DogfightEventKind.TractorSlammed:
                    _hitFlash = 1f;
                    _camera.Shake(1f);
                    break;

                case DogfightEventKind.TractorLocked:
                    _camera.Shake(0.35f);
                    break;

                case DogfightEventKind.TurretDown:
                    _camera.Shake(0.3f);
                    ShowBanner($"GUN DOWN  {_world.Station?.TurretsDown}/{FangStation.TurretCount}");
                    break;

                case DogfightEventKind.AceJoined:
                    ShowBanner($"{Roster.Profile(e.Subject.Pilot).Name.ToUpperInvariant()} LAUNCHED");
                    break;

                case DogfightEventKind.DronesLaunched:
                    ShowBanner("DRONES LAUNCHED");
                    break;

                case DogfightEventKind.StationDown:
                    _hitFlash = 0.8f;
                    _camera.Shake(1.2f);
                    break;

                case DogfightEventKind.Downed:
                case DogfightEventKind.Destroyed:
                    float distance = Vector3.Distance(e.Subject.Position, _world.Player.Position);
                    if (distance < 90f)
                    {
                        _camera.Shake(0.4f * (1f - (distance / 90f)));
                    }

                    break;
            }
        }
    }

    /// <summary>
    /// Cinematic transitions: the fight opens from black behind letterbox bars; the bars come in for the edge turn-around,
    /// a crash and the victory; the shutters close just before a respawn and open on it.
    /// </summary>
    private void UpdateTransitions(float deltaSeconds)
    {
        float before = _openingTime;
        _openingTime += deltaSeconds;
        if (before < OpeningBlackSeconds && _openingTime >= OpeningBlackSeconds)
        {
            _wipe.Reveal(OpeningRevealSeconds);
        }

        PlayerShip status = _world.Status;
        bool cinematic = _openingTime < OpeningLetterboxSeconds || _world.IsTurningAround || !status.IsFlying ||
                         Outcome == LevelOutcome.Cleared;
        _wipe.ShowLetterbox(cinematic);

        bool respawnDue = status.State == ShipState.Wrecked && !status.HoldRespawn &&
                          status.CrashTime >= status.Tuning.RespawnDelay - RespawnCoverSeconds - 0.1f;
        if (respawnDue && !_wipe.IsClosing)
        {
            _wipe.Cover(RespawnCoverSeconds);
        }

        if (_world.Events.Any(e => e.Kind == DogfightEventKind.Respawned))
        {
            _wipe.Reveal(RespawnRevealSeconds);
            _camera.Snap(_world.Player);
        }

        _wipe.Update(deltaSeconds);
    }

    /// <summary>The win (every ace down), the game over (out of lives), and the beat after either.</summary>
    private void UpdateOutcome(float deltaSeconds)
    {
        _bannerTime += deltaSeconds;
        if (Outcome != LevelOutcome.Playing)
        {
            _outcomeTimer += deltaSeconds;
            return;
        }

        PlayerShip status = _world.Status;
        if (status.State == ShipState.Wrecked && status.HoldRespawn && status.CrashTime >= GameOverDelay)
        {
            Outcome = LevelOutcome.GameOver;
            return;
        }

        if (_world.IsWon || _debugClear)
        {
            _debugClear = false;
            _world.Sounds.Play(Sfx.RingPass, 1f, 0.75f);
            ShowBanner(_world.Station is not null ? "FANGSHIP DOWN" : $"{EnemyAces.SquadronName} DOWN");
            _comms.Victory();
            Result = BuildResult();
            Outcome = LevelOutcome.Cleared;
            _world.SecureVictory(); // nothing can spoil the victory beat
        }
    }

    private LevelResult BuildResult() => new()
    {
        LevelId = _level.Id,
        LevelName = _level.Name,
        Hits = _world.PlayerKills,
        LaserTier = _world.Status.LaserTier,
        Lives = _run.Lives,
        Wingmates = _world.WingmateResults(),
    };

    /// <summary>One-shot sounds for flight events: boost, brake, barrel roll, boost recharged.</summary>
    private void PlayFlightSounds(SoundQueue sounds, BoostMode boostBefore, bool rollingBefore, bool rechargingBefore)
    {
        PlayerShip status = _world.Status;
        if (status.BoostMode != boostBefore)
        {
            if (status.BoostMode == BoostMode.Boost)
            {
                sounds.Play(Sfx.Boost);
            }
            else if (status.BoostMode == BoostMode.Brake)
            {
                sounds.Play(Sfx.Brake);
            }
        }

        if (status.IsDeflecting && !rollingBefore)
        {
            sounds.Play(Sfx.BarrelRoll);
        }

        if (rechargingBefore && !status.Boost.IsRecharging)
        {
            sounds.Play(Sfx.BoostReady);
        }
    }

    private void ShowBanner(string text)
    {
        _banner = text;
        _bannerTime = 0f;
    }

    // ---- Drawing ----------------------------------------------------------------------------------------

    /// <summary>Distant stars on a sphere round the camera (they never get closer: the arena is small next to them).</summary>
    private void DrawStars(FlatRenderer flat, Vector3 cameraPosition)
    {
        flat.SetFadeEnabled(false);
        float twinkle = Math.Clamp(_level.Environment.Stars?.Twinkle ?? 0f, 0f, 1f);
        for (int i = 0; i < _stars.Length; i++)
        {
            float size = 0.7f + (0.6f * ((i * 37) % 10) / 10f);
            if (twinkle > 0f && MathF.Sin((_time * 5f) + (i * 1.7f)) > 0.7f)
            {
                size *= 1f - (0.6f * twinkle);
            }

            flat.Draw(_starMesh!, Matrix4x4.CreateScale(size) * Matrix4x4.CreateTranslation(cameraPosition + (_stars[i] * StarDistance)));
        }

        flat.SetFadeEnabled(true);
    }

    /// <summary>Space dust drifting past close by, so speed and turns read in open space.</summary>
    private void DrawDust(FlatRenderer flat, Vector3 cameraPosition)
    {
        if (_dust.Length == 0)
        {
            return;
        }

        Vector3 corner = cameraPosition - new Vector3(DustBox / 2f);
        foreach (Vector3 speck in _dust)
        {
            Vector3 local = speck - corner;
            Vector3 wrapped = new(Wrap(local.X), Wrap(local.Y), Wrap(local.Z));
            flat.Draw(_dustMesh!, Matrix4x4.CreateScale(0.12f) * Matrix4x4.CreateTranslation(corner + wrapped));
        }

        static float Wrap(float value) => value - (MathF.Floor(value / DustBox) * DustBox);
    }

    private void DrawFighters(FlatRenderer flat)
    {
        PlayerShip status = _world.Status;
        foreach (Fighter fighter in _world.Fighters)
        {
            if (fighter.State == FighterState.Destroyed || !_shipMeshes.TryGetValue(fighter.Pilot, out (Mesh Normal, Mesh Flash) meshes))
            {
                continue;
            }

            if (fighter.IsPlayer && status.IsInvulnerable && ((int)(status.InvulnerableTime * 15f) & 1) == 1)
            {
                continue; // blinks while invulnerable
            }

            bool flashing = fighter.HitFlash > 0f && ((int)(_time * 30f) & 1) == 0;
            flat.Draw(flashing ? meshes.Flash : meshes.Normal, fighter.Model(fighter.IsPlayer ? 1f : AiShipScale));
        }
    }

    /// <summary>The Fangship, its guns (wrecks once knocked out), the hub's charge glow and the tractor beam.</summary>
    private void DrawStation(FlatRenderer flat)
    {
        if (_world.Station is not { } station || _stationMesh is null)
        {
            return;
        }

        flat.Draw(_stationMesh, station.Model);
        foreach (StationTurret turret in station.Turrets)
        {
            int look = !turret.IsUp ? 2 : turret.HitFlash > 0f && ((int)(_time * 30f) & 1) == 0 ? 1 : 0;
            Vector3 forward = MathF.Abs(turret.Facing.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitZ;
            flat.Draw(_turretMeshes[look]!, RailSpace.Orient(turret.Position, forward, turret.Facing));
        }

        if (station.IsDestroyed)
        {
            return;
        }

        Vector3 toPlayer = _world.Player.Position - station.Centre;
        float length = toPlayer.Length();
        switch (station.Tractor)
        {
            case TractorState.Charging:
            {
                float charge = station.TractorTimer / FangStation.TractorChargeSeconds;
                if (((int)(_time * 10f) & 1) == 0)
                {
                    float size = FangStation.HubRadius + 1.5f + (charge * 4f);
                    flat.Draw(_hubGlowMesh!, Matrix4x4.CreateScale(size) * Spin(_time) * Matrix4x4.CreateTranslation(station.Centre));
                }

                if (length > 1f && charge > 0.5f)
                {
                    flat.Draw(_beamMesh!, Matrix4x4.CreateScale(0.5f, 0.5f, length) * RailSpace.Orient(station.Centre, toPlayer, Vector3.UnitY));
                }

                break;
            }

            case TractorState.Locked when length > 1f:
            {
                bool grace = station.TractorTimer < FangStation.TractorGraceSeconds;
                float width = 1.3f + (0.35f * MathF.Sin(_time * 25f));
                Mesh beam = grace && ((int)(_time * 12f) & 1) == 0 ? _beamBrightMesh! : _beamMesh!;
                flat.Draw(beam, Matrix4x4.CreateScale(width, width, length) * RailSpace.Orient(station.Centre, toPlayer, Vector3.UnitY));
                break;
            }
        }
    }

    /// <summary>The station's gun bar, brackets on its guns, and the tractor beam warnings.</summary>
    private void DrawStationHud(HudRenderer hud)
    {
        if (_world.Station is not { } station || !_world.Player.IsFlying)
        {
            return;
        }

        var hostile = new Vector4(1f, 0.3f, 0.3f, 1f);
        var shadow = new Vector4(0f, 0f, 0f, 0.7f);
        foreach (Vector2 point in _turretMarks)
        {
            hud.Frame(point.X - 4, point.Y - 4, 8, 8, 1, hostile);
        }

        // The gun bar: one cell per gun, along the top.
        const float cell = 9f;
        float total = (FangStation.TurretCount * cell) - 1f;
        float x = (HudRenderer.CanvasWidth - total) / 2f;
        const float y = 22f;
        PixelFont.Draw(hud, (HudRenderer.CanvasWidth - PixelFont.Measure("FANGSHIP")) / 2f, y - 9f, "FANGSHIP", hostile, 1, shadow);
        for (int i = 0; i < station.Turrets.Count; i++)
        {
            StationTurret turret = station.Turrets[i];
            Vector4 colour = turret.IsUp ? (turret.HitFlash > 0f ? new Vector4(1f, 1f, 1f, 1f) : hostile) : new Vector4(0.25f, 0.2f, 0.2f, 0.8f);
            hud.Rect(x + (i * cell), y, cell - 2f, 4f, colour);
        }

        if (_world.BenchedAces.Count > 0 && station.TurretsDown < FangStation.TurretCount)
        {
            string aboard = $"ACES ABOARD: {_world.BenchedAces.Count}";
            PixelFont.Draw(hud, (HudRenderer.CanvasWidth - PixelFont.Measure(aboard)) / 2f, y + 7f, aboard, new Vector4(1f, 0.6f, 0.4f, 0.9f), 1, shadow);
        }

        switch (station.Tractor)
        {
            case TractorState.Charging when ((int)(_time * 6f) & 1) == 0:
            {
                const string text = "TRACTOR BEAM CHARGING";
                PixelFont.Draw(hud, (HudRenderer.CanvasWidth - PixelFont.Measure(text)) / 2f, 150f, text, new Vector4(0.5f, 1f, 0.6f, 1f), 1, shadow);
                break;
            }

            case TractorState.Locked:
            {
                const string text = "BOOST AWAY!";
                if (((int)(_time * 8f) & 1) == 0)
                {
                    PixelFont.Draw(hud, (HudRenderer.CanvasWidth - PixelFont.Measure(text, 2)) / 2f, 146f, text, new Vector4(1f, 1f, 0.4f, 1f), 2, shadow);
                }

                float grace = 1f - Math.Clamp(station.TractorTimer / FangStation.TractorGraceSeconds, 0f, 1f);
                if (grace > 0f)
                {
                    hud.Rect((HudRenderer.CanvasWidth / 2f) - 30f, 164f, 60f * grace, 2f, new Vector4(0.5f, 1f, 0.6f, 1f));
                }

                break;
            }
        }
    }

    private void DrawShots(FlatRenderer flat)
    {
        foreach (DogfightShot shot in _world.Shots)
        {
            if (shot.Kind == DogfightShotKind.ChargeShot)
            {
                float size = 1.2f + (0.2f * MathF.Sin(shot.Age * 40f));
                flat.Draw(_chargeMesh!, Matrix4x4.CreateScale(size) * Spin(shot.Age * 8f) * Matrix4x4.CreateTranslation(shot.Position));
                continue;
            }

            (Mesh mesh, Vector3 scale) = shot.Kind switch
            {
                DogfightShotKind.HyperLaser => (_hyperMesh!, new Vector3(0.25f, 0.25f, 3.2f)),
                DogfightShotKind.AllyLaser => (_allyLaserMesh!, new Vector3(0.16f, 0.16f, 2.8f)),
                DogfightShotKind.RivalLaser => (_rivalLaserMesh!, new Vector3(0.22f, 0.22f, 3f)),
                _ => (_laserMesh!, new Vector3(0.14f, 0.14f, 2.6f)),
            };
            flat.Draw(mesh, Matrix4x4.CreateScale(scale) * RailSpace.Orient(shot.Position, shot.Velocity, Vector3.UnitY));
        }
    }

    private void DrawExplosions(FlatRenderer flat)
    {
        ExplosionField explosions = _world.Explosions;
        foreach (Shard shard in explosions.Shards)
        {
            Matrix4x4 model = Matrix4x4.CreateScale(shard.Scale) *
                              Matrix4x4.CreateFromAxisAngle(shard.Axis, shard.Angle) *
                              Matrix4x4.CreateTranslation(shard.Position);
            flat.Draw(shard.Hot ? _hotShardMesh! : _debrisShardMesh!, model);
        }

        foreach (Flash flash in explosions.Flashes)
        {
            flat.Draw(_fireballMesh!, Matrix4x4.CreateScale(flash.Radius) * Spin(flash.Age * 5f) * Matrix4x4.CreateTranslation(flash.Position));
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
        var subtitle = new Vector4(1f, 0.45f, 0.4f, fade);
        var shadow = new Vector4(0f, 0f, 0f, 0.6f * fade);

        string name = _level.Name.ToUpperInvariant();
        string strap = $"DOGFIGHT - {EnemyAces.SquadronName}";
        float y = (HudRenderer.CanvasHeight / 2f) - 14f;
        PixelFont.Draw(hud, (HudRenderer.CanvasWidth - PixelFont.Measure(name, 3)) / 2f, y, name, title, 3, shadow);
        PixelFont.Draw(hud, (HudRenderer.CanvasWidth - PixelFont.Measure(strap)) / 2f, y + 22f, strap, subtitle, 1, shadow);
    }

    /// <summary>Big centred banner text (the victory), blinking for a moment.</summary>
    private void DrawBanner(HudRenderer hud)
    {
        if (_banner is null || _bannerTime > BannerSeconds || (((int)(_bannerTime * 6f) & 1) == 1 && _bannerTime < 1.2f))
        {
            return;
        }

        var colour = new Vector4(1f, 0.9f, 0.4f, 1f);
        var shadow = new Vector4(0f, 0f, 0f, 0.7f);
        float x = (HudRenderer.CanvasWidth - PixelFont.Measure(_banner, 2)) / 2f;
        PixelFont.Draw(hud, x, 60f, _banner, colour, 2, shadow);
    }

    private static Matrix4x4 Spin(float angle) => Matrix4x4.CreateFromYawPitchRoll(angle, angle * 0.7f, angle * 0.3f);

    private static Vector3 RandomDirection(Random random)
    {
        while (true)
        {
            var v = new Vector3((random.NextSingle() * 2f) - 1f, (random.NextSingle() * 2f) - 1f, (random.NextSingle() * 2f) - 1f);
            float lengthSquared = v.LengthSquared();
            if (lengthSquared is > 0.01f and <= 1f)
            {
                return v / MathF.Sqrt(lengthSquared);
            }
        }
    }
}
