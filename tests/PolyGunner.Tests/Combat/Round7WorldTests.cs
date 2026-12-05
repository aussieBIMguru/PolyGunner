using System.Numerics;
using PolyGunner.Engine.Physics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Data;
using PolyGunner.Game.Enemies;
using PolyGunner.Game.Flight;
using PolyGunner.Game.Meshes;
using PolyGunner.Game.World;

namespace PolyGunner.Tests.Combat;

/// <summary>Round 7's world pieces: obstacles, landmarks, smart bombs, night, weather and the ship computer's voice.</summary>
public class Round7WorldTests
{
    private static bool Covers(Enemy obstacle, Vector3 point) =>
        obstacle.Solids?.Any(b => point.X >= b.Min.X && point.X <= b.Max.X && point.Y >= b.Min.Y && point.Y <= b.Max.Y
                                  && point.Z >= b.Min.Z && point.Z <= b.Max.Z) == true;

    private static (CombatWorld World, PlayerShip Ship) Arena7()
    {
        CombatWorld world = Arena.World();
        world.SpawningEnabled = false;
        return (world, new PlayerShip { GodMode = true });
    }

    // ---- Gates, doors and shutters ------------------------------------------------------------------------

    [Fact]
    public void ShootGate_BlocksTheOpening_UntilItsLockIsShot_ThenOpensForGood()
    {
        (CombatWorld world, PlayerShip ship) = Arena7();
        var centre = new Vector3(0f, 0.75f, 900f);
        var gate = new ShootGate(centre, new Vector2(9f, 6.5f), cycles: false);
        world.Add(gate);
        Arena.Run(world, ship, 1);

        Assert.NotNull(gate.Lock);
        Assert.True(Covers(gate, centre));
        Assert.True(Covers(gate, centre + new Vector3(20f, 0f, 0f)), "the walls reach past the screen box");

        for (int i = 0; i < ShootGate.LockHits; i++)
        {
            gate.Lock!.TakeDamage(1);
        }

        Arena.Run(world, ship, 60);
        Assert.True(gate.Triggered);
        Assert.Equal(1f, gate.Openness);
        Assert.False(Covers(gate, centre));
        Assert.False(Covers(gate, centre + new Vector3(8f, 6f, 0f)));
        Assert.True(Covers(gate, centre + new Vector3(12f, 0f, 0f)));
    }

    [Fact]
    public void CycleGate_StartsCycling_OnTheFirstHit_AndNeverBreaks()
    {
        (CombatWorld world, PlayerShip ship) = Arena7();
        var gate = new ShootGate(new Vector3(0f, 0.75f, 2000f), new Vector2(9f, 6.5f), cycles: true);
        world.Add(gate);
        Arena.Run(world, ship, 1);
        Arena.Run(world, ship, 120);
        Assert.Equal(0f, gate.Openness);

        gate.Lock!.TakeDamage(1);
        bool opened = false, shutAgain = false;
        for (int i = 0; i < 60 * 6; i++)
        {
            Arena.Run(world, ship, 1);
            opened |= gate.Openness >= 1f;
            shutAgain |= opened && gate.Openness <= 0f;
        }

        Assert.True(opened);
        Assert.True(shutAgain);
        Assert.True(gate.Lock.IsActive);
    }

    [Fact]
    public void HangarDoor_RollsUp_OnceItsLockIsBlown()
    {
        (CombatWorld world, PlayerShip ship) = Arena7();
        var centre = new Vector3(0f, 1f, 900f);
        var door = new HangarDoor(centre, new Vector2(12f, 9f), groundY: -8f);
        world.Add(door);
        Arena.Run(world, ship, 1);
        Assert.True(Covers(door, centre));

        for (int i = 0; i < HangarDoor.LockHits; i++)
        {
            door.Lock!.TakeDamage(1);
        }

        Arena.Run(world, ship, 90);
        Assert.Equal(1f, door.Openness);
        Assert.False(Covers(door, centre));
    }

    [Fact]
    public void Shutter_FlipsItsArrowWhenShot_ThenSlidesThreeQuartersThatWay()
    {
        (CombatWorld world, PlayerShip ship) = Arena7();
        var centre = new Vector3(0f, 0.75f, 400f);
        var half = new Vector2(9f, 6.5f);
        var shutter = new Shutter(centre, half, ShutterArrow.Up);
        world.Add(shutter);
        Arena.Run(world, ship, 1);
        Assert.True(Covers(shutter, centre));

        shutter.Target!.TakeDamage(1);
        Arena.Run(world, ship, 1);
        Assert.Equal(ShutterArrow.Down, shutter.Arrow);

        // Fly up to it: the panel slides down three quarters of the way, leaving its bottom quarter standing.
        for (int i = 0; i < 60 * 30 && !(shutter.IsSliding && shutter.Openness >= 1f); i++)
        {
            Arena.Run(world, ship, 1);
        }

        Assert.True(shutter.IsSliding);
        Assert.Equal(1f, shutter.Openness);
        Assert.True(Covers(shutter, centre + new Vector3(0f, -half.Y * 0.8f, 0f)), "the bottom quarter is left standing");
        Assert.False(Covers(shutter, centre + new Vector3(0f, half.Y * 0.2f, 0f)), "the rest is open");
        Assert.Equal(Shutter.FrameFor(ShutterArrow.Down, 1f), shutter.Frame);
    }

    [Fact]
    public void LavaPlume_BlastsUpOnACycle_AndBurnsOnlyWhileUp()
    {
        (CombatWorld world, PlayerShip ship) = Arena7();
        var plume = new LavaPlume(new Vector3(0f, -8f, 3000f), radius: 3f, height: 30f, variant: 0);
        world.Add(plume);
        Vector3 inColumn = new(0f, 0f, 3000f);

        float highest = 0f;
        bool burned = false, safe = false, warned = false;
        for (int i = 0; i < (int)(LavaPlume.Period * 60f * 1.5f); i++)
        {
            Arena.Run(world, ship, 1);
            highest = MathF.Max(highest, plume.Height);
            warned |= plume.IsWarning;
            if (plume.TouchesPlayer(inColumn, 1f))
            {
                burned = true;
            }
            else
            {
                safe = true;
            }
        }

        Assert.Equal(30f, highest, 0.5f);
        Assert.True(warned);
        Assert.True(burned);
        Assert.True(safe);
        Assert.False(plume.TouchesPlayer(inColumn + new Vector3(6f, 0f, 0f), 1f));
        Assert.False(plume.StopsShots);
    }

    // ---- The level builder ------------------------------------------------------------------------------

    [Fact]
    public void LevelBuilder_RunsInteractiveObstaclesAsWaves_AndAHangarDoorBringsItsTunnel()
    {
        RailPath rail = Arena.StraightRail();
        var level = new LevelFile { Rail = new RailData { ControlPoints = [new Vec3(0f, 8f, 0f), new Vec3(0f, 8f, -6000f)] } };
        level.Placements.Props.AddRange(
        [
            new PropPlacement { Kind = PropPlacementKind.ShootGate, At = 800f, Y = 0.75f },
            new PropPlacement { Kind = PropPlacementKind.HangarDoor, At = 1500f },
            new PropPlacement { Kind = PropPlacementKind.Skyscraper, At = 2000f, X = 30f },
        ]);

        List<Prop> props = LevelBuilder.BuildProps(level, rail);
        Assert.Contains(props, p => p.Kind == PropKind.Hangar);
        Assert.Contains(props, p => p.Kind == PropKind.Skyscraper);
        Assert.Equal(2, props.Count);

        List<Wave> waves = LevelBuilder.BuildWaves(level, rail);
        Wave gate = Assert.Single(waves, w => w.Kind == EnemyKind.ShootGate);
        Assert.Equal(800f - Obstacles.SpawnAhead, gate.At);
        Assert.Equal(Obstacles.SpawnAhead, gate.Ahead);

        // The door sits across the tunnel's near mouth, its opening standing on the ground.
        Wave door = Assert.Single(waves, w => w.Kind == EnemyKind.HangarDoor);
        Vector3 size = LevelBuilder.DefaultSize(PropPlacementKind.HangarDoor);
        Assert.Equal(1500f - (size.Z * 0.5f) - Obstacles.SpawnAhead, door.At, 0.1f);
        Assert.Equal(RailSpace.GroundY(rail, 1500f), door.Offset.Y - door.Size.Y, 0.1f);
        Assert.True(door.Size.X > 10f, "wide enough for the screen box");
    }

    [Fact]
    public void ScatteredLandmarks_KeepClearOfOpenings()
    {
        RailPath rail = Arena.StraightRail();
        var level = new LevelFile { Rail = new RailData { ControlPoints = [new Vec3(0f, 8f, 0f), new Vec3(0f, 8f, -6000f)] } };
        level.Placements.ScatterZones.Add(new ScatterZone { WholeLevel = true, Seed = 3, Density = 3f, Kinds = [ScatterKind.Boulders, ScatterKind.Skyscrapers] });
        for (float at = 400f; at < 5000f; at += 300f)
        {
            level.Placements.Props.Add(new PropPlacement { Kind = PropPlacementKind.ShootGate, At = at, Y = 0.75f });
        }

        List<Prop> props = LevelBuilder.BuildProps(level, rail);
        Assert.Contains(props, p => p.Kind == PropKind.Boulder);
        Assert.DoesNotContain(props, p =>
            p.Kind is PropKind.Boulder or PropKind.Skyscraper or PropKind.Hill
            && level.Placements.Props.Any(g => MathF.Abs(p.RailDistance - g.At) < 40f)
            && MathF.Abs(p.Position.X) - (MathF.Max(p.Scale.X, p.Scale.Z) * 0.5f) < 12f);
    }

    [Fact]
    public void LavaPlumeZones_LayRowsOfVents_OutOfStep()
    {
        List<Wave> waves = LevelBuilder.LavaPlumeWaves(500f, 1500f, seed: 4, density: 1f);
        Assert.True(waves.Count >= 20);
        Assert.All(waves, w => Assert.Equal(EnemyKind.LavaPlume, w.Kind));
        Assert.True(waves.Select(w => w.Variant).Distinct().Count() > 5);
    }

    [Fact]
    public void Hangars_WidenTheRangePropsAreCheckedOver()
    {
        var field = new PropField([new Prop(PropKind.Hangar, 500f, new Vector3(0f, 0f, -500f), 0f, new Vector3(15f, 22f, 90f))]);
        Assert.True(field.MaxReach >= 45f);
        Assert.Equal(0f, new PropField([]).MaxReach);
    }

    // ---- Smart bombs ------------------------------------------------------------------------------------

    [Fact]
    public void SmartBomb_ClearsEnemyShots_WrecksEnemies_AndLeavesTheScenery()
    {
        (CombatWorld world, PlayerShip ship) = Arena7();
        var bombTank = new BombTank(new Vector3(0f, -8f + 1f, 80f));
        var gate = new ShootGate(new Vector3(0f, 0.75f, 150f), new Vector2(9f, 6.5f), cycles: false);
        world.Add(bombTank);
        world.Add(gate);
        Arena.Run(world, ship, 1);
        world.Projectiles.Spawn(new Projectile
        {
            Kind = ProjectileKind.EnemyBolt,
            Owner = ProjectileOwner.Enemy,
            Position = new Vector3(0f, 0f, 40f),
            Velocity = new Vector3(0f, 0f, -20f),
            Radius = 0.5f,
            Damage = 10f,
            Life = 3f,
        });

        int destroyed = world.DetonateSmartBomb(ship);

        Assert.True(destroyed >= 1);
        Assert.True(bombTank.IsDestroyed);
        Assert.DoesNotContain(world.Projectiles.Active.ToArray(), p => p.Owner == ProjectileOwner.Enemy);
        Assert.True(gate.IsActive);
        Assert.Equal(gate.Lock!.MaxHealth, gate.Lock.Health);
        Assert.Contains(world.Sounds.Requests, r => r.Sound == Sfx.SmartBomb);
    }

    [Fact]
    public void SmartBomb_OnlyDentsABoss()
    {
        (CombatWorld world, PlayerShip ship) = Arena7();
        var tank = new BombTank(new Vector3(0f, -7f, 600f));
        world.Add(tank);
        world.DetonateSmartBomb(ship);
        Assert.True(tank.IsActive, "out of reach");
        Assert.True(CombatWorld.SmartBombBossDamage < CombatWorld.SmartBombDamage);
    }

    // ---- Night and weather ------------------------------------------------------------------------------

    [Fact]
    public void Darkness_DimsTheSunAndTheSky()
    {
        var day = new EnvironmentData();
        var night = new EnvironmentData { Darkness = 0.7f };
        Assert.False(day.IsDark);
        Assert.True(night.IsDark);
        Assert.Equal(1f, day.LightBrightness);
        Assert.True(night.LightBrightness < 0.5f);

        HexColour.TryParse(day.EffectiveSky().Top, out Vector3 dayTop);
        HexColour.TryParse(night.EffectiveSky().Top, out Vector3 nightTop);
        Assert.True(nightTop.Length() < dayTop.Length() * 0.6f);
    }

    [Fact]
    public void Weather_ThickensWithIntensity_AndRainFallsFastest()
    {
        var light = new WeatherData { Kind = WeatherKind.Snow, Intensity = 0.1f };
        var heavy = new WeatherData { Kind = WeatherKind.Snow, Intensity = 1f };
        Assert.True(WeatherRenderer.ParticleCount(heavy) > WeatherRenderer.ParticleCount(light));
        Assert.True(WeatherRenderer.FallSpeed(WeatherKind.Rain) > WeatherRenderer.FallSpeed(WeatherKind.Snow));
        Assert.True(WeatherRenderer.BuildBlock(new WeatherData { Kind = WeatherKind.Rain }).VertexCount > 0);
    }

    [Fact]
    public void Lightning_FlashesThenThunders_OnlyInAStorm()
    {
        var storm = new WeatherRenderer(new WeatherData { Kind = WeatherKind.Rain, Lightning = true });
        var clear = new WeatherRenderer(null);
        bool flashed = false, thundered = false;
        for (int i = 0; i < 60 * 30; i++)
        {
            storm.Update(1f / 60f);
            clear.Update(1f / 60f);
            flashed |= storm.Flash > 0.5f;
            thundered |= storm.ThunderNow;
            Assert.Equal(0f, clear.Flash);
        }

        Assert.True(flashed);
        Assert.True(thundered);
    }

    [Fact]
    public void Skyscrapers_LightTheirWindows_AtNight()
    {
        static int Glowing(MeshData mesh)
        {
            int count = 0;
            for (int i = 9; i < mesh.Vertices.Length; i += MeshBuilder.FloatsPerVertex)
            {
                count += mesh.Vertices[i] == 0f ? 1 : 0;
            }

            return count;
        }

        MeshData day = LandmarkMeshes.Skyscraper(1, Palette.Hex(0x5A6270), Palette.Hex(0x8A92A0), night: false);
        MeshData night = LandmarkMeshes.Skyscraper(1, Palette.Hex(0x5A6270), Palette.Hex(0x8A92A0), night: true);
        Assert.Equal(day.VertexCount, night.VertexCount);
        Assert.True(Glowing(night) > Glowing(day) + 100);
    }

    [Fact]
    public void EveryObstacleKind_HasMeshesForEveryFrameItUses()
    {
        Assert.Equal(ShootGate.DoorFrames, EnemyMeshes.Frames(EnemyKind.ShootGate).Length);
        Assert.Equal(ShootGate.DoorFrames, EnemyMeshes.Frames(EnemyKind.CycleGate).Length);
        Assert.Equal(HangarDoor.DoorFrames, EnemyMeshes.Frames(EnemyKind.HangarDoor).Length);
        Assert.Equal(4 * Shutter.OpenSteps, EnemyMeshes.Frames(EnemyKind.Shutter).Length);
        Assert.Equal(LavaPlume.Frames + 2, EnemyMeshes.Frames(EnemyKind.LavaPlume).Length);
        Assert.Equal(3, EnemyMeshes.Frames(EnemyKind.ObstacleLock).Length);
    }

    // ---- The ship computer -----------------------------------------------------------------------------

    [Fact]
    public void VoiceClips_AreEmbedded_AndDecode()
    {
        Assert.Equal(5, GameSounds.VoiceClips.Count);
        foreach ((Sfx sound, string name) in GameSounds.VoiceClips)
        {
            PcmClip? clip = VoiceClips.Load(name);
            Assert.True(clip is not null, $"{sound}: {name}.wav missing");
            Assert.InRange(clip.Seconds, 0.5f, 3f);
            Assert.Contains(clip.Samples, s => Math.Abs((int)s) > 3000);
        }
    }

    [Fact]
    public void ReadWav_MixesStereoDown_AndRejectsJunk()
    {
        Assert.Null(VoiceClips.ReadWav([1, 2, 3]));
        Assert.Null(VoiceClips.ReadWav(new byte[100]));

        // A two-frame 16-bit stereo WAV: (1000, 3000), (-2000, 0).
        using var memory = new MemoryStream();
        using (var writer = new BinaryWriter(memory, System.Text.Encoding.ASCII, leaveOpen: true))
        {
            writer.Write("RIFF"u8);
            writer.Write(36 + 8);
            writer.Write("WAVEfmt "u8);
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)2);
            writer.Write(11025);
            writer.Write(11025 * 4);
            writer.Write((short)4);
            writer.Write((short)16);
            writer.Write("data"u8);
            writer.Write(8);
            writer.Write((short)1000);
            writer.Write((short)3000);
            writer.Write((short)-2000);
            writer.Write((short)0);
        }

        PcmClip? clip = VoiceClips.ReadWav(memory.ToArray());
        Assert.NotNull(clip);
        Assert.Equal(11025, clip.SampleRate);
        Assert.Equal([2000, -1000], clip.Samples);
    }

    [Fact]
    public void ShieldAlarm_AnnouncesCriticalDamage_Once_ThenRests()
    {
        var alarm = new ShieldAlarm();
        var sounds = new SoundQueue();
        var ship = new PlayerShip(new FlightTuning { InvulnerableSeconds = 0f });
        ship.ApplyHit(Vector2.Zero, 0f, ship.Tuning.MaxShield - 10f);
        for (int i = 0; i < 60 * 5; i++)
        {
            alarm.Update(1f / 60f, ship, sounds);
        }

        Assert.Equal(1, sounds.Requests.Count(r => r.Sound == Sfx.VoiceCriticalDamage));
        Assert.Contains(sounds.Requests, r => r.Sound == Sfx.AlarmCritical);
    }

    // ---- Validation -----------------------------------------------------------------------------------

    [Fact]
    public void Validator_CatchesBadArrows_DarknessAndGroundlessObstacles()
    {
        Campaign campaign = DefaultCampaign.Create();
        LevelFile neon = campaign.Levels[DefaultCampaign.NeonRainId];
        neon.Placements.Props.Add(new PropPlacement { Kind = PropPlacementKind.Shutter, At = 1000f, Variant = 7 });
        neon.Environment.Darkness = 1.5f;
        LevelFile veil = campaign.Levels[DefaultCampaign.VeilNebulaId];
        veil.Placements.Props.Add(new PropPlacement { Kind = PropPlacementKind.LavaPlume, At = 1000f });

        List<ValidationIssue> issues = CampaignValidator.Validate(campaign);
        Assert.Contains(issues, i => i.Severity == IssueSeverity.Error && i.Target.LevelId == neon.Id && i.Message.Contains("arrow"));
        Assert.Contains(issues, i => i.Severity == IssueSeverity.Error && i.Target.LevelId == neon.Id && i.Message.Contains("Darkness"));
        Assert.Contains(issues, i => i.Severity == IssueSeverity.Warning && i.Target.LevelId == veil.Id && i.Message.Contains("ground"));
    }

    // ---- The new levels, flown end to end ----------------------------------------------------------------

    [Theory]
    [InlineData(DefaultCampaign.NeonRainId)]
    [InlineData(DefaultCampaign.FrostfangMoonId)]
    [InlineData(DefaultCampaign.AshfallCraterId)]
    public void Round7Levels_FlyEndToEnd_ThroughEveryWaveAndObstacle(string id)
    {
        LevelFile file = DefaultCampaign.Create().Levels[id];
        LevelRuntime level = LevelBuilder.Build(file);
        var world = new CombatWorld(level.Rail, level.Props, level.Waves) { HasGround = level.HasGround };
        var ship = new PlayerShip(new FlightTuning { CruiseSpeed = file.Rail.BaseSpeed }) { GodMode = true };

        var kinds = new HashSet<EnemyKind>();
        for (int i = 0; i < 60 * 600 && ship.RailDistance < level.Goal; i++)
        {
            float ground = level.HasGround ? RailSpace.GroundY(level.Rail, ship.RailDistance) : float.NegativeInfinity;
            ship.Update(Arena.Step, FlightControls.None, ground);
            world.Update(Arena.Step, ship, (i & 7) == 0);
            foreach (Enemy enemy in world.Enemies)
            {
                kinds.Add(enemy.Kind);
            }
        }

        Assert.True(ship.RailDistance >= level.Goal, $"reached {ship.RailDistance:0} of {level.Goal:0}");
        Assert.Contains(EnemyKind.BombTank, kinds);
        Assert.Contains(kinds, EnemyKinds.IsObstacle);
    }
}
