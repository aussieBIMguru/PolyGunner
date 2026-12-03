namespace PolyGunner.Engine.Core;

/// <summary>
/// Accumulator-based fixed timestep. Feed it real elapsed time each frame and it reports
/// how many fixed simulation steps to run. Keeps gameplay deterministic and frame-rate independent.
/// </summary>
public sealed class FixedTimestep
{
    private double _accumulator;

    /// <summary>Creates a timestep running at <paramref name="stepsPerSecond"/>.</summary>
    /// <param name="stepsPerSecond">Simulation rate, e.g. 60.</param>
    /// <param name="maxStepsPerFrame">Cap on catch-up steps after a hitch, to avoid a spiral of death.</param>
    public FixedTimestep(int stepsPerSecond = 60, int maxStepsPerFrame = 5)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(stepsPerSecond, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxStepsPerFrame, 1);

        StepSeconds = 1.0 / stepsPerSecond;
        MaxStepsPerFrame = maxStepsPerFrame;
    }

    /// <summary>Length of one simulation step in seconds.</summary>
    public double StepSeconds { get; }

    /// <summary>Maximum steps returned by a single <see cref="Advance"/> call.</summary>
    public int MaxStepsPerFrame { get; }

    /// <summary>Fraction (0..1) of a step left in the accumulator. Useful for render interpolation later.</summary>
    public double Alpha => _accumulator / StepSeconds;

    /// <summary>Adds elapsed real time and returns the number of fixed steps to simulate this frame.</summary>
    /// <param name="elapsedSeconds">Real time since the previous call. Negative values are ignored.</param>
    public int Advance(double elapsedSeconds)
    {
        if (elapsedSeconds > 0)
        {
            _accumulator += elapsedSeconds;
        }

        int steps = 0;
        while (_accumulator >= StepSeconds && steps < MaxStepsPerFrame)
        {
            _accumulator -= StepSeconds;
            steps++;
        }

        // After a long hitch, drop the backlog rather than trying to catch up over many frames.
        if (steps == MaxStepsPerFrame && _accumulator >= StepSeconds)
        {
            _accumulator = 0;
        }

        return steps;
    }

    /// <summary>Clears any accumulated time (e.g. after loading or unpausing).</summary>
    public void Reset() => _accumulator = 0;
}
