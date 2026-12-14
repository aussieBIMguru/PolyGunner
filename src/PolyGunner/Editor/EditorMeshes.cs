using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Crew;
using PolyGunner.Game.Data;
using PolyGunner.Game.Enemies;
using PolyGunner.Game.Meshes;
using Silk.NET.OpenGL;

namespace PolyGunner.Editor;

/// <summary>The game's own meshes, uploaded once for the editor's views.</summary>
internal sealed class EditorMeshes : IDisposable
{
    private readonly List<Mesh> _all = [];
    private readonly Dictionary<EnemyKind, Mesh> _enemies = [];
    private readonly Dictionary<(ShipClass, PilotId), Mesh> _ships = [];
    private readonly Dictionary<PropPlacementKind, Mesh> _props = [];
    private readonly Dictionary<ShutterArrow, Mesh> _shutters = [];

    public EditorMeshes(GL gl)
    {
        Mesh Upload(MeshData data)
        {
            Mesh mesh = Mesh.Upload(gl, data);
            _all.Add(mesh);
            return mesh;
        }

        foreach (EnemyKind kind in Enum.GetValues<EnemyKind>())
        {
            _enemies[kind] = Upload(EnemyMeshes.For(kind));
        }

        foreach (ShipClass shipClass in Enum.GetValues<ShipClass>())
        {
            foreach (PilotId pilot in Roster.All)
            {
                _ships[(shipClass, pilot)] = Upload(ShipMeshes.ForClass(shipClass, Roster.Profile(pilot).Livery));
            }
        }

        Player = _ships[(ShipClass.Interceptor, PilotId.Grizz)];

        _props[PropPlacementKind.Pillar] = Upload(TerrainMeshes.Pillar(Palette.Hex(0x9AA3B5), Palette.Hex(0xE0A030)));
        _props[PropPlacementKind.Block] = Upload(TerrainMeshes.Pillar(Palette.Hex(0x8A5A44), Palette.Hex(0xD04030)));
        _props[PropPlacementKind.Arch] = Upload(TerrainMeshes.Arch(Palette.Hex(0xB5874F), Palette.Hex(0xD9D9D9)));
        _props[PropPlacementKind.Post] = Upload(TerrainMeshes.Pillar(Palette.Hex(0xC8CCD4), Palette.Hex(0xE04030)));
        _props[PropPlacementKind.Gate] = Upload(TerrainMeshes.Gate(Palette.Hex(0x7A8494), Palette.Glow(1f, 0.8f, 0.2f)));
        _props[PropPlacementKind.RiseTower] = Upload(TerrainMeshes.RiseTower(Palette.Hex(0x7A6A8A), Palette.Hex(0xE0B020), Palette.Hex(0x202020)));
        _props[PropPlacementKind.CrossBar] = Upload(TerrainMeshes.CrossBar(Palette.Hex(0x8A8E99), Palette.Hex(0xB0B4C0), Palette.Glow(1f, 0.35f, 0.2f)));
        _props[PropPlacementKind.Asteroid] = Upload(TerrainMeshes.Asteroid(1, Palette.Hex(0x8A7E70), Palette.Hex(0x5A5048)));
        _props[PropPlacementKind.Boulder] = Upload(LandmarkMeshes.Boulder(11, Palette.Hex(0x84786C), Palette.Hex(0x5C524A)));
        _props[PropPlacementKind.Hill] = Upload(LandmarkMeshes.Hill(Palette.Hex(0x4A7A3A), Palette.Hex(0x3A5A2C), Palette.Hex(0x6A6058)));
        _props[PropPlacementKind.Skyscraper] = Upload(LandmarkMeshes.Skyscraper(5, Palette.Hex(0x5A6270), Palette.Hex(0x8A92A0), night: true));
        _props[PropPlacementKind.Hangar] = Upload(LandmarkMeshes.Hangar(Palette.Hex(0x5C6470), Palette.Hex(0x7A8290), Palette.Hex(0x3A4048),
            Palette.Hex(0xE0B020), Palette.Hex(0x202020), Palette.Glow(1f, 0.95f, 0.75f)));
        _props[PropPlacementKind.HangarDoor] = _props[PropPlacementKind.Hangar];
        _props[PropPlacementKind.ShootGate] = Upload(EnemyMeshes.GateFrame(0f, cycling: false));
        _props[PropPlacementKind.CycleGate] = Upload(EnemyMeshes.GateFrame(0f, cycling: true));
        _props[PropPlacementKind.LavaPlume] = Upload(EnemyMeshes.LavaColumn(0));
        _props[PropPlacementKind.TallTree] = Upload(Round8PropMeshes.TallTree(41));
        _props[PropPlacementKind.Station] = Upload(Round8PropMeshes.StationSection(alarm: false));
        foreach (ShutterArrow arrow in Enum.GetValues<ShutterArrow>())
        {
            _shutters[arrow] = Upload(EnemyMeshes.ShutterFrame(arrow, 0f));
        }

        _props[PropPlacementKind.Shutter] = _shutters[ShutterArrow.Up];

        MidwayRing = Upload(EffectMeshes.Ring(9.5f, 0.6f, 16, Palette.Hex(0xC0C8D8), Palette.Glow(0.4f, 0.8f, 1f)));
        PreBossRing = Upload(EffectMeshes.Ring(9.5f, 0.6f, 16, Palette.Hex(0xD8B060), Palette.Glow(1f, 0.45f, 0.3f)));
    }

    public Mesh Player { get; }

    public Mesh MidwayRing { get; }

    public Mesh PreBossRing { get; }

    public Mesh Enemy(EnemyKind kind) => _enemies[kind];

    /// <summary>A pilot's ship of the given class (the default ship for an unknown pilot).</summary>
    public Mesh Ship(ShipClass shipClass, PilotId pilot) =>
        _ships.TryGetValue((shipClass, pilot), out Mesh? mesh) ? mesh : _ships[(shipClass, PilotId.Grizz)];

    /// <summary>A placement kind's mesh (a pillar for any kind without one).</summary>
    public Mesh Prop(PropPlacementKind kind) => _props.TryGetValue(kind, out Mesh? mesh) ? mesh : _props[PropPlacementKind.Pillar];

    /// <summary>A placed prop's mesh, honouring its variant (a shutter's arrow).</summary>
    public Mesh Prop(PropPlacement prop) => prop.Kind == PropPlacementKind.Shutter
        ? _shutters[(ShutterArrow)Math.Clamp(prop.Variant, 0, 3)]
        : Prop(prop.Kind);

    public void Dispose()
    {
        foreach (Mesh mesh in _all)
        {
            mesh.Dispose();
        }

        _all.Clear();
    }
}
