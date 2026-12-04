using PolyGunner.Engine.Core;

namespace PolyGunner.Tests.Core;

public class FixedTimestepTests
{
    [Fact]
    public void Advance_TwoStepsWorthOfTime_ReturnsTwoSteps()
    {
        var timestep = new FixedTimestep(60);

        Assert.Equal(2, timestep.Advance(2.0 / 60.0 + 1e-9));
    }

    [Fact]
    public void Advance_PartialSteps_AccumulateAcrossCalls()
    {
        var timestep = new FixedTimestep(60);
        double halfStep = 0.5 / 60.0;

        Assert.Equal(0, timestep.Advance(halfStep));
        Assert.Equal(1, timestep.Advance(halfStep + 1e-9));
    }

    [Fact]
    public void Advance_LongHitch_IsClampedAndBacklogDropped()
    {
        var timestep = new FixedTimestep(60, maxStepsPerFrame: 5);

        Assert.Equal(5, timestep.Advance(2.0));
        Assert.Equal(0, timestep.Advance(0.0));
    }

    [Fact]
    public void Advance_NegativeTime_IsIgnored()
    {
        var timestep = new FixedTimestep(60);

        Assert.Equal(0, timestep.Advance(-1.0));
        Assert.Equal(0.0, timestep.Alpha);
    }
}

public class SceneRefreshClockTests
{
    [Fact]
    public void Tick_FirstCall_AlwaysRedraws()
    {
        var clock = new SceneRefreshClock();

        Assert.True(clock.Tick(0.0, 15));
    }

    [Theory]
    [InlineData(15)]
    [InlineData(20)]
    [InlineData(30)]
    public void Tick_At60FpsDisplay_RedrawsAtRequestedRate(int refreshHz)
    {
        var clock = new SceneRefreshClock();
        clock.Tick(0.0, refreshHz); // consume the forced first redraw

        int redraws = Enumerable.Range(0, 60).Count(_ => clock.Tick(1.0 / 60.0, refreshHz));

        Assert.Equal(refreshHz, redraws);
    }

    [Fact]
    public void Tick_At60Hz_RedrawsEveryFrame()
    {
        var clock = new SceneRefreshClock();
        clock.Tick(0.0, 60);

        Assert.All(Enumerable.Range(0, 10), _ => Assert.True(clock.Tick(1.0 / 144.0, 60)));
    }

    [Fact]
    public void ForceRefresh_RedrawsOnNextTick()
    {
        var clock = new SceneRefreshClock();
        clock.Tick(0.0, 15);
        Assert.False(clock.Tick(0.001, 15));

        clock.ForceRefresh();

        Assert.True(clock.Tick(0.001, 15));
    }
}
