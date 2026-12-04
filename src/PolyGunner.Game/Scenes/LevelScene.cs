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
}

/// <summary>
/// One rail level, built from a <see cref="LevelFile"/>: the rail and scenery, scripted enemy waves, lasers, pickups
/// and sound, the crew (chases, rescues, assists, comms, the crash sequence), and the level flow: checkpoint rings,
/// lives with respawn at the last checkpoint, boss-zone warnings and the goal.
/// </summary>
/// <remarks>
/// Debug keys handled here: F7 god mode, F8 cycle laser tier, F9 toggle enemy spawns,
/// F10 trigger a crew event (chase, rescue, assist in turn), F11 crash, Backspace restart from the start of the rail.
/// </remarks>
public sealed class LevelScene : IScene
{
    private const float GroundTileSize = 20f;
    private const int GroundTilesPerSide = 20;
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
    private readonly Dictionary<EnemyKind, (Mesh Normal, Mesh Flash)> _enemyMeshes = [];
    private readonly Dictionary<CrewMember, (Mesh Normal, Mesh Flash)> _wingmateMeshes = [];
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
    private CrewEventKind _debugEvent = CrewEventKind.Chase;

    private Mesh? _shipMesh;
    private Mesh? _groundMesh;
    private Mesh? _pillarMesh;
    private Mesh? _blockMesh;
    private Mesh? _archMesh;
    private Mesh? _postMesh;
    private Mesh? _gateMesh;
    private Mesh? _laserMesh;
    private Mesh? _hyperMesh;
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
    private Mesh? _goalGateMesh;

    private float _time;
    private float _hitFlash;
    private ReticleScreen _reticles;

    // ---- Level flow -------------------------------------------------------------------------------
    private readonly LevelSessionOptions _options;
    private readonly RunState _run;
    private readonly LevelProgress _progress;
    private Dictionary<CrewMember, int> _checkpointHealth = [];
    private string? _banner;
    private float _bannerTime;
    private int _sirensLeft;
    private float _sirenTimer;
    private float _outcomeTimer;
    private int _crashesCounted;

    /// <summary>Creates the scene for a level. With no audio player it runs silently.</summary>
    public LevelScene(LevelFile level, AudioPlayer? audio = null, LevelSessionOptions? options = null)
    {
        _audio = audio;
        _options = options ?? new LevelSessionOptions();
        _run = _options.Run ?? new RunState(new CampaignFile());
        _level = LevelBuilder.Build(level);
        _rail = _level.Rail;
        float start = Math.Clamp(_options.StartDistance, 0f, MathF.Max(0f, _level.Goal - 1f));
        _progress = new LevelProgress(level.Placements.Checkpoints, level.Placements.BossZones, start);

        // Space levels have no ground to bounce on: a crash tumbles and blows up in mid-air.
        var tuning = new FlightTuning { CruiseSpeed = level.Rail.BaseSpeed };
        if (!_level.HasGround)
        {
            tuning = tuning with { CrashMaxSeconds = 1.5f };
        }

        _ship = new PlayerShip(tuning);
        ClearColour = level.Environment.Sky.Mode == SkyMode.Off
            ? Vector3.Zero
            : HexColour.ParseOrMagenta(level.Environment.Sky.Top);
    }

    /// <inheritdoc />
    public Vector3 ClearColour { get; }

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
        _props = _level.Props;
        _combat = new CombatWorld(_rail, _props, _level.Waves) { HasGround = _level.HasGround };
        _squad = new Squadron(_level.CrewCues) { AssistsEnabled = _level.Level.RandomAssists };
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
        _shipMesh = Upload(ShipMeshes.PlayerFighter());
        List<string> groundColours = _level.Level.Environment.Ground.Colours;
        _groundMesh = Upload(TerrainMeshes.CheckerPatch(
            GroundTilesPerSide, GroundTileSize,
            HexColour.Lit(groundColours.ElementAtOrDefault(0)),
            HexColour.Lit(groundColours.ElementAtOrDefault(1) ?? groundColours.ElementAtOrDefault(0))));
        _pillarMesh = Upload(TerrainMeshes.Pillar(Palette.Hex(0x9AA3B5), Palette.Hex(0xE0A030)));
        _blockMesh = Upload(TerrainMeshes.Pillar(Palette.Hex(0x8A5A44), Palette.Hex(0xD04030)));
        _archMesh = Upload(TerrainMeshes.Arch(Palette.Hex(0xB5874F), Palette.Hex(0xD9D9D9)));
        _postMesh = Upload(TerrainMeshes.Pillar(Palette.Hex(0xC8CCD4), Palette.Hex(0xE04030)));
        _gateMesh = Upload(TerrainMeshes.Gate(Palette.Hex(0x7A8494), Palette.Glow(1f, 0.8f, 0.2f)));

        // ---- Enemies, each with a white hit-flash twin -------------------------------------
        foreach (EnemyKind kind in Enum.GetValues<EnemyKind>())
        {
            MeshData data = EnemyMeshes.For(kind);
            _enemyMeshes[kind] = (Upload(data), Upload(data.Recoloured(_flashWhite)));
        }

        // ---- Wingmates: the squad's fighter in each pilot's colours ------------------------------
        foreach (CrewMember member in Roster.Wingmates)
        {
            ShipMeshes.Livery livery = member switch
            {
                CrewMember.Lizzie => ShipMeshes.LizzieLivery,
                CrewMember.Pedro => ShipMeshes.PedroLivery,
                _ => ShipMeshes.MaiveLivery,
            };
            MeshData data = ShipMeshes.PlayerFighter(livery);
            _wingmateMeshes[member] = (Upload(data), Upload(data.Recoloured(_flashWhite)));
        }

        // ---- Shots, debris and pickups (full-bright so they read at a glance) -------------------
        _laserMesh = Upload(EffectMeshes.Octahedron(Palette.Glow(0.4f, 1f, 0.4f), Palette.Glow(0.8f, 1f, 0.8f)));
        _hyperMesh = Upload(EffectMeshes.Octahedron(Palette.Glow(0.35f, 0.6f, 1f), Palette.Glow(0.8f, 0.9f, 1f)));
        _deflectedMesh = Upload(EffectMeshes.Octahedron(Palette.Glow(0.3f, 1f, 1f), Palette.Glow(1f, 1f, 1f)));
        _chargeMesh = Upload(EffectMeshes.Octahedron(Palette.Glow(1f, 0.95f, 0.4f), Palette.Glow(1f, 0.6f, 0.15f)));
        _allyLaserMesh = Upload(EffectMeshes.Octahedron(Palette.Glow(1f, 0.65f, 0.2f), Palette.Glow(1f, 0.9f, 0.6f)));
        _enemyBoltMesh = Upload(EffectMeshes.Octahedron(Palette.Glow(1f, 0.25f, 0.55f), Palette.Glow(1f, 0.85f, 0.9f)));
        _hotShardMesh = Upload(EffectMeshes.Shard(Palette.Glow(1f, 0.6f, 0.1f), Palette.Glow(1f, 0.9f, 0.3f)));
        _debrisShardMesh = Upload(EffectMeshes.Shard(Palette.Hex(0x50545C), Palette.Hex(0x2A2C30)));
        _fireballMesh = Upload(EffectMeshes.Octahedron(Palette.Glow(1f, 0.85f, 0.3f), Palette.Glow(1f, 0.5f, 0.1f)));
        _smallRingMesh = Upload(EffectMeshes.Ring(1.2f, 0.18f, 10, Palette.Hex(0xD8DCE8), Palette.Glow(0.7f, 0.85f, 1f)));
        _largeRingMesh = Upload(EffectMeshes.Ring(1.8f, 0.25f, 12, Palette.Hex(0xF0C040), Palette.Glow(1f, 0.85f, 0.3f)));
        _upgradeMesh = Upload(EffectMeshes.Octahedron(Palette.Glow(0.3f, 0.5f, 1f), Palette.Glow(0.85f, 0.95f, 1f)));

        // ---- Level flow: checkpoint rings and the goal gate ----------------------------------------
        _midwayRingMesh = Upload(EffectMeshes.Ring(RingRadius, 0.6f, 16, Palette.Hex(0xC0C8D8), Palette.Glow(0.4f, 0.8f, 1f)));
        _preBossRingMesh = Upload(EffectMeshes.Ring(RingRadius, 0.6f, 16, Palette.Hex(0xD8B060), Palette.Glow(1f, 0.45f, 0.3f)));
        _goalGateMesh = Upload(TerrainMeshes.CheckeredGate(Palette.Hex(0x101010), Palette.Glow(1f, 1f, 1f)));

        // ---- Carry the run in: lives and laser from the run, wingmates as they were ---------------------
        _ship.LaserTier = _run.LaserTier;
        _checkpointHealth = RunWingmateHealth();
        StartAt(_progress.CheckpointDistance);
        BeginLevel();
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

        HandleDebugKeys(input, _combat, _squad);

        _time += deltaSeconds;
        _hitFlash = MathF.Max(0f, _hitFlash - (deltaSeconds * 4f));

        // Remember the state edges that trigger sounds.
        BoostMode boostBefore = _ship.BoostMode;
        bool rollingBefore = _ship.IsDeflecting;
        bool rechargingBefore = _ship.Boost.IsRecharging;

        float groundY = _level.HasGround ? RailSpace.GroundY(_rail, _ship.RailDistance) : float.NegativeInfinity;
        _ship.Update(deltaSeconds, FlightControls.From(input), groundY);
        if (_crashRequested)
        {
            _crashRequested = false;
            _ship.ForceCrash();
        }

        CombatStepResult combat = _combat.Update(deltaSeconds, _ship, input.IsHeld(GameAction.Fire));
        if (combat.PlayerHit)
        {
            _hitFlash = 1f;
            _chase.Shake(0.6f);
        }

        if (combat.BigExplosion)
        {
            _chase.Shake(0.4f);
        }

        if (_ship.IsFlying)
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

        _squad.Update(deltaSeconds, _ship, _combat);
        _chase.Update(deltaSeconds, _rail, _ship);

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
        if (_combat is null || _shipMesh is null || _groundMesh is null || _pillarMesh is null ||
            _blockMesh is null || _archMesh is null)
        {
            return;
        }

        FlatRenderer flat = context.Flat;
        Camera camera = _chase.Camera;
        flat.Begin(camera, context.Aspect, context.TargetSize, _lighting, context.Settings);

        // Ground patch follows the camera, snapped to two tiles so the checker stays fixed to the world.
        if (_level.HasGround)
        {
            float snap = GroundTileSize * 2f;
            float groundX = MathF.Floor(camera.Position.X / snap) * snap;
            float groundZ = MathF.Floor(camera.Position.Z / snap) * snap;
            flat.Draw(_groundMesh, Matrix4x4.CreateTranslation(groundX, 0f, groundZ));
        }

        // Props from just behind the camera out to the pop-in distance.
        float distance = _ship.RailDistance;
        float drawLimit = distance + _level.Level.Environment.CullDistance;
        foreach (Prop prop in _props.Range(distance - PropsBehind, drawLimit))
        {
            Mesh mesh = prop.Kind switch
            {
                PropKind.Arch => _archMesh,
                PropKind.Block => _blockMesh,
                PropKind.Post => _postMesh!,
                PropKind.Gate => _gateMesh!,
                _ => _pillarMesh,
            };
            flat.Draw(mesh, prop.Model);
        }

        DrawCheckpoints(flat, distance - PropsBehind, drawLimit + 60f);

        Matrix4x4 viewProjection = camera.View * camera.Projection(context.Aspect);

        DrawEnemies(flat, drawLimit);
        DrawWingmates(flat, drawLimit, viewProjection);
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
        FlightHud.Draw(hud, _ship, _ship.RailDistance / goal, _hitFlash, _time, _alarm.Level, rings, _run.Lives);
        DrawBanner(hud);
        if (_combat is not null && _ship.IsFlying)
        {
            CombatHud.Draw(hud, _reticles, _combat, _ship, _time);
        }

        if (_squad is not null)
        {
            CommsHud.Draw(hud, _squad, _crewMarkers, _time);
        }

        _wipe.Draw(hud);
        DrawTitleCard(hud);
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
        const string strap = "WOLF SQUADRON - ALL WINGS";
        float y = (HudRenderer.CanvasHeight / 2f) - 14f;
        PixelFont.Draw(hud, (HudRenderer.CanvasWidth - PixelFont.Measure(name, 3)) / 2f, y, name, title, 3, shadow);
        PixelFont.Draw(hud, (HudRenderer.CanvasWidth - PixelFont.Measure(strap)) / 2f, y + 22f, strap, subtitle, 1, shadow);
    }

    // ---- Drawing combat -----------------------------------------------------------------------

    private void DrawEnemies(FlatRenderer flat, float drawLimit)
    {
        foreach (Enemy enemy in _combat!.Enemies)
        {
            if (!enemy.IsActive || enemy.Position.Z > drawLimit)
            {
                continue;
            }

            (Mesh normal, Mesh flash) = _enemyMeshes[enemy.Kind];
            bool flashing = enemy.HitFlash > 0f && ((int)(_time * 30f) & 1) == 0;

            // Turn to face back down the rail toward the player (or along the flight path, for fighters
            // seen from behind), then apply the enemy's own attitude.
            RailFrame frame = _rail.Evaluate(enemy.Position.Z);
            Vector3 world = frame.ToWorld(new Vector2(enemy.Position.X, enemy.Position.Y));
            Vector3 forward = enemy.FacesTravel ? RailSpace.DirectionToWorld(frame, enemy.Velocity) : -frame.Forward;
            Matrix4x4 facing = RailSpace.Orient(world, forward, frame.Up);
            Matrix4x4 model = Matrix4x4.CreateFromYawPitchRoll(enemy.Yaw, enemy.Pitch, enemy.Roll) * facing;

            flat.Draw(flashing ? flash : normal, model);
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
                case ProjectileKind.HyperLaser:
                case ProjectileKind.Deflected:
                case ProjectileKind.AllyLaser:
                {
                    // Stretched along the direction of travel.
                    Vector3 direction = RailSpace.DirectionToWorld(frame, shot.Velocity);
                    (Mesh mesh, Vector3 scale) = shot.Kind switch
                    {
                        ProjectileKind.HyperLaser => (_hyperMesh!, new Vector3(0.25f, 0.25f, 3.2f)),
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
            _ship.LaserTier = _ship.LaserTier == LaserTier.Hyper ? LaserTier.Single : _ship.LaserTier.Upgraded();
            Console.WriteLine($"Laser tier: {_ship.LaserTier}");
        }

        if (input.ConsumePress(Key.F9))
        {
            combat.SpawningEnabled = !combat.SpawningEnabled;
            Console.WriteLine($"Enemy spawns {(combat.SpawningEnabled ? "on" : "off")}");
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
        _sounds?.StartMusic();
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
    private Dictionary<CrewMember, int> RunWingmateHealth()
    {
        var health = new Dictionary<CrewMember, int>();
        foreach ((string pilot, int hp) in _run.WingmateHealth)
        {
            if (Roster.TryParse(pilot, out CrewMember member))
            {
                health[member] = hp;
            }
        }

        return health;
    }

    /// <summary>Puts the ship, spawns and crew cues at <paramref name="distance"/>, with wingmates as at the checkpoint.</summary>
    private void StartAt(float distance)
    {
        _ship.PlaceAt(distance);
        _combat?.Reset(distance, keepHits: true);
        _squad?.Reset(distance, _checkpointHealth);
        _chase.Snap(_rail, _ship);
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
        StartAt(checkpoint);
        _banner = null;
    }

    /// <summary>Rings, boss zones, the goal, and the delay before a game over.</summary>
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

        if (!_ship.IsFlying)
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
            ShowBanner("CHECKPOINT");
        }

        if (events.HasFlag(ProgressEvents.BossZoneEntered))
        {
            ShowBanner("WARNING  BOSS ZONE");
            _sirensLeft = 3;
            _sirenTimer = 0f;
        }

        if (events.HasFlag(ProgressEvents.GoalReached))
        {
            combat.Sounds.Play(Sfx.RingPass, 1f, 0.75f);
            _wipe.ShowLetterbox(true);
            ShowBanner("GOAL");
            Result = BuildResult(combat);
            Outcome = LevelOutcome.Cleared;
            _ship.GodMode = true; // nothing can spoil the victory lap while the screen wipes
        }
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
        Wingmates = [.. _squad!.Wingmates.Select(w => new WingmateResult(w.Member.ToString(), w.Health, w.Kills))],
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

        float goal = _level.Goal;
        if (goal >= from && goal <= to)
        {
            RailFrame frame = _rail.Evaluate(goal);
            Vector3 centre = frame.ToWorld(new Vector2(0f, RingCentreY));
            Matrix4x4 scale = Matrix4x4.CreateScale(11.5f, 8.5f, 1f);
            flat.Draw(_goalGateMesh!, scale * RailSpace.Orient(centre, frame.Forward, frame.Up));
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

        // ---- Props ------------------------------------------------------------------------
        for (int i = 0; i < MaxCollisionIterations; i++)
        {
            position = frame.ToWorld(_ship.Offset);
            if (!_props.TryCollide(position, radius, _ship.RailDistance, out CollisionHit hit, out Prop prop))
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
    }
}
