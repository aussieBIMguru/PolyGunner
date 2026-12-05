using System.Numerics;
using PolyGunner.Engine.Core;
using PolyGunner.Engine.Input;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Crew;
using PolyGunner.Game.Hud;
using PolyGunner.Game.Meshes;
using Silk.NET.OpenGL;

namespace PolyGunner.Game.Scenes;

/// <summary>
/// The scramble before the first mission of a run. The squad lifts off the deck of the carrier's launch bay and taxis
/// down it in formation while the camera circles them and the blast doors part ahead. Then the camera swings in behind
/// the lead, the wingmates boost out one after another, the lead boosts last, and the camera chases them out of the mouth
/// into a white flash: the level starts from that flash (<see cref="LevelSessionOptions.LaunchArrival"/>). Fire or Start
/// skips straight to the flash.
/// </summary>
/// <remarks>
/// The squad's motion is a pure function of time (<see cref="ShipPosition"/>), so tests can check the timeline without a GL
/// context.
/// </remarks>
public sealed class LaunchScene : IScene
{
    /// <summary>When the camera stops circling and starts swinging in behind the lead.</summary>
    public const float OrbitEnd = 7.2f;

    /// <summary>How long the swing in behind the lead takes.</summary>
    public const float SwingSeconds = 1.3f;

    /// <summary>When the first wingmate boosts; the others follow <see cref="BoostGap"/> apart.</summary>
    public const float FirstBoost = 8.6f;

    /// <summary>Seconds between the wingmates' boosts.</summary>
    public const float BoostGap = 0.6f;

    /// <summary>When the lead (the player) boosts, last.</summary>
    public const float LeadBoost = 10.6f;

    /// <summary>How long the exit flash takes to go fully white.</summary>
    public const float FlashSeconds = 0.4f;

    /// <summary>The scene gives up and finishes by itself after this long, whatever happens.</summary>
    public const float MaxSeconds = 16f;

    private const float TaxiSpeed = 14f;
    private const float BoostAcceleration = 150f;
    private const float BoostTopSpeed = 160f;
    private const float LiftStart = 0.9f;
    private const float LiftSeconds = 1.5f;
    private const float DeckHeight = 1.1f;
    private const float HoverHeight = 4.6f;
    private const float DoorsOpenAt = 3.2f;
    private const float DoorsOpenSeconds = 3f;
    private const float InputDelay = 0.6f;

    private const int W = HudRenderer.CanvasWidth;
    private const int H = HudRenderer.CanvasHeight;

    /// <summary>Formation slots relative to the lead: two wingmates either side ahead, one out in front.</summary>
    private static readonly Vector3[] _slots = [new(-5f, 0.4f, -9f), new(5f, 0.4f, -9f), new(0f, 0.9f, -18f)];

    private static readonly SceneLighting _lighting = new(new Vector3(-0.3f, -0.9f, -0.3f), 0.42f);

    private readonly SquadSetup _squad;
    private readonly SoundBoard? _sounds;
    private readonly SoundQueue _queue = new();
    private readonly CommsChannel _comms = new();
    private readonly Camera _camera = new() { FieldOfViewDegrees = 60f, FarPlane = 420f };
    private readonly List<Mesh> _meshes = [];
    private readonly List<PointLight> _lights = [];
    private readonly HashSet<int> _cuesPlayed = [];

    private Mesh? _bay, _door, _sky, _beacon, _flame;
    private Mesh?[] _shipMeshes = [];
    private float _time;
    private float _flashTime = -1f;
    private bool _skipped;

    /// <summary>Creates the scramble for <paramref name="squad"/>.</summary>
    /// <param name="squad">The lead (the player) and wingmates, and the ship class they fly.</param>
    /// <param name="sounds">Shared sound board (null: silent).</param>
    public LaunchScene(SquadSetup squad, SoundBoard? sounds)
    {
        _squad = squad;
        _sounds = sounds;
    }

    /// <summary>True once the exit flash has gone fully white: time for the level.</summary>
    public bool IsDone { get; private set; }

    /// <summary>Seconds since the scene started.</summary>
    public float Time => _time;

    /// <summary>The comms window's channel (tests read it).</summary>
    public CommsChannel Comms => _comms;

    /// <inheritdoc />
    public Vector3 ClearColour => new(0.02f, 0.02f, 0.03f);

    /// <summary>
    /// Where ship <paramref name="index"/> is at <paramref name="time"/>: 0 is the lead, 1–3 the wingmates (fewer if the
    /// squad is short). Pure: taxi speed builds after lift-off, then each ship's boost adds on top from its own moment.
    /// </summary>
    public static Vector3 ShipPosition(int index, float time)
    {
        float lift = Smooth((time - LiftStart) / LiftSeconds);
        float y = DeckHeight + ((HoverHeight - DeckHeight) * lift);
        float z = -TaxiDistance(time) - BoostDistance(time - BoostTime(index));
        Vector3 slot = index == 0 ? Vector3.Zero : _slots[(index - 1) % _slots.Length];

        // A boosting ship noses up a little and drifts toward the middle of the mouth.
        float boosting = Math.Clamp((time - BoostTime(index)) / 0.8f, 0f, 1f);
        return new Vector3(slot.X * (1f - (0.5f * boosting)), y + slot.Y + (boosting * 1.2f), z + slot.Z);
    }

    /// <summary>When ship <paramref name="index"/> boosts (the lead last).</summary>
    public static float BoostTime(int index) => index == 0 ? LeadBoost : FirstBoost + ((index - 1) * BoostGap);

    /// <summary>When the lead clears the mouth of the bay (computed from the motion).</summary>
    public static float LeadExitTime()
    {
        float t = LeadBoost;
        while (t < MaxSeconds && ShipPosition(0, t).Z > -HangarBayMeshes.Length)
        {
            t += 1f / 120f;
        }

        return t;
    }

    /// <summary>How far open the blast doors are at <paramref name="time"/>, 0 shut to 1 fully apart.</summary>
    public static float DoorOpenness(float time) => Smooth((time - DoorsOpenAt) / DoorsOpenSeconds);

    /// <inheritdoc />
    public void Load(GL gl)
    {
        Mesh Upload(MeshData data)
        {
            Mesh mesh = Mesh.Upload(gl, data);
            _meshes.Add(mesh);
            return mesh;
        }

        _bay = Upload(HangarBayMeshes.Bay());
        _door = Upload(HangarBayMeshes.DoorLeaf());
        _sky = Upload(HangarBayMeshes.Sky());
        _beacon = Upload(EffectMeshes.Octahedron(Palette.Glow(1f, 0.15f, 0.1f), Palette.Glow(1f, 0.5f, 0.3f)));
        _flame = Upload(EffectMeshes.Octahedron(Palette.Glow(1f, 0.6f, 0.15f), Palette.Glow(1f, 0.9f, 0.5f)));

        List<PilotId> pilots = [_squad.Lead, .. _squad.Wingmates.Take(_slots.Length)];
        _shipMeshes = [.. pilots.Select(p => Upload(ShipMeshes.ForClass(_squad.ShipClass, Roster.Profile(p).Livery)))];
    }

    /// <inheritdoc />
    public void Update(float deltaSeconds, InputState input) =>
        Step(deltaSeconds, input.WasPressed(GameAction.Fire) || input.WasPressed(GameAction.Pause));

    /// <summary>Advances the scramble; <paramref name="skipPressed"/> is Fire or Start this step (skips to the flash).</summary>
    public void Step(float deltaSeconds, bool skipPressed)
    {
        _time += deltaSeconds;

        if (!_skipped && _time >= InputDelay && _flashTime < 0f && skipPressed)
        {
            _skipped = true;
            _flashTime = 0f;
            _queue.Play(Sfx.Boost, 0.9f, 0.9f);
        }

        PlayCues();

        if (_flashTime < 0f && (ShipPosition(0, _time).Z <= -HangarBayMeshes.Length + 4f || _time >= MaxSeconds))
        {
            _flashTime = 0f;
        }

        if (_flashTime >= 0f)
        {
            _flashTime += deltaSeconds;
            if (_flashTime >= FlashSeconds)
            {
                IsDone = true;
            }
        }

        _comms.Update(deltaSeconds, _queue);
        if (_sounds is not null)
        {
            _sounds.Flush(_queue);
        }
        else
        {
            _queue.Clear();
        }
    }

    /// <inheritdoc />
    public void Render(RenderContext context)
    {
        if (_bay is null)
        {
            return;
        }

        PlaceCamera();
        FlatRenderer flat = context.Flat;
        flat.Begin(_camera, context.Aspect, context.TargetSize, _lighting, context.Settings, new DistanceFade(ClearColour, 300f, 420f));
        flat.SetFadeEnabled(false);

        GatherLights();
        flat.SetPointLights(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_lights));

        flat.Draw(_sky!, Matrix4x4.CreateTranslation(0f, 2f, -HangarBayMeshes.Length - 160f));
        flat.Draw(_bay, Matrix4x4.Identity);

        // The blast doors slide apart into the walls.
        float open = DoorOpenness(_time) * (HangarBayMeshes.HalfWidth - 2.2f);
        float doorZ = -HangarBayMeshes.Length + 1f;
        flat.Draw(_door!, Matrix4x4.CreateTranslation(-open, 0f, doorZ));
        flat.Draw(_door!, Matrix4x4.CreateScale(-1f, 1f, 1f) * Matrix4x4.CreateTranslation(open, 0f, doorZ));

        DrawBeacons(flat);
        DrawShips(flat);
    }

    /// <inheritdoc />
    public void RenderHud(HudRenderer hud)
    {
        // Letterbox bars: it's a cut-scene.
        hud.Rect(0, 0, W, 14, new Vector4(0f, 0f, 0f, 1f));
        hud.Rect(0, H - 14, W, 14, new Vector4(0f, 0f, 0f, 1f));

        if (_time < 2.6f && ((int)(_time * 4f) & 1) == 0)
        {
            const string title = "SCRAMBLE!";
            PixelFont.Draw(hud, (W - PixelFont.Measure(title, 3)) / 2f, 30f, title, new Vector4(1f, 0.3f, 0.2f, 1f), 3, new Vector4(0f, 0f, 0f, 0.8f));
        }

        if (_time >= InputDelay && _flashTime < 0f)
        {
            PixelFont.DrawRight(hud, W - 4f, H - 10f, "FIRE  SKIP", new Vector4(0.6f, 0.6f, 0.65f, 1f));
        }

        CommsHud.DrawWindow(hud, _comms, _time);

        // Fade in from black at the start; white out through the mouth at the end.
        if (_time < 0.8f)
        {
            hud.Rect(0, 0, W, H, new Vector4(0f, 0f, 0f, 1f - (_time / 0.8f)));
        }

        if (_flashTime >= 0f)
        {
            hud.Rect(0, 0, W, H, new Vector4(1f, 1f, 1f, Math.Clamp(_flashTime / FlashSeconds, 0f, 1f)));
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (Mesh mesh in _meshes)
        {
            mesh.Dispose();
        }

        _meshes.Clear();
        _shipMeshes = [];
        _bay = _door = _sky = _beacon = _flame = null;
    }

    // ---- Timeline -----------------------------------------------------------------------------

    private static float Smooth(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - (2f * t));
    }

    /// <summary>Distance covered taxiing by <paramref name="time"/>: speed builds from lift-off to <see cref="TaxiSpeed"/>.</summary>
    private static float TaxiDistance(float time)
    {
        const float rampFrom = 1.6f, rampSeconds = 2.4f;
        float t = MathF.Max(0f, time - rampFrom);
        return t < rampSeconds ? TaxiSpeed * t * t / (2f * rampSeconds) : (TaxiSpeed * rampSeconds * 0.5f) + (TaxiSpeed * (t - rampSeconds));
    }

    /// <summary>Extra distance a boost has added <paramref name="since"/> seconds after it began.</summary>
    private static float BoostDistance(float since)
    {
        if (since <= 0f)
        {
            return 0f;
        }

        const float rampSeconds = BoostTopSpeed / BoostAcceleration;
        return since < rampSeconds
            ? 0.5f * BoostAcceleration * since * since
            : (0.5f * BoostAcceleration * rampSeconds * rampSeconds) + (BoostTopSpeed * (since - rampSeconds));
    }

    /// <summary>Klaxons, engines, the doors, the boosts, and the radio, each once at its moment.</summary>
    private void PlayCues()
    {
        void At(int id, float time, Action play)
        {
            if (_time >= time && _cuesPlayed.Add(id))
            {
                play();
            }
        }

        for (int i = 0; i < 3; i++)
        {
            At(i, 0.2f + (i * 0.6f), () => _queue.Play(Sfx.TailAlert, 0.7f, 0.8f));
        }

        At(10, LiftStart, () => _queue.Play(Sfx.BoostReady, 0.8f, 0.7f));
        At(11, LiftStart + 0.4f, () => _queue.Play(Sfx.HatchOpen, 0.6f, 0.8f));
        At(12, DoorsOpenAt, () => _queue.Play(Sfx.DoorOpen, 0.9f, 0.7f));

        At(20, 0.7f, () => Say(_squad.Lead, "All wings, scramble! Mount up, we're going!", CommsPriority.Urgent));
        string[] replies = ["{0} here. Engines hot!", "{0}, ready to roll.", "{0} on your wing. Let's light 'em up!"];
        for (int i = 0; i < _shipMeshes.Length - 1; i++)
        {
            int k = i;
            At(21 + i, 2.6f + (i * 0.2f), () => Say(_squad.Wingmates[k], string.Format(replies[k % replies.Length], _squad.Wingmates[k]), CommsPriority.Reaction));
        }

        for (int i = 1; i < _shipMeshes.Length; i++)
        {
            int k = i;
            At(30 + i, BoostTime(i), () => _queue.Play(Sfx.Boost, 0.8f, 1.05f + (k * 0.06f)));
        }

        At(40, LeadBoost - 0.9f, () => Say(_squad.Lead, "Right behind you. Punch it!", CommsPriority.Critical));
        At(41, LeadBoost, () => _queue.Play(Sfx.Boost, 1f, 0.9f));
    }

    private void Say(PilotId speaker, string text, CommsPriority priority) =>
        _comms.Say(new CommsLine(speaker, CrewCue.Intro, text, priority));

    // ---- Camera ---------------------------------------------------------------------------------

    /// <summary>
    /// Circles the squad while they taxi, swings in behind the lead, then chases the lead out (widening as it boosts).
    /// </summary>
    private void PlaceCamera()
    {
        float t = _skipped ? MathF.Max(_time, LeadBoost + 0.3f) : _time;
        Vector3 lead = ShipPosition(0, t);
        Vector3 centre = Centroid(t) + new Vector3(0f, 0.6f, 0f);

        float angle = -2.3f + (t * 0.56f);
        float radius = 17f - (t * 0.45f);
        float height = 2.6f + (2.4f * MathF.Sin(t * 0.45f));
        Vector3 orbitPos = centre + new Vector3(MathF.Sin(angle) * radius, height, MathF.Cos(angle) * radius);

        // Behind the lead; once it boosts the camera falls back a little and then holds.
        float boosted = Math.Clamp((t - LeadBoost) / 0.5f, 0f, 1f);
        Vector3 chasePos = lead + new Vector3(0f, 2.8f, 10f + (4f * boosted));
        Vector3 chaseLook = lead + new Vector3(0f, 1f, -24f);

        float swing = Smooth((t - OrbitEnd) / SwingSeconds);
        _camera.Position = Vector3.Lerp(orbitPos, chasePos, swing);
        _camera.Target = Vector3.Lerp(centre, chaseLook, swing);
        _camera.Up = Vector3.UnitY;
        _camera.FieldOfViewDegrees = 60f + (14f * boosted);

        // Keep it inside the hall.
        Vector3 p = _camera.Position;
        _camera.Position = new Vector3(
            Math.Clamp(p.X, -HangarBayMeshes.HalfWidth + 2f, HangarBayMeshes.HalfWidth - 2f),
            Math.Clamp(p.Y, 0.8f, HangarBayMeshes.Height - 1.6f),
            MathF.Min(p.Z, HangarBayMeshes.BackZ - 2f));
    }

    private Vector3 Centroid(float t)
    {
        Vector3 sum = Vector3.Zero;
        int count = Math.Max(1, _shipMeshes.Length);
        for (int i = 0; i < count; i++)
        {
            // Ships that have boosted away don't drag the camera after them.
            sum += ShipPosition(i, MathF.Min(t, BoostTime(i)));
        }

        return sum / count;
    }

    // ---- Drawing --------------------------------------------------------------------------------

    private void DrawShips(FlatRenderer flat)
    {
        for (int i = 0; i < _shipMeshes.Length; i++)
        {
            if (_shipMeshes[i] is not { } mesh)
            {
                continue;
            }

            Vector3 at = ShipPosition(i, _time);
            float since = _time - BoostTime(i);
            float pitch = since > 0f ? 0.12f * MathF.Exp(-since * 1.5f) : 0f;
            float bob = _time > LiftStart ? 0.05f * MathF.Sin((_time * 3f) + i) : 0f;
            flat.Draw(mesh, Matrix4x4.CreateFromYawPitchRoll(0f, pitch, bob) * Matrix4x4.CreateTranslation(at));

            // Engine flame: a flicker on the deck, a long burner once it boosts.
            float length = since > 0f ? 2.6f + MathF.Min(3f, since * 4f) : _time > LiftStart ? 0.9f : 0.4f;
            float flicker = 1f + (0.15f * MathF.Sin((_time * 40f) + (i * 2f)));
            flat.Draw(_flame!, Matrix4x4.CreateScale(0.45f * flicker, 0.35f * flicker, length * flicker) *
                Matrix4x4.CreateTranslation(at + new Vector3(0f, 0.1f, 1.6f + (length * 0.6f))));
        }
    }

    /// <summary>Red warning beacons along the lane, flashing in a chase toward the mouth.</summary>
    private void DrawBeacons(FlatRenderer flat)
    {
        for (int k = 0; k < 26; k++)
        {
            float z = 10f - (k * 10f);
            bool on = (((int)(_time * 8f) - k) & 3) == 0;
            if (!on)
            {
                continue;
            }

            foreach (float side in new[] { -4f, 4f })
            {
                flat.Draw(_beacon!, Matrix4x4.CreateScale(0.35f) * Matrix4x4.CreateRotationY(_time * 6f) * Matrix4x4.CreateTranslation(side, 0.35f, z));
            }
        }
    }

    /// <summary>The roof lights nearest the camera, the beacons, and each ship's engine glow.</summary>
    private void GatherLights()
    {
        _lights.Clear();
        for (int i = 0; i < _shipMeshes.Length; i++)
        {
            Vector3 at = ShipPosition(i, _time);
            float strength = _time - BoostTime(i) > 0f ? 14f : 7f;
            _lights.Add(new PointLight(at + new Vector3(0f, 0f, 2.5f), new Vector3(1f, 0.6f, 0.25f), strength));
        }

        float cameraZ = _camera.Position.Z;
        float first = MathF.Floor(cameraZ / HangarBayMeshes.RibSpacing) * HangarBayMeshes.RibSpacing;
        for (int k = -6; k <= 6 && _lights.Count < 24; k++)
        {
            float z = first + (k * HangarBayMeshes.RibSpacing) - (HangarBayMeshes.RibSpacing * 0.5f);
            if (z > HangarBayMeshes.BackZ || z < -HangarBayMeshes.Length)
            {
                continue;
            }

            _lights.Add(new PointLight(new Vector3(0f, HangarBayMeshes.Height - 1.5f, z), new Vector3(1f, 0.95f, 0.85f), 18f));
        }

        // Daylight pouring in through the opening doors.
        if (DoorOpenness(_time) > 0f && _lights.Count < 24)
        {
            _lights.Add(new PointLight(new Vector3(0f, 6f, -HangarBayMeshes.Length + 6f), new Vector3(0.8f, 0.9f, 1f), 40f * DoorOpenness(_time)));
        }
    }
}
