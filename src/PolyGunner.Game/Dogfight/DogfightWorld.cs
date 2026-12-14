using System.Numerics;
using PolyGunner.Engine.Physics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Crew;
using PolyGunner.Game.Flight;
using PolyGunner.Game.Flow;

namespace PolyGunner.Game.Dogfight;

/// <summary>Who is in a dogfight and how they start.</summary>
public sealed record DogfightSetup
{
    /// <summary>The player's squad (lead and wingmates) and ship class.</summary>
    public SquadSetup Squad { get; init; } = SquadSetup.Default;

    /// <summary>
    /// Run health per wingmate (0..<see cref="Wingmate.MaxHealth"/>). A wingmate at 0 sits the fight out; one missing
    /// from the map flies at full health.
    /// </summary>
    public IReadOnlyDictionary<PilotId, int> WingmateHealth { get; init; } = new Dictionary<PilotId, int>();

    /// <summary>The rival aces, leader first.</summary>
    public IReadOnlyList<PilotId> Aces { get; init; } = EnemyAces.All;

    /// <summary>True over a planet (a ground to crash into), false in space.</summary>
    public bool HasGround { get; init; }

    /// <summary>Laser tier the player brings in.</summary>
    public LaserTier LaserTier { get; init; } = LaserTier.Single;

    public DogfightTuning Tuning { get; init; } = new();

    /// <summary>Random seed (AI decisions, shot spread, debris).</summary>
    public int Seed { get; init; } = 11;

    /// <summary>
    /// True for the Fangship fight: the <see cref="FangStation"/> sits at the middle, its guns are the target, and the
    /// aces join from its bays as the guns fall instead of starting in the air.
    /// </summary>
    public bool Station { get; init; }
}

/// <summary>
/// A squad-versus-squad dogfight in a bounded arena: the player's fighter (free flight with the rail ship's shield,
/// boost, barrel roll and lasers), wingmates and rival aces flown by <see cref="FighterBrain"/>, world-space lasers
/// that hit anyone on the other side, wrecks, explosions, and the automatic turn-around at the arena's edge.
/// Pure simulation: sounds go to <see cref="Sounds"/>, and what happened each step is in <see cref="Events"/>.
/// </summary>
/// <remarks>
/// The player's shield, boost meter, barrel roll, laser tier and crash-and-respawn timeline are a
/// <see cref="PlayerShip"/> (<see cref="Status"/>) whose rail position is simply ignored, so the HUD, alarms and engine
/// sound work exactly as on the rail.
/// </remarks>
public sealed class DogfightWorld
{
    private const float TrailInterval = 0.06f;
    private const float SoundRange = 380f;

    private readonly List<Fighter> _fighters = [];
    private readonly List<Fighter> _wingmates = [];
    private readonly List<Fighter> _aces = [];
    private readonly List<FighterBrain> _brains = [];
    private readonly List<DogfightShot> _shots = [];
    private readonly List<DogfightEvent> _events = [];
    private readonly List<Fighter> _benchedAces = [];
    private readonly Random _random;
    private readonly FighterHandling _aiHandling;
    private readonly Fighter? _stationGun;
    private int _acesJoined;
    private bool _victory;
    private float _trailTimer;
    private Fighter? _lastPlayerAttacker;

    /// <summary>Creates the fight with everyone in their starting positions.</summary>
    public DogfightWorld(DogfightSetup setup)
    {
        Setup = setup;
        Tuning = setup.Tuning;
        Arena = ArenaBounds.For(Tuning, setup.HasGround);
        _random = new Random(setup.Seed);
        Explosions = new ExplosionField(setup.Seed + 1);

        DogfightTuning t = Tuning;
        FlightTuning flight = ShipClasses.Flight(setup.Squad.ShipClass) with
        {
            CruiseSpeed = t.PlayerCruiseSpeed,
            BoostSpeed = t.PlayerBoostSpeed,
            BrakeSpeed = t.PlayerBrakeSpeed,
            CrashMaxSeconds = t.PlayerCrashSeconds,
            CrashBounces = 0,
            InvulnerableSeconds = t.PlayerInvulnerableSeconds,
        };
        Status = new PlayerShip(flight) { LaserTier = setup.LaserTier };
        Weapons = ShipClasses.Weapons(setup.Squad.ShipClass);
        Gun = new PlayerGun(Weapons);

        var playerHandling = new FighterHandling(t.PlayerTurnRate, t.PlayerPitchRate, t.MaxPitch, t.TurnBank,
            StickResponse: 9f, SpeedResponse: 40f, AutoLevel: t.PlayerAutoLevel);
        var aiHandling = new FighterHandling(t.AiTurnRate, t.AiPitchRate, t.MaxPitch, t.TurnBank);
        _aiHandling = aiHandling;
        if (setup.Station)
        {
            Station = new FangStation(Arena.Centre);
            _stationGun = new Fighter(FighterSide.Rivals, StationPilot, aiHandling, 1);
        }

        Player = new Fighter(FighterSide.Squad, setup.Squad.Lead, playerHandling, 1, isPlayer: true);
        _fighters.Add(Player);

        foreach (PilotId pilot in setup.Squad.Wingmates)
        {
            int health = setup.WingmateHealth.TryGetValue(pilot, out int h) ? h : Wingmate.MaxHealth;
            if (health <= 0)
            {
                continue; // shot out of an earlier level: sits this one out
            }

            var wingmate = new Fighter(FighterSide.Squad, pilot, aiHandling, health * t.WingmateHullPerHealth);
            _wingmates.Add(wingmate);
            _fighters.Add(wingmate);
            _brains.Add(new FighterBrain(wingmate, t, _random));
        }

        foreach (PilotId pilot in setup.Aces)
        {
            var ace = new Fighter(FighterSide.Rivals, pilot, aiHandling, t.AceHealth);
            if (Station is not null)
            {
                _benchedAces.Add(ace); // waits in the station's bays until enough guns fall
                continue;
            }

            _aces.Add(ace);
            _fighters.Add(ace);
            _brains.Add(new FighterBrain(ace, t, _random));
        }

        PlaceStart();
    }

    /// <summary>The pilot id the station's guns fire under (it has no lines on the radio).</summary>
    public static readonly PilotId StationPilot = new("fangship");

    /// <summary>The pilot id drones fly under.</summary>
    public static readonly PilotId DronePilot = new("drone");

    /// <summary>Drones launched per wave.</summary>
    public const int DronesPerWave = 3;

    /// <summary>At most this many drones fly at once.</summary>
    public const int MaxDrones = 6;

    public DogfightSetup Setup { get; }

    /// <summary>The Fangship, in a station fight; null otherwise.</summary>
    public FangStation? Station { get; }

    /// <summary>Aces still waiting in the station's bays.</summary>
    public IReadOnlyList<Fighter> BenchedAces => _benchedAces;

    /// <summary>True when the fight is won: every ace down, or in a station fight, every gun.</summary>
    public bool IsWon => Station is { } station ? station.IsDestroyed : AllAcesDown;

    /// <summary>Drones in the air.</summary>
    public int DronesFlying => _fighters.Count(f => f.IsDrone && f.IsFlying);

    public DogfightTuning Tuning { get; }

    public ArenaBounds Arena { get; }

    /// <summary>The player's shield, boost, barrel roll, laser tier and crash state.</summary>
    public PlayerShip Status { get; }

    public WeaponTuning Weapons { get; }

    public PlayerGun Gun { get; }

    /// <summary>The player's fighter.</summary>
    public Fighter Player { get; }

    /// <summary>Everyone: the player first, then wingmates, then aces.</summary>
    public IReadOnlyList<Fighter> Fighters => _fighters;

    /// <summary>The wingmates flying this fight (benched ones aren't here).</summary>
    public IReadOnlyList<Fighter> Wingmates => _wingmates;

    /// <summary>The rival aces.</summary>
    public IReadOnlyList<Fighter> Aces => _aces;

    /// <summary>The AI for each wingmate and ace.</summary>
    public IReadOnlyList<FighterBrain> Brains => _brains;

    public IReadOnlyList<DogfightShot> Shots => _shots;

    public ExplosionField Explosions { get; }

    /// <summary>Sounds requested this step.</summary>
    public SoundQueue Sounds { get; } = new();

    /// <summary>What happened during the last step.</summary>
    public IReadOnlyList<DogfightEvent> Events => _events;

    /// <summary>Seconds since the fight began.</summary>
    public float Time { get; private set; }

    /// <summary>True while the AI holds its fire for the opening pass.</summary>
    public bool HoldFire => Time < Tuning.HoldFireSeconds;

    /// <summary>True while the edge autopilot is turning the player round.</summary>
    public bool IsTurningAround { get; private set; }

    /// <summary>Seconds into the current turn-around.</summary>
    public float TurnAroundTime { get; private set; }

    /// <summary>Aces the player has shot down.</summary>
    public int PlayerKills { get; private set; }

    /// <summary>True once every ace has been shot down (falling counts).</summary>
    public bool AllAcesDown => _aces.All(a => !a.IsFlying);

    /// <summary>Aces still in the fight.</summary>
    public int AcesLeft => _aces.Count(a => a.IsFlying);

    /// <summary>The brain flying <paramref name="fighter"/>, or null for the player.</summary>
    public FighterBrain? BrainOf(Fighter fighter) => _brains.FirstOrDefault(b => b.Self == fighter);

    /// <summary>Aces currently hunting <paramref name="prey"/> from behind (on its tail).</summary>
    public IEnumerable<Fighter> OnTailOf(Fighter prey) =>
        _fighters.Where(f => f.Side != prey.Side && DogfightGeometry.IsOnTail(f, prey, Tuning.TailRange));

    /// <summary>Advances the fight one step.</summary>
    /// <param name="deltaSeconds">Step length.</param>
    /// <param name="controls">The player's flight input.</param>
    /// <param name="fireHeld">Whether fire is held.</param>
    public void Update(float deltaSeconds, in FlightControls controls, bool fireHeld)
    {
        _events.Clear();
        Time += deltaSeconds;

        UpdatePlayer(deltaSeconds, controls, fireHeld);
        UpdateAi(deltaSeconds);
        UpdateStation(deltaSeconds);
        UpdateTailing(deltaSeconds);
        UpdateShots(deltaSeconds);
        UpdateWrecks(deltaSeconds);
        SyncPlayerWithStatus();
        Explosions.Update(deltaSeconds);
    }

    /// <summary>Debug: takes the player's shield straight to zero (call after <see cref="Update"/>).</summary>
    /// <summary>The fight is won: the player can't be touched (no damage, no crash) and the wingmates can't be shot down.</summary>
    public void SecureVictory()
    {
        _victory = true;
        if (Station is { } station)
        {
            station.Tractor = TractorState.Idle;
            station.TractorTimer = float.MaxValue;
        }

        Status.GodMode = true;
        Status.IsUntouchable = true;
        foreach (Fighter wingmate in _wingmates)
        {
            wingmate.IsInvulnerable = true;
        }
    }

    public void ForceCrash()
    {
        Status.ForceCrash();
        SyncPlayerWithStatus();
    }

    /// <summary>How each squad wingmate comes out of the fight, for the level result (benched ones at 0).</summary>
    public IReadOnlyList<WingmateResult> WingmateResults() =>
    [
        .. Setup.Squad.Wingmates.Select(pilot =>
        {
            Fighter? fighter = _wingmates.FirstOrDefault(w => w.Pilot == pilot);
            if (fighter is null)
            {
                // Sat this one out after being shot down last time: back next mission.
                return new WingmateResult(pilot.ToString(), 0, 0, WingmateStatus.Resting);
            }

            int health = fighter.IsFlying ? (int)MathF.Ceiling(fighter.Health / (float)Tuning.WingmateHullPerHealth) : 0;
            health = Math.Clamp(health, 0, Wingmate.MaxHealth);
            return new WingmateResult(pilot.ToString(), health, fighter.Kills, WingmateResult.StatusFor(Wingmate.MaxHealth, health));
        }),
    ];

    // ---- The player -------------------------------------------------------------------------------------

    private void UpdatePlayer(float deltaSeconds, in FlightControls controls, bool fireHeld)
    {
        // Past the edge and still heading out: the autopilot takes over and brings the ship round.
        if (!IsTurningAround && Status.IsFlying && Player.IsFlying && Arena.IsLeaving(Player.Position, Player.Forward))
        {
            IsTurningAround = true;
            TurnAroundTime = 0f;
            _events.Add(new DogfightEvent(DogfightEventKind.TurnAroundStarted, Player));
        }

        // The status ship handles the boost meter, barrel roll, invulnerability and the crash timeline. Its box
        // movement is unused, so it gets no stick. A wreck that reaches the ground is told it hit.
        FlightControls statusControls = IsTurningAround ? FlightControls.None : controls with { Move = Vector2.Zero };
        bool wreckGrounded = Status.State == ShipState.Crashing && Arena.HasGround && Player.Position.Y <= Tuning.PlayerRadius + 0.1f;
        Status.Update(deltaSeconds, statusControls, wreckGrounded ? Status.Offset.Y + 10f : float.NegativeInfinity);

        if (Player.State == FighterState.Falling)
        {
            Player.Fly(deltaSeconds, default);
            Player.UpdateFall(deltaSeconds, Tuning.FallGravity, float.MaxValue, Arena.GroundY + Tuning.PlayerRadius);
            Gun.Update(deltaSeconds, false);
            return;
        }

        if (!Status.IsFlying || !Player.IsFlying)
        {
            Player.Fly(deltaSeconds, default);
            Gun.Update(deltaSeconds, false);
            return;
        }

        FighterInput input = IsTurningAround ? TurnAroundInput(deltaSeconds) : PlayerInput(controls);
        Player.Fly(deltaSeconds, input);
        Player.ExtraRoll = Status.BarrelRoll.Angle;

        if (Arena.HasGround && Player.Position.Y < Tuning.PlayerRadius)
        {
            ScrapeGround();
        }

        GunActions actions = Gun.Update(deltaSeconds, fireHeld && !IsTurningAround);
        FirePlayerGun(actions);
    }

    /// <summary>Stick and bank buttons to steering: up is nose up; holding a bank turns harder (or turns on its own).</summary>
    private FighterInput PlayerInput(in FlightControls controls)
    {
        int bank = Status.BankHold;
        float turn = controls.Move.X;
        float rate = 1f;
        if (bank != 0)
        {
            if (MathF.Abs(turn) < 0.1f)
            {
                turn = bank * Tuning.BankAloneTurn;
            }

            if (MathF.Sign(turn) == bank)
            {
                rate = Tuning.BankTurnMultiplier;
            }
        }

        float? roll = bank != 0 ? -bank * Tuning.HoldBank : null;
        return new FighterInput(turn, controls.Move.Y, Status.Speed, rate, roll);
    }

    /// <summary>The edge autopilot: a hard banked turn back toward the middle, then control returns.</summary>
    private FighterInput TurnAroundInput(float deltaSeconds)
    {
        TurnAroundTime += deltaSeconds;
        Vector3 inward = Arena.Inward(Player.Position);
        FighterInput input = DogfightGeometry.SteerToward(Player, inward, Status.Speed, Tuning.TurnAroundRateScale);
        input = input with { Bank = -input.Turn * Tuning.HoldBank };

        bool facingIn = Vector3.Dot(Player.Forward, inward) > 0.8f;
        if ((TurnAroundTime >= Tuning.TurnAroundSeconds && facingIn) || TurnAroundTime >= Tuning.TurnAroundMaxSeconds)
        {
            EndTurnAround();
        }

        return input;
    }

    private void EndTurnAround()
    {
        if (IsTurningAround)
        {
            IsTurningAround = false;
            _events.Add(new DogfightEvent(DogfightEventKind.TurnAroundEnded, Player));
        }
    }

    private void ScrapeGround()
    {
        Player.PullUp(0f, Tuning.PlayerRadius);
        if (Status.ApplyHit(Vector2.Zero, 0f, Tuning.GroundDamage))
        {
            Sounds.Play(Sfx.Bump);
            Explosions.Spark(Player.Position, Player.Velocity * 0.5f, 1.2f);
            _events.Add(new DogfightEvent(DogfightEventKind.Hit, Player));
        }
    }

    private void FirePlayerGun(GunActions actions)
    {
        if (actions.HasFlag(GunActions.ChargeStarted))
        {
            Sounds.Play(Sfx.ChargeUp);
        }

        if (actions.HasFlag(GunActions.ChargeReady))
        {
            Sounds.Play(Sfx.ChargeReady);
        }

        Vector3 aim = AimAssist(Player.Forward);
        Vector3 muzzle = Player.Position + (Player.Forward * Weapons.MuzzleForward);

        if (actions.HasFlag(GunActions.ChargeShot))
        {
            AddShot(muzzle, aim * (Player.Speed + Weapons.ChargeShotSpeed), DogfightShotKind.ChargeShot, FighterSide.Squad, Player,
                Tuning.ChargeShotDamage, Weapons.ChargeShotRadius, Weapons.ChargeShotLife);
            Sounds.Play(Sfx.ChargeShot);
        }

        if (!actions.HasFlag(GunActions.Laser))
        {
            return;
        }

        Vector3 right = Vector3.Cross(Player.Forward, Vector3.UnitY);
        right = right.LengthSquared() > 1e-6f ? Vector3.Normalize(right) : Vector3.UnitX;
        Vector3 velocity = aim * (Player.Speed + Weapons.LaserSpeed);
        float life = Tuning.PlayerLaserLife;

        switch (Status.LaserTier)
        {
            case LaserTier.Twin:
            case LaserTier.Hyper:
            {
                bool hyper = Status.LaserTier == LaserTier.Hyper;
                DogfightShotKind kind = hyper ? DogfightShotKind.HyperLaser : DogfightShotKind.Laser;
                float damage = hyper ? Weapons.HyperDamage : Weapons.TwinDamage;
                float radius = hyper ? Weapons.HyperRadius : Weapons.LaserRadius;
                Vector3 offset = right * Weapons.WingGunSpacing;
                AddShot(muzzle - offset, velocity, kind, FighterSide.Squad, Player, damage, radius, life);
                AddShot(muzzle + offset, velocity, kind, FighterSide.Squad, Player, damage, radius, life);
                Sounds.Play(hyper ? Sfx.LaserHyper : Sfx.LaserTwin);
                break;
            }

            default:
                AddShot(muzzle, velocity, DogfightShotKind.Laser, FighterSide.Squad, Player, Weapons.LaserDamage, Weapons.LaserRadius, life);
                Sounds.Play(Sfx.LaserSingle);
                break;
        }
    }

    /// <summary>Bends the player's shots a little toward an ace close to the nose, so 320×240 aiming isn't a chore.</summary>
    private Vector3 AimAssist(Vector3 forward)
    {
        float shotSpeed = Player.Speed + Weapons.LaserSpeed;
        Vector3? best = null;
        float bestAngle = Tuning.AimAssistCone;

        foreach (Fighter rival in _fighters)
        {
            if (rival.Side != FighterSide.Rivals || !rival.IsFlying || Vector3.DistanceSquared(rival.Position, Player.Position) > 320f * 320f)
            {
                continue;
            }

            Consider(DogfightGeometry.LeadPoint(Player.Position, shotSpeed, rival));
        }

        if (Station is { } station)
        {
            foreach (StationTurret turret in station.Turrets)
            {
                if (turret.IsUp && Vector3.DistanceSquared(turret.Position, Player.Position) < 320f * 320f)
                {
                    Consider(turret.Position);
                }
            }
        }

        void Consider(Vector3 point)
        {
            Vector3 toLead = point - Player.Position;
            if (toLead.LengthSquared() < 1e-4f)
            {
                return;
            }

            Vector3 direction = Vector3.Normalize(toLead);
            float angle = DogfightGeometry.AngleBetween(forward, direction);
            if (angle < bestAngle)
            {
                bestAngle = angle;
                best = direction;
            }
        }

        return best is { } goal ? DogfightGeometry.RotateToward(forward, goal, Tuning.AimAssistMax) : forward;
    }

    /// <summary>Puts the player back in after a crash: away from the aces, pointing into the arena.</summary>
    private void RespawnPlayer()
    {
        Vector3 centre = Arena.Centre;
        Vector3 bestPoint = centre;
        float bestDistance = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            float angle = i * MathF.Tau / 8f;
            Vector3 point = centre + new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle)) * (Arena.Radius * 0.5f);
            float nearest = _aces.Where(a => a.IsFlying).Select(a => Vector3.Distance(a.Position, point)).DefaultIfEmpty(float.MaxValue).Min();
            if (nearest > bestDistance)
            {
                bestDistance = nearest;
                bestPoint = point;
            }
        }

        if (Station is not null)
        {
            bestPoint = centre + (Vector3.Normalize(bestPoint - centre) * Arena.Radius * 0.6f); // well clear of its guns
        }

        (float heading, _) = Fighter.AnglesOf(centre - bestPoint);
        Player.Place(bestPoint, heading, 0f, Status.Speed);
        Gun.Reset();
        IsTurningAround = false;
        _events.Add(new DogfightEvent(DogfightEventKind.Respawned, Player));
    }

    /// <summary>Reacts to the status ship's crash timeline: going down, blowing up, coming back.</summary>
    private void SyncPlayerWithStatus()
    {
        ShipEvents events = Status.Events;
        if (events.HasFlag(ShipEvents.Crashed) && Player.IsFlying)
        {
            Player.BeginFall();
            EndTurnAround();
            Explosions.Explode(Player.Position, Player.Velocity * 0.6f, 1f);
            Sounds.Play(Sfx.Crash);
            _events.Add(new DogfightEvent(DogfightEventKind.Downed, Player, _lastPlayerAttacker));
        }

        if (events.HasFlag(ShipEvents.Exploded) && Player.State != FighterState.Destroyed)
        {
            Explosions.Explode(Player.Position, Player.Velocity * 0.3f, 4f);
            Sounds.Play(Sfx.ExplosionLarge);
            Sounds.Play(Sfx.Crash, 0.8f, 0.7f);
            Player.Destroy();
        }

        if (events.HasFlag(ShipEvents.Respawned) && !Player.IsFlying)
        {
            RespawnPlayer();
        }
    }

    // ---- AI ---------------------------------------------------------------------------------------------

    private void UpdateAi(float deltaSeconds)
    {
        foreach (FighterBrain brain in _brains)
        {
            Fighter fighter = brain.Self;
            if (!fighter.IsFlying)
            {
                fighter.Fly(deltaSeconds, default);
                continue;
            }

            int acesOnPlayer = fighter.Side == FighterSide.Rivals
                ? _brains.Count(b => b != brain && b.Self.Side == FighterSide.Rivals && b.Self.IsFlying && b.Target == Player)
                : 0;

            FighterInput input = brain.Think(deltaSeconds, _fighters, Arena, acesOnPlayer, HoldFire, out Vector3? fire);
            fighter.Fly(deltaSeconds, input);

            if (fire is { } direction)
            {
                bool rival = fighter.Side == FighterSide.Rivals;
                AddShot(fighter.Position + (direction * 2f), direction * brain.ShotSpeed, rival ? DogfightShotKind.RivalLaser : DogfightShotKind.AllyLaser,
                    fighter.Side, fighter, 1, Tuning.AiShotRadius, Tuning.AiShotLife);
                PlayAt(rival ? Sfx.EnemyShot : Sfx.AllyLaser, fighter.Position, rival ? 0.8f : 0.6f);
            }
        }
    }

    // ---- Shots ------------------------------------------------------------------------------------------

    private void AddShot(Vector3 position, Vector3 velocity, DogfightShotKind kind, FighterSide side, Fighter owner, float damage, float radius, float life) =>
        _shots.Add(new DogfightShot
        {
            Position = position,
            Velocity = velocity,
            Kind = kind,
            Side = side,
            Owner = owner,
            Damage = damage,
            Radius = radius,
            Life = life,
        });

    private void UpdateShots(float deltaSeconds)
    {
        for (int i = _shots.Count - 1; i >= 0; i--)
        {
            DogfightShot shot = _shots[i];
            shot.Age += deltaSeconds;
            if (shot.Age >= shot.Life)
            {
                _shots.RemoveAt(i);
                continue;
            }

            if (shot.Kind == DogfightShotKind.ChargeShot)
            {
                Home(ref shot, deltaSeconds);
            }

            Vector3 start = shot.Position;
            Vector3 end = start + (shot.Velocity * deltaSeconds);
            if (Strike(shot, start, end))
            {
                _shots.RemoveAt(i);
                continue;
            }

            if (Arena.HasGround && end.Y < 0f)
            {
                Explosions.Spark(end with { Y = 0.2f }, Vector3.Zero, 0.6f);
                _shots.RemoveAt(i);
                continue;
            }

            shot.Position = end;
            _shots[i] = shot;
        }
    }

    /// <summary>Tests a shot's path this step against everyone on the other side. Returns true if it was used up.</summary>
    private bool Strike(in DogfightShot shot, Vector3 start, Vector3 end)
    {
        if (Station is { } station && StrikeStation(station, shot, start, end))
        {
            return true;
        }

        foreach (Fighter fighter in _fighters)
        {
            if (fighter.Side == shot.Side || !fighter.IsFlying)
            {
                continue;
            }

            if (fighter.IsPlayer)
            {
                if (!Status.IsFlying)
                {
                    continue;
                }

                float reach = shot.Radius + Tuning.PlayerRadius;
                if (Status.IsDeflecting && Collision.SegmentVsSphere(start, end, fighter.Position, reach + Weapons.DeflectReach))
                {
                    Sounds.Play(Sfx.Deflect);
                    Explosions.Spark(end, fighter.Velocity, 0.7f);
                    _events.Add(new DogfightEvent(DogfightEventKind.Deflected, Player, shot.Owner));
                    return true;
                }

                if (Collision.SegmentVsSphere(start, end, fighter.Position, reach))
                {
                    HitPlayer(shot);
                    return true;
                }

                continue;
            }

            if (Collision.SegmentVsSphere(start, end, fighter.Position, shot.Radius + Tuning.FighterRadius))
            {
                HitFighter(fighter, shot);
                return true;
            }
        }

        return false;
    }

    private void HitPlayer(in DogfightShot shot)
    {
        Explosions.Spark(Player.Position, Player.Velocity, 0.9f);
        if (!Status.ApplyHit(Vector2.Zero, 0f, Tuning.RivalShotDamage))
        {
            return; // invulnerable: the bolt still pops on the shield
        }

        _lastPlayerAttacker = shot.Owner;
        Sounds.Play(Sfx.PlayerHit);
        if (Status.IsFlying)
        {
            _events.Add(new DogfightEvent(DogfightEventKind.Hit, Player, shot.Owner));
        }
    }

    /// <summary>Counts how long each squad wingmate has had a rival on its tail (drains away once it shakes them).</summary>
    private void UpdateTailing(float deltaSeconds)
    {
        foreach (Fighter wingmate in _wingmates)
        {
            bool tailed = _fighters.Any(f => f.Side != wingmate.Side && f.State == FighterState.Flying &&
                                            DogfightGeometry.IsOnTail(f, wingmate, Tuning.TailRange));
            wingmate.TailedSeconds = tailed
                ? wingmate.TailedSeconds + deltaSeconds
                : MathF.Max(0f, wingmate.TailedSeconds - (deltaSeconds * 2f));
        }
    }

    private void HitFighter(Fighter fighter, in DogfightShot shot)
    {
        // A wingmate who has only just picked up a chaser is safe for a moment: the bolt pops on its shield.
        if (fighter.Side != FighterSide.Rivals && !fighter.IsPlayer && fighter.TailedSeconds < Tuning.ChaseGraceSeconds)
        {
            Explosions.Spark(fighter.Position, fighter.Velocity * 0.8f, 0.5f);
            return;
        }

        bool downed = fighter.TakeHit(shot.Damage, shot.Owner);
        Explosions.Spark(fighter.Position, fighter.Velocity * 0.8f, 0.8f);
        PlayAt(fighter.Side == FighterSide.Rivals ? Sfx.EnemyHit : Sfx.AllyHit, fighter.Position);

        if (!downed)
        {
            _events.Add(new DogfightEvent(DogfightEventKind.Hit, fighter, shot.Owner));
            return;
        }

        shot.Owner.Kills++;
        if (shot.Owner.IsPlayer)
        {
            PlayerKills++;
        }

        Explosions.Explode(fighter.Position, fighter.Velocity * 0.6f, 1.2f);
        PlayAt(Sfx.ExplosionSmall, fighter.Position);
        _events.Add(new DogfightEvent(DogfightEventKind.Downed, fighter, shot.Owner));
    }

    /// <summary>Charge shots curve toward the ace nearest their line of flight.</summary>
    private void Home(ref DogfightShot shot, float deltaSeconds)
    {
        float speed = shot.Velocity.Length();
        if (speed < 1e-3f)
        {
            return;
        }

        Vector3 heading = shot.Velocity / speed;
        Vector3? goal = null;
        float bestAngle = Tuning.ChargeHomingCone;
        IEnumerable<Vector3> targets = _fighters.Where(f => f.Side == FighterSide.Rivals && f.IsFlying).Select(f => f.Position);
        if (Station is { } station)
        {
            targets = targets.Concat(station.Turrets.Where(t => t.IsUp).Select(t => t.Position));
        }

        foreach (Vector3 target in targets)
        {
            Vector3 toAce = target - shot.Position;
            if (toAce.LengthSquared() < 1e-4f)
            {
                continue;
            }

            Vector3 direction = Vector3.Normalize(toAce);
            float angle = DogfightGeometry.AngleBetween(heading, direction);
            if (angle < bestAngle)
            {
                bestAngle = angle;
                goal = direction;
            }
        }

        if (goal is { } g)
        {
            shot.Velocity = DogfightGeometry.RotateToward(heading, g, Tuning.ChargeHomingRate * deltaSeconds) * speed;
        }
    }

    // ---- Wrecks -----------------------------------------------------------------------------------------

    private void UpdateWrecks(float deltaSeconds)
    {
        _trailTimer -= deltaSeconds;
        bool trail = _trailTimer <= 0f;
        if (trail)
        {
            _trailTimer = TrailInterval;
        }

        float floor = Arena.HasGround ? 0.5f : float.NegativeInfinity;
        foreach (Fighter fighter in _fighters)
        {
            if (fighter.State != FighterState.Falling)
            {
                continue;
            }

            Vector3 velocity = fighter.Velocity;
            if (trail)
            {
                Explosions.Spark(fighter.Position, velocity * 0.5f, 0.7f);
            }

            if (!fighter.IsPlayer && fighter.UpdateFall(deltaSeconds, Tuning.FallGravity, Tuning.FallSeconds, floor))
            {
                Explosions.Explode(fighter.Position, velocity * 0.4f, 3f);
                PlayAt(Sfx.ExplosionLarge, fighter.Position);
                _events.Add(new DogfightEvent(DogfightEventKind.Destroyed, fighter));
            }
        }
    }

    // ---- The Fangship -------------------------------------------------------------------------------------

    /// <summary>Debug and tests: knocks out the next gun as if the player shot it.</summary>
    public void KnockOutTurret()
    {
        if (Station?.Turrets.FirstOrDefault(t => t.IsUp) is { } turret)
        {
            Station.Destroy(turret);
            OnTurretDown(turret, Player);
        }
    }

    private void UpdateStation(float deltaSeconds)
    {
        if (Station is not { } station)
        {
            return;
        }

        station.Update(deltaSeconds);
        if (station.IsDestroyed)
        {
            return;
        }

        FireTurrets(station);
        LaunchDrones(station, deltaSeconds);
        UpdateTractor(station, deltaSeconds);
        KeepClearOfStation(station);
    }

    /// <summary>Each gun fires at the nearest of the squad it can see, the lead most of all.</summary>
    private void FireTurrets(FangStation station)
    {
        if (HoldFire || _victory || _stationGun is null)
        {
            return;
        }

        const float range = 260f;
        foreach (StationTurret turret in station.Turrets)
        {
            if (!turret.IsUp || turret.Cooldown > 0f)
            {
                continue;
            }

            Fighter? target = null;
            float best = float.MaxValue;
            foreach (Fighter fighter in _fighters)
            {
                if (fighter.Side != FighterSide.Squad || !fighter.IsFlying || (fighter.IsPlayer && !Status.IsFlying))
                {
                    continue;
                }

                Vector3 offset = fighter.Position - turret.Position;
                float distance = offset.Length();
                if (distance > range || distance < 1f || Vector3.Dot(offset / distance, turret.Facing) < 0.05f)
                {
                    continue;
                }

                float score = fighter.IsPlayer ? distance * 0.6f : distance;
                if (score < best)
                {
                    best = score;
                    target = fighter;
                }
            }

            if (target is null)
            {
                turret.Cooldown = 0.5f;
                continue;
            }

            float shotSpeed = Tuning.AiShotSpeed * 0.85f;
            Vector3 muzzle = turret.Position + (turret.Facing * 5f);
            Vector3 aim = DogfightGeometry.LeadPoint(muzzle, shotSpeed, target) - muzzle;
            aim = Vector3.Normalize(aim + new Vector3(_random.NextSingle() - 0.5f, _random.NextSingle() - 0.5f, _random.NextSingle() - 0.5f) * 0.012f * aim.Length());
            AddShot(muzzle, aim * shotSpeed, DogfightShotKind.RivalLaser, FighterSide.Rivals, _stationGun, 1, Tuning.AiShotRadius * 1.3f, Tuning.AiShotLife);
            PlayAt(Sfx.PlasmaShot, turret.Position, 0.7f);
            turret.Cooldown = 2.4f + (_random.NextSingle() * 1.6f);
        }
    }

    /// <summary>Every so often a wave of drones pours out of the bay nearest the lead.</summary>
    private void LaunchDrones(FangStation station, float deltaSeconds)
    {
        if (_victory || HoldFire)
        {
            return;
        }

        station.DroneTimer -= deltaSeconds;
        if (station.DroneTimer > 0f)
        {
            return;
        }

        station.DroneTimer = FangStation.DroneInterval;
        int count = Math.Min(DronesPerWave, MaxDrones - DronesFlying);
        if (count <= 0)
        {
            return;
        }

        Vector3 bay = station.Bay(Player.Position);
        (float heading, _) = Fighter.AnglesOf(Player.Position - bay);
        for (int i = 0; i < count; i++)
        {
            var drone = new Fighter(FighterSide.Rivals, DronePilot, _aiHandling, Tuning.DroneHealth) { IsDrone = true };
            drone.Place(bay + new Vector3((i - 1) * 7f, (i % 2) * 4f, 0f), heading + ((i - 1) * 0.3f), 0f, Tuning.AiCruiseSpeed);
            _fighters.Add(drone);
            var brain = new FighterBrain(drone, Tuning, _random);
            brain.Scramble(1.2f, (i - 1) * 0.6f, 0.2f);
            _brains.Add(brain);
        }

        Sounds.Play(Sfx.HatchOpen, 0.8f);
        _events.Add(new DogfightEvent(DogfightEventKind.DronesLaunched, Player));
    }

    /// <summary>
    /// The tractor beam: the hub glows, the beam locks on, and after a grace moment reels the lead into the hub unless
    /// they boost free.
    /// </summary>
    private void UpdateTractor(FangStation station, float deltaSeconds)
    {
        bool playerFree = Status.IsFlying && Player.IsFlying && !IsTurningAround;
        float range = Vector3.Distance(Player.Position, station.Centre);
        switch (station.Tractor)
        {
            case TractorState.Idle:
                station.TractorTimer -= deltaSeconds;
                if (station.TractorTimer <= 0f && playerFree && !HoldFire && range < FangStation.TractorRange && Status.BoostMode != BoostMode.Boost)
                {
                    station.Tractor = TractorState.Charging;
                    station.TractorTimer = 0f;
                    Sounds.Play(Sfx.BossWarning, 0.8f);
                }
                else if (station.TractorTimer <= 0f)
                {
                    station.TractorTimer = 2f; // out of reach: try again shortly
                }

                break;

            case TractorState.Charging:
                station.TractorTimer += deltaSeconds;
                if (!playerFree || range > FangStation.TractorRange * 1.1f)
                {
                    ReleaseTractor(station, 6f);
                }
                else if (station.TractorTimer >= FangStation.TractorChargeSeconds)
                {
                    station.Tractor = TractorState.Locked;
                    station.TractorTimer = 0f;
                    Sounds.Play(Sfx.BeamFire);
                    _events.Add(new DogfightEvent(DogfightEventKind.TractorLocked, Player));
                }

                break;

            case TractorState.Locked:
                station.TractorTimer += deltaSeconds;
                if (!playerFree)
                {
                    ReleaseTractor(station, FangStation.TractorInterval);
                    break;
                }

                if (Status.BoostMode == BoostMode.Boost)
                {
                    ReleaseTractor(station, FangStation.TractorInterval);
                    Explosions.Spark(Player.Position, Player.Velocity * 0.5f, 1f);
                    _events.Add(new DogfightEvent(DogfightEventKind.TractorBroken, Player));
                    break;
                }

                if (station.TractorTimer < FangStation.TractorGraceSeconds)
                {
                    break; // latched but not pulling yet: the moment to boost
                }

                Vector3 inward = station.Centre - Player.Position;
                if (inward.LengthSquared() > 1e-3f)
                {
                    Player.Position += Vector3.Normalize(inward) * FangStation.TractorPullSpeed * deltaSeconds;
                }

                if (station.SurfaceDistance(Player.Position, out Vector3 outward) < Tuning.PlayerRadius + 2f)
                {
                    Player.Position = station.Centre + (outward * (FangStation.HubRadius + 40f));
                    (float heading, float pitch) = Fighter.AnglesOf(outward);
                    Player.Place(Player.Position, heading, Math.Clamp(pitch, -0.5f, 0.5f), Status.Speed);
                    Status.ApplyHit(Vector2.Zero, 0f, FangStation.TractorDamage);
                    Explosions.Explode(Player.Position - (outward * 20f), Vector3.Zero, 2f);
                    Sounds.Play(Sfx.Crash);
                    _lastPlayerAttacker = _stationGun;
                    ReleaseTractor(station, FangStation.TractorInterval);
                    _events.Add(new DogfightEvent(DogfightEventKind.TractorSlammed, Player, _stationGun));
                }

                break;
        }
    }

    private static void ReleaseTractor(FangStation station, float nextIn)
    {
        station.Tractor = TractorState.Idle;
        station.TractorTimer = nextIn;
    }

    /// <summary>Nobody flies through the station: the lead bounces off (and takes a knock), the AI slides round.</summary>
    private void KeepClearOfStation(FangStation station)
    {
        foreach (Fighter fighter in _fighters)
        {
            if (!fighter.IsFlying)
            {
                continue;
            }

            float clearance = fighter.IsPlayer ? Tuning.PlayerRadius : 4f;
            float distance = station.SurfaceDistance(fighter.Position, out Vector3 outward);
            if (distance >= clearance)
            {
                continue;
            }

            fighter.Position += outward * (clearance - distance + 0.5f);
            if (!fighter.IsPlayer)
            {
                continue;
            }

            // The lead glances off: turned to fly away from the hull (mirrored off it), and kicked up or down out of the
            // ring's plane, so it can't grind along the hull or ping-pong between the hub and the ring.
            Vector3 forward = fighter.Forward;
            float into = Vector3.Dot(forward, outward);
            if (into < 0.2f)
            {
                float side = fighter.Position.Y >= station.Centre.Y ? 1f : -1f;
                Vector3 bounced = Vector3.Normalize(forward - (outward * (into - 0.35f) * 2f) + (Vector3.UnitY * side * 0.9f));
                (float heading, float pitch) = Fighter.AnglesOf(bounced);
                fighter.Place(fighter.Position, heading, Math.Clamp(pitch, -Tuning.MaxPitch, Tuning.MaxPitch), fighter.Speed);
            }

            if (Status.ApplyHit(Vector2.Zero, 0f, Tuning.GroundDamage))
            {
                Sounds.Play(Sfx.Bump);
                Explosions.Spark(fighter.Position, outward * 10f, 1.2f);
                _events.Add(new DogfightEvent(DogfightEventKind.Hit, Player));
            }
        }
    }

    /// <summary>A shot meeting the station: a gun takes the damage; the hull just eats it.</summary>
    private bool StrikeStation(FangStation station, in DogfightShot shot, Vector3 start, Vector3 end)
    {
        if (shot.Side == FighterSide.Squad && station.TurretOnPath(start, end, shot.Radius) is { } turret)
        {
            bool down = station.Damage(turret, shot.Damage);
            Explosions.Spark(end, Vector3.Zero, 0.8f);
            PlayAt(Sfx.EnemyHit, turret.Position);
            if (down)
            {
                OnTurretDown(turret, shot.Owner);
            }

            return true;
        }

        if (station.IsInside(end, shot.Radius))
        {
            Explosions.Spark(end, Vector3.Zero, 0.5f);
            return true;
        }

        return false;
    }

    private void OnTurretDown(StationTurret turret, Fighter shooter)
    {
        Explosions.Explode(turret.Position, turret.Facing * 6f, 2.2f);
        PlayAt(Sfx.ExplosionLarge, turret.Position);
        if (shooter.IsPlayer)
        {
            PlayerKills++;
        }

        _events.Add(new DogfightEvent(DogfightEventKind.TurretDown, shooter));

        if (Station!.IsDestroyed)
        {
            BlowUpStation(Station);
            return;
        }

        // The aces scramble from the bays as the guns fall.
        while (_benchedAces.Count > 0 && _acesJoined < FangStation.AceJoinAt.Length && Station.TurretsDown >= FangStation.AceJoinAt[_acesJoined])
        {
            Fighter ace = _benchedAces[0];
            _benchedAces.RemoveAt(0);
            Vector3 bay = Station.Bay(Player.Position) + new Vector3(0f, 10f * _acesJoined, 0f);
            (float heading, _) = Fighter.AnglesOf(bay - Station.Centre);
            ace.Place(bay, heading, 0f, Tuning.AiCruiseSpeed);
            _aces.Add(ace);
            _fighters.Add(ace);
            var brain = new FighterBrain(ace, Tuning, _random);
            brain.Scramble(Tuning.AceScrambleSeconds, (_acesJoined % 2 == 0) ? 0.6f : -0.6f, 0.4f);
            _brains.Add(brain);
            _acesJoined++;
            _events.Add(new DogfightEvent(DogfightEventKind.AceJoined, ace));
        }
    }

    /// <summary>The last gun goes: the station goes up in a chain of blasts and its tractor dies.</summary>
    private void BlowUpStation(FangStation station)
    {
        ReleaseTractor(station, float.MaxValue);
        for (int i = 0; i < 8; i++)
        {
            float angle = i * MathF.Tau / 8f;
            Vector3 point = station.Centre + (new Vector3(MathF.Sin(angle), (i % 3) - 1f, MathF.Cos(angle)) * (i % 2 == 0 ? FangStation.RingRadius : FangStation.HubRadius));
            Explosions.Explode(point, Vector3.Zero, 4f);
        }

        Sounds.Play(Sfx.BossExplosion);
        _events.Add(new DogfightEvent(DogfightEventKind.StationDown, Player));
    }

    // ---- Placement and sound ------------------------------------------------------------------------------

    /// <summary>The two squads start facing each other across the middle, the squad to the south.</summary>
    private void PlaceStart()
    {
        Vector3 centre = Arena.Centre;
        float gap = Arena.Radius * 0.4f;
        Vector3[] squadSlots = [new(-24f, 0f, 14f), new(24f, 0f, 14f), new(0f, 6f, 30f)];
        Vector3[] aceSlots = [new(0f, 0f, 0f), new(-26f, 4f, -16f), new(26f, -4f, -16f), new(0f, 8f, -32f)];

        if (Station is not null)
        {
            gap = Arena.Radius * 0.55f; // the station fills the middle: start well out, nose toward it
        }

        Player.Place(centre + new Vector3(0f, 0f, gap), 0f, 0f, Tuning.PlayerCruiseSpeed);
        for (int i = 0; i < _wingmates.Count; i++)
        {
            _wingmates[i].Place(centre + new Vector3(0f, 0f, gap) + squadSlots[i % squadSlots.Length], 0f, 0f, Tuning.AiCruiseSpeed);
        }

        // The aces fly toward +Z, so their wingmen trail at more negative Z.
        for (int i = 0; i < _aces.Count; i++)
        {
            Vector3 slot = aceSlots[i % aceSlots.Length] + new Vector3(0f, 0f, -40f * (i / aceSlots.Length));
            _aces[i].Place(centre + new Vector3(0f, 0f, -gap) + slot, MathF.PI, 0f, Tuning.AiCruiseSpeed);
        }

        // Fang Squadron scrambles the moment the fight starts: each ace breaks a different way (climb, dive, hard
        // left, hard right) instead of flying in formation into the squad's guns.
        (float Turn, float Climb)[] breaks = [(0.35f, 1f), (-1f, 0.2f), (1f, -0.2f), (-0.35f, -0.8f)];
        int index = 0;
        foreach (FighterBrain brain in _brains.Where(b => b.Self.Side == FighterSide.Rivals))
        {
            (float turn, float climb) = breaks[index % breaks.Length];
            brain.Scramble(Tuning.AceScrambleSeconds + (0.25f * index), turn, climb);
            index++;
        }
    }

    /// <summary>Plays a sound quieter the further it is from the player; inaudible ones are skipped.</summary>
    private void PlayAt(Sfx sound, Vector3 where, float volume = 1f)
    {
        float distance = Vector3.Distance(where, Player.Position);
        float gain = volume * Math.Clamp(1f - (distance / SoundRange), 0f, 1f);
        if (gain > 0.06f)
        {
            Sounds.Play(sound, gain);
        }
    }
}
