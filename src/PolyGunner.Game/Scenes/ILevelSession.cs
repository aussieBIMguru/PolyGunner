using PolyGunner.Engine.Core;
using PolyGunner.Game.Data;
using PolyGunner.Game.Flow;

namespace PolyGunner.Game.Scenes;

/// <summary>
/// A playable level, however it plays: a rail level (<see cref="LevelScene"/>) or a dogfight
/// (<see cref="DogfightScene"/>). The flow treats them the same.
/// </summary>
public interface ILevelSession : IScene
{
    /// <summary>How the level has gone so far.</summary>
    LevelOutcome Outcome { get; }

    /// <summary>True once the scene is ready to hand over to the next screen.</summary>
    bool IsFinished { get; }

    /// <summary>The level's results, once <see cref="Outcome"/> is Cleared.</summary>
    LevelResult? Result { get; }

    /// <summary>The level being played.</summary>
    LevelFile Level { get; }

    /// <summary>Leaves the level (Esc in a play-test).</summary>
    void RequestExit();
}
