using System.Numerics;
using PolyGunner.Game.Crew;
using PolyGunner.Game.Dogfight;
using PolyGunner.Game.Flight;

namespace PolyGunner.Tests.Dogfight;

public class FangStationTests
{
    private static DogfightWorld StationFight(DogfightTuning? tuning = null) => new(new DogfightSetup
    {
        Tuning = tuning ?? new DogfightTuning(),
        Aces = EnemyAces.All,
        Station = true,
    });

    [Fact]
    public void StationFight_StartsWithTenVents_AndTheAcesAboard()
    {
        DogfightWorld world = StationFight();

        Assert.NotNull(world.Station);
        Assert.Equal(FangStation.VentCount, world.Station!.VentsLeft);
        Assert.Empty(world.Aces);
        Assert.Equal(EnemyAces.All.Count, world.BenchedAces.Count);
        Assert.False(world.IsWon);
        Assert.False(world.Station.IsInside(world.Player.Position, 20f));
    }

    [Fact]
    public void AcesJoin_AsVentsFall()
    {
        DogfightWorld world = StationFight();
        int[] expected = [0, 1, 1, 2, 2, 3, 3, 4, 4, 4];
        for (int down = 1; down <= FangStation.VentCount; down++)
        {
            world.KnockOutVent();
            Assert.Equal(expected[down - 1], world.Aces.Count);
        }

        Assert.True(world.Station!.IsDestroyed);
        Assert.True(world.IsWon);
    }

    [Fact]
    public void ShootingAVent_DamagesIt()
    {
        DogfightWorld world = StationFight(new DogfightTuning { HoldFireSeconds = 100f });
        FangStation station = world.Station!;
        world.Update(Fight.Step, default, false);
        StationVent vent = station.Vents[0];

        // Sit just outside the vent, nose on it, and fire.
        Vector3 from = vent.Position + (vent.Facing * 40f);
        (float heading, float pitch) = Fighter.AnglesOf(vent.Position - from);
        int before = vent.Health;
        Fight.Run(world, 1.5f, default, Fight.Tapping, () =>
        {
            world.Player.Place(from, heading, pitch, 0f);
        });

        Assert.True(vent.Health < before);
    }

    [Fact]
    public void Vents_NeverFire_OnlyTheDronesAndAcesDo()
    {
        DogfightWorld world = StationFight(new DogfightTuning { HoldFireSeconds = 0f });
        FangStation station = world.Station!;
        Fight.ParkWingmates(world);
        station.TractorTimer = float.MaxValue;
        station.DroneTimer = float.MaxValue;
        StationVent vent = station.Vents[0];
        Vector3 spot = vent.Position + (vent.Facing * 120f);

        int rivalShots = 0;
        Fight.Run(world, 10f, default, null, () =>
        {
            world.Player.Place(spot, 0f, 0f, 0f);
            rivalShots += world.Shots.Count(s => s.Side == FighterSide.Rivals && s.Age < 0.02f);
        });

        Assert.Equal(0, rivalShots);
    }
    [Fact]
    public void TractorBeam_LocksOn_AndBoostingBreaksIt()
    {
        DogfightWorld world = StationFight(new DogfightTuning { HoldFireSeconds = 0f });
        FangStation station = world.Station!;
        station.TractorTimer = 0f;
        Vector3 spot = station.Centre + new Vector3(0f, 80f, 150f);
        world.Player.Place(spot, MathF.PI, 0f, 30f);

        // Hold still in range until it locks.
        Fight.Run(world, FangStation.TractorChargeSeconds + 0.2f, default, null, () => world.Player.Place(spot, MathF.PI, 0f, 30f));
        Assert.Equal(TractorState.Locked, station.Tractor);

        // Boost: free.
        bool broke = false;
        Fight.Run(world, 0.5f, new FlightControls { Boost = true }, null,
            () => broke |= world.Events.Any(e => e.Kind == DogfightEventKind.TractorBroken));
        Assert.True(broke);
        Assert.Equal(TractorState.Idle, station.Tractor);
    }

    [Fact]
    public void TractorBeam_ReelsYouIn_AndSlamsYouIntoTheHub()
    {
        DogfightWorld world = StationFight(new DogfightTuning { HoldFireSeconds = 0f });
        FangStation station = world.Station!;
        Fight.ParkWingmates(world);
        station.TractorTimer = 0f;
        world.Player.Place(station.Centre + new Vector3(0f, 60f, 120f), 0f, 0f, 20f);

        bool slammed = false;
        float shieldBefore = world.Status.Shield;
        Fight.Run(world, 10f, default, null, () => slammed |= world.Events.Any(e => e.Kind == DogfightEventKind.TractorSlammed));

        Assert.True(slammed);
        Assert.True(world.Status.Shield <= shieldBefore - FangStation.TractorDamage + 0.01f || world.Status.Crashes > 0);
        Assert.False(station.IsInside(world.Player.Position));
    }

    [Fact]
    public void Drones_Launch_OnATimer()
    {
        DogfightWorld world = StationFight(new DogfightTuning { HoldFireSeconds = 0f });
        world.Station!.DroneTimer = 0.1f;
        Fight.Run(world, 0.5f);

        Assert.Equal(DogfightWorld.DronesPerWave, world.DronesFlying);
        Assert.All(world.Fighters.Where(f => f.IsDrone), d => Assert.Equal(FighterSide.Rivals, d.Side));
    }

    [Fact]
    public void FlyingIntoTheStation_BouncesOff_InsteadOfGrinding()
    {
        DogfightWorld world = StationFight(new DogfightTuning { HoldFireSeconds = 1000f }); // guns quiet: only the hull
        FangStation station = world.Station!;
        Fight.ParkWingmates(world);
        station.TractorTimer = float.MaxValue;
        station.DroneTimer = float.MaxValue;
        (float heading, float pitch) = Fighter.AnglesOf(station.Centre - world.Player.Position);
        world.Player.Place(station.Centre + new Vector3(0f, 0f, FangStation.HubRadius + 30f), heading, pitch, 46f);

        int bumps = 0;
        Fight.Run(world, 15f, default, null, () => bumps += world.Events.Count(e => e.Kind == DogfightEventKind.Hit && e.Subject.IsPlayer));

        Assert.InRange(bumps, 1, 3);
        Assert.Equal(0, world.Status.Crashes);
        Assert.False(station.IsInside(world.Player.Position));
    }

    [Fact]
    public void SurfaceDistance_SeesTheHubAndTheRing()
    {
        var station = new FangStation(Vector3.Zero);

        Assert.True(station.IsInside(Vector3.Zero));
        Assert.True(station.IsInside(new Vector3(0f, 0f, FangStation.RingRadius)));
        Assert.False(station.IsInside(new Vector3(0f, 0f, (FangStation.HubRadius + FangStation.RingRadius) / 2f)));
        Assert.False(station.IsInside(new Vector3(0f, 40f, FangStation.RingRadius)));
    }
    [Fact]
    public void NoMoreThanFourRivals_AreEverInTheAir()
    {
        DogfightWorld world = StationFight(new DogfightTuning { HoldFireSeconds = 0f });
        Fight.ParkWingmates(world);
        int most = 0;
        for (int down = 1; down < FangStation.VentCount; down++)
        {
            world.KnockOutVent();
            Fight.Run(world, 40f, default, default, () =>
            {
                most = Math.Max(most, world.RivalsFlying);
            });
        }

        Assert.InRange(most, 1, DogfightWorld.MaxRivalsFlying);
    }
}