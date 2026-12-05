using System.Numerics;

namespace PolyGunner.Game.Enemies;

/// <summary>
/// STUB: the Hydra boss. Holds station ahead and can be shot; the real fight replaces this file.
/// </summary>
public sealed class Hydra : BossEnemy
{
    /// <summary>The id levels use to ask for this boss.</summary>
    public const string Id = "hydra";

    /// <summary>Creates the boss ahead of <paramref name="playerPosition"/>.</summary>
    public Hydra(Vector3 playerPosition)
        : base(EnemyKind.Hydra, playerPosition + new Vector3(0f, 0f, 200f), health: 60, radius: 6f)
    {
    }

    /// <inheritdoc />
    public override string DisplayName => "HYDRA";

    /// <inheritdoc />
    public override float HealthFraction => Health / (float)MaxHealth;

    /// <inheritdoc />
    public override bool IsVulnerableNow => true;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        float ahead = context.AheadOfPlayer(Position);
        Velocity = new Vector3(0f, 0f, context.PlayerSpeed - Math.Clamp((ahead - 80f) * 0.9f, -20f, 70f));
    }
}
