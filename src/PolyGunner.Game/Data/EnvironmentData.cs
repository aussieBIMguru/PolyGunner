using System.Text.Json.Serialization;

namespace PolyGunner.Game.Data;

/// <summary>Planet surface or open space.</summary>
public enum GroundMode
{
    /// <summary>A ground plane you can scrape and crash into.</summary>
    Planet,

    /// <summary>Space: no ground plane, collision or scrapes. A crash tumbles and explodes in mid-air.</summary>
    None,
}

/// <summary>Ground surface patterns.</summary>
public enum GroundPattern
{
    Checker,
    Stripes,
    Grid,
    Patchwork,
    Rows,
    Water,
    Cracks,
    Plates,
    Flat,
}

/// <summary>How the sky behind everything is drawn.</summary>
public enum SkyMode
{
    Gradient,
    Solid,

    /// <summary>Black, for space.</summary>
    Off,
}

/// <summary>Where a cloud layer sits relative to the flight box.</summary>
public enum CloudLayer
{
    Above,
    Below,
    Both,
}

/// <summary>A level's look: ground, sky, clouds, distant backdrop and stars.</summary>
public sealed record EnvironmentData
{
    /// <summary>Which preset these values started from (informational; every field stays editable).</summary>
    public EnvironmentPreset? Preset { get; set; }

    public GroundData Ground { get; set; } = new();

    public SkyData Sky { get; set; } = new();

    public CloudsData? Clouds { get; set; }

    /// <summary>Up to six distant objects on the sky dome.</summary>
    public List<BackdropItem> Backdrop { get; set; } = [];

    public StarsData? Stars { get; set; }

    /// <summary>Props and enemies further than this ahead aren't drawn (pop-in).</summary>
    public float CullDistance { get; set; } = 140f;

    /// <summary>Music track id (see <c>MusicTracks.All</c>: action, inferno, nebula, siege, map; or "none").</summary>
    public string Music { get; set; } = "action";

    /// <summary>
    /// How dark the level is: 0 = full daylight, 1 = pitch night. Darkness dims the sun and ambient light on the
    /// scenery; glowing parts (enemy lights, windows, lava) stay bright, and shots and explosions light their
    /// surroundings.
    /// </summary>
    public float Darkness { get; set; }

    /// <summary>Rain, snow or ash falling through the level, or null for clear weather.</summary>
    public WeatherData? Weather { get; set; }

    /// <summary>Stretches of the level swallowed by fog, haze or murk (see <see cref="FogZone"/>).</summary>
    public List<FogZone> FogZones { get; set; } = [];

    /// <summary>Most backdrop items allowed.</summary>
    public const int MaxBackdrop = 6;

    /// <summary>True when the level is dark enough for lights to matter.</summary>
    [JsonIgnore]
    public bool IsDark => Darkness > 0.05f;

    /// <summary>The sun-and-ambient multiplier for <see cref="Darkness"/> (1 by day, about 0.22 at full night).</summary>
    [JsonIgnore]
    public float LightBrightness => 1f - (0.78f * Math.Clamp(Darkness, 0f, 1f));

    /// <summary>The sky as drawn: its colours dimmed by <see cref="Darkness"/> so a darkened day level gets a dusky sky.</summary>
    public SkyData EffectiveSky()
    {
        float scale = 1f - (0.7f * Math.Clamp(Darkness, 0f, 1f));
        if (scale >= 0.999f)
        {
            return Sky;
        }

        string? Dim(string? hex) => HexColour.TryParse(hex, out System.Numerics.Vector3 rgb) ? HexColour.Format(rgb * scale) : hex;
        return Sky with
        {
            Top = Dim(Sky.Top) ?? Sky.Top,
            Bottom = Dim(Sky.Bottom) ?? Sky.Bottom,
            HorizonHaze = Dim(Sky.HorizonHaze),
            FadeColour = Dim(Sky.FadeColour),
        };
    }
}

/// <summary>What falls from the sky.</summary>
public enum WeatherKind
{
    /// <summary>Fast blue-grey streaks.</summary>
    Rain,

    /// <summary>Slow, drifting white flakes.</summary>
    Snow,

    /// <summary>Slow grey flakes with the odd glowing ember.</summary>
    Ash,
}

/// <summary>Falling weather drawn around the camera. It doesn't collide.</summary>
public sealed record WeatherData
{
    public WeatherKind Kind { get; set; } = WeatherKind.Rain;

    /// <summary>0..1: how heavy.</summary>
    public float Intensity { get; set; } = 0.6f;

    /// <summary>Sideways drift in units per second (positive = to the right).</summary>
    public float Wind { get; set; } = 2f;

    /// <summary>Rain only: lightning flashes now and then, with thunder.</summary>
    public bool Lightning { get; set; }
}

/// <summary>The ground plane.</summary>
public sealed record GroundData
{
    public GroundMode Mode { get; set; } = GroundMode.Planet;

    public GroundPattern Pattern { get; set; } = GroundPattern.Checker;

    /// <summary>Named scheme the colours came from (Grass, Sand, Ocean, Snow, Lava, Metal, Alien), or null if custom.</summary>
    public string? Scheme { get; set; } = "Grass";

    /// <summary>2–4 <c>#RRGGBB</c> colours.</summary>
    public List<string> Colours { get; set; } = ["#3F8F4A", "#34783D"];

    /// <summary>Size of one pattern tile in world units.</summary>
    public float PatternScale { get; set; } = 20f;

    public int Seed { get; set; } = 1;
}

/// <summary>The sky and distance fade.</summary>
public sealed record SkyData
{
    public SkyMode Mode { get; set; } = SkyMode.Solid;

    public string Top { get; set; } = "#5C8CD9";

    public string Bottom { get; set; } = "#5C8CD9";

    /// <summary>Colour band along the horizon, or null for none.</summary>
    public string? HorizonHaze { get; set; }

    /// <summary>Distant geometry is banded toward this colour, or null for no fade.</summary>
    public string? FadeColour { get; set; }

    /// <summary>Fraction of the cull distance where the fade starts (0..1).</summary>
    public float FadeStart { get; set; } = 0.6f;
}

/// <summary>Flat-shaded cloud slabs that scroll past with parallax. They don't collide.</summary>
public sealed record CloudsData
{
    /// <summary>World height of the layer (for Both: the upper layer; the lower one mirrors below the rail).</summary>
    public float Height { get; set; } = 40f;

    /// <summary>0..1: how much of the sky is covered.</summary>
    public float Density { get; set; } = 0.4f;

    public float SizeMin { get; set; } = 20f;

    public float SizeMax { get; set; } = 50f;

    public string Colour { get; set; } = "#F2F4F8";

    public string ShadowColour { get; set; } = "#B8C2D6";

    /// <summary>Sideways drift in units per second.</summary>
    public float Drift { get; set; } = 2f;

    public CloudLayer Layer { get; set; } = CloudLayer.Above;
}

/// <summary>Point stars streaming past in rail space.</summary>
public sealed record StarsData
{
    /// <summary>Stars per layer, in hundreds (1 = 100 stars per layer).</summary>
    public float Density { get; set; } = 1f;

    /// <summary>Depth layers (1–3).</summary>
    public int Layers { get; set; } = 3;

    public string Colour { get; set; } = "#FFFFFF";

    /// <summary>0..1 twinkle strength.</summary>
    public float Twinkle { get; set; } = 0.3f;

    /// <summary>How far stars stretch into lines while boosting (0 = never).</summary>
    public float Streak { get; set; } = 1f;
}

/// <summary>A distant object fixed to the sky dome.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(SunBackdrop), "Sun")]
[JsonDerivedType(typeof(MoonBackdrop), "Moon")]
[JsonDerivedType(typeof(PlanetBackdrop), "Planet")]
[JsonDerivedType(typeof(NebulaBackdrop), "Nebula")]
public abstract record BackdropItem
{
    /// <summary>Degrees around from the rail's start direction (positive = right).</summary>
    public float Azimuth { get; set; }

    /// <summary>Degrees above the horizon.</summary>
    public float Elevation { get; set; } = 20f;

    /// <summary>Apparent size (angular, roughly degrees across).</summary>
    public float Size { get; set; } = 8f;

    /// <summary>Display name of the kind (for the editor).</summary>
    [JsonIgnore]
    public abstract string KindName { get; }
}

/// <summary>A sun: a flat disc with a stepped halo.</summary>
public sealed record SunBackdrop : BackdropItem
{
    public string Colour { get; set; } = "#FFF2B0";

    public string GlowColour { get; set; } = "#FFB040";

    /// <summary>Halo size as a multiple of the disc.</summary>
    public float GlowSize { get; set; } = 2f;

    /// <inheritdoc />
    [JsonIgnore]
    public override string KindName => "Sun";
}

/// <summary>A moon with a flat-shaded terminator.</summary>
public sealed record MoonBackdrop : BackdropItem
{
    public string Colour { get; set; } = "#D8D8E0";

    /// <summary>0 = new, 0.5 = full, 1 = new again.</summary>
    public float Phase { get; set; } = 0.5f;

    public int CraterSeed { get; set; } = 1;

    /// <inheritdoc />
    [JsonIgnore]
    public override string KindName => "Moon";
}

/// <summary>A distant planet drawn with the galaxy body renderer.</summary>
public sealed record PlanetBackdrop : BackdropItem
{
    public PlanetParams Planet { get; set; } = new();

    /// <inheritdoc />
    [JsonIgnore]
    public override string KindName => "Planet";
}

/// <summary>A big distant nebula of layered billboards.</summary>
public sealed record NebulaBackdrop : BackdropItem
{
    public string ColourA { get; set; } = "#8040C0";

    public string ColourB { get; set; } = "#40A0E0";

    public int Seed { get; set; } = 1;

    /// <inheritdoc />
    [JsonIgnore]
    public override string KindName => "Nebula";
}
