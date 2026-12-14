using System.Numerics;

namespace PolyGunner.Game.Enemies;

/// <summary>A message a boss wants on screen: a banner, with a few blasts of the siren if it's a warning.</summary>
/// <param name="Text">Banner text; start it with "WARNING" for the red warning style.</param>
/// <param name="Sirens">Siren blasts to play (0 for none).</param>
public readonly record struct BossCallout(string Text, int Sirens = 0);

/// <summary>
/// Base for the bosses at the end of a level. On top of being an enemy, a boss tells the HUD its name and health,
/// whether it can be hurt right now (the health bar flashes), an optional objective line (a distance to go, arms
/// left), and queues callouts for the banner. <see cref="Flow.BossFight"/> runs the fight around it: it's destroyed
/// when the fight is won.
/// </summary>
public abstract class BossEnemy : Enemy
{
    private readonly Queue<BossCallout> _callouts = new();

    /// <summary>Creates a boss.</summary>
    protected BossEnemy(EnemyKind kind, Vector3 position, int health, float radius)
        : base(kind, position, health, radius)
    {
    }

    /// <summary>Shown on the boss health bar.</summary>
    public abstract string DisplayName { get; }

    /// <summary>What's left of it, 0..1, for the health bar.</summary>
    public abstract float HealthFraction { get; }

    /// <summary>True while some part of it can be hurt (the health bar flashes to say "now!").</summary>
    public abstract bool IsVulnerableNow { get; }

    /// <summary>A line under the health bar (a countdown, parts left), or null.</summary>
    public virtual string? Objective => null;

    /// <summary>
    /// Where the fight's death throes should go off once it's beaten, in rail space (the boss's own position by
    /// default).
    /// </summary>
    public virtual Vector3 WreckPosition => Position;

    /// <summary>
    /// How far through a long boss sequence the player has got (0 = the start). A fight that's lost and restarted
    /// starts the new boss from here, so a crash late in a long run doesn't send the player back to the beginning.
    /// </summary>
    public virtual int Stage => 0;

    /// <summary>
    /// Fog the boss throws over its fight (the squid's murk, the Phantom's darkness), or null. The scene blends it in
    /// by <see cref="FogOverrideWeight"/>.
    /// </summary>
    public virtual Data.FogZone? FogOverride => null;

    /// <summary>0..1: how thick <see cref="FogOverride"/> is right now.</summary>
    public virtual float FogOverrideWeight => FogOverride is null ? 0f : 1f;

    /// <summary>
    /// A whole new look for the level, for a boss that reshapes the world around it (the Terraformer), or null to keep
    /// the level's own. Bump <see cref="EnvironmentVersion"/> each time it changes so the scene rebuilds it.
    /// </summary>
    public virtual Data.EnvironmentData? EnvironmentOverride => null;

    /// <summary>Goes up by one each time <see cref="EnvironmentOverride"/> changes.</summary>
    public int EnvironmentVersion { get; protected set; }

    /// <summary>0..1: how hard the boss is lighting the whole screen up right now (the Phantom's nova going off).</summary>
    public virtual float ScreenFlash => 0f;

    /// <inheritdoc />
    public override bool IsTough => true;

    /// <inheritdoc />
    public override float DespawnDistance => 400f;

    /// <summary>Takes the oldest callout waiting for the banner, if any.</summary>
    public bool TryTakeCallout(out BossCallout callout) => _callouts.TryDequeue(out callout);

    /// <summary>Queues a banner (and sirens) for the scene.</summary>
    protected void Callout(string text, int sirens = 0) => _callouts.Enqueue(new BossCallout(text, sirens));
}

/// <summary>
/// A piece of a boss with its own health that's only hurt while it's open or vulnerable: the Pirate Station's
/// generators and hangar, the Harvester's arms, the Robo Warrior's visor. Armoured otherwise. The boss opens it
/// (<see cref="Open"/>) for a while; a sealed part just shrugs off hits.
/// </summary>
public abstract class VulnerablePart : Enemy
{
    private float _openFor;

    /// <summary>Creates a part (attach it to its boss).</summary>
    protected VulnerablePart(EnemyKind kind, int health, float radius)
        : base(kind, Vector3.Zero, health, radius)
    {
    }

    /// <summary>True while open (vulnerable).</summary>
    public bool IsOpen => _openFor > 0f;

    /// <inheritdoc />
    public override bool IsShielded => !IsOpen;

    /// <inheritdoc />
    public override bool IsTough => true;

    /// <summary>Opens up for <paramref name="seconds"/>.</summary>
    public void Open(float seconds) => _openFor = seconds;

    /// <summary>Shuts it now.</summary>
    public void Close() => _openFor = 0f;

    /// <summary>Counts the open time down. Call from <see cref="Enemy.Think"/>.</summary>
    protected void UpdateOpen(float deltaSeconds) => _openFor = MathF.Max(0f, _openFor - deltaSeconds);
}
