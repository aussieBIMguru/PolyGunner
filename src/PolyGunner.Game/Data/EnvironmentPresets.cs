namespace PolyGunner.Game.Data;

/// <summary>Starting points for a level's environment. Choosing one fills every field; all stay editable.</summary>
public enum EnvironmentPreset
{
    GrasslandDay,
    DuskCanyon,
    Desert,
    Ocean,
    IceField,
    LavaWorld,
    NightCity,
    Space,
    DeepSpaceNebula,
    AsteroidField,
}

/// <summary>The built-in environment presets and ground colour schemes.</summary>
public static class EnvironmentPresets
{
    /// <summary>Named ground colour schemes (2–4 colours each).</summary>
    public static IReadOnlyDictionary<string, string[]> Schemes { get; } = new Dictionary<string, string[]>
    {
        ["Grass"] = ["#3F8F4A", "#34783D"],
        ["Sand"] = ["#D8B56A", "#C9A35A", "#E3C47F"],
        ["Ocean"] = ["#1E5A8C", "#2470A8", "#3A88C0"],
        ["Snow"] = ["#E8EEF4", "#D0DCE8", "#B8C8DA"],
        ["Lava"] = ["#2A1A18", "#3A2420", "#FF6A10", "#FFB030"],
        ["Metal"] = ["#5A6270", "#6E7684", "#485060"],
        ["Alien"] = ["#5A2A78", "#7A3C9A", "#30C0A0"],
    };

    /// <summary>A friendly display name ("Grassland Day").</summary>
    public static string DisplayName(EnvironmentPreset preset) => preset switch
    {
        EnvironmentPreset.GrasslandDay => "Grassland Day",
        EnvironmentPreset.DuskCanyon => "Dusk Canyon",
        EnvironmentPreset.IceField => "Ice Field",
        EnvironmentPreset.LavaWorld => "Lava World",
        EnvironmentPreset.NightCity => "Night City",
        EnvironmentPreset.DeepSpaceNebula => "Deep Space Nebula",
        EnvironmentPreset.AsteroidField => "Asteroid Field",
        _ => preset.ToString(),
    };

    /// <summary>Builds a fresh environment from a preset.</summary>
    public static EnvironmentData Create(EnvironmentPreset preset) => preset switch
    {
        EnvironmentPreset.GrasslandDay => new EnvironmentData
        {
            // Matches the original test range exactly: green checker, flat blue sky.
            Preset = preset,
            Ground = Ground(GroundPattern.Checker, "Grass", 20f),
            Sky = new SkyData { Mode = SkyMode.Solid, Top = "#5C8CD9", Bottom = "#5C8CD9" },
        },

        EnvironmentPreset.DuskCanyon => new EnvironmentData
        {
            Preset = preset,
            Ground = Ground(GroundPattern.Rows, "Sand", 24f) with { Colours = ["#A0583A", "#8A4A30", "#B86C44"], Scheme = null },
            Sky = new SkyData { Mode = SkyMode.Gradient, Top = "#3A2A5C", Bottom = "#F08A4A", HorizonHaze = "#FFC080", FadeColour = "#C07060", FadeStart = 0.55f },
            Backdrop = [new SunBackdrop { Azimuth = 15f, Elevation = 6f, Size = 10f, Colour = "#FFD080", GlowColour = "#FF7030", GlowSize = 2.4f }],
        },

        EnvironmentPreset.Desert => new EnvironmentData
        {
            Preset = preset,
            Ground = Ground(GroundPattern.Rows, "Sand", 30f),
            Sky = new SkyData { Mode = SkyMode.Gradient, Top = "#4A90D8", Bottom = "#D8E4EC", HorizonHaze = "#F0E0C0", FadeColour = "#E8D8B0", FadeStart = 0.6f },
            Backdrop = [new SunBackdrop { Azimuth = -30f, Elevation = 45f, Size = 7f }],
        },

        EnvironmentPreset.Ocean => new EnvironmentData
        {
            Preset = preset,
            Ground = Ground(GroundPattern.Water, "Ocean", 18f),
            Sky = new SkyData { Mode = SkyMode.Gradient, Top = "#3C78C8", Bottom = "#B8D8F0", FadeColour = "#A0C8E8", FadeStart = 0.6f },
            Clouds = new CloudsData { Height = 45f, Density = 0.35f, Layer = CloudLayer.Above },
        },

        EnvironmentPreset.IceField => new EnvironmentData
        {
            Preset = preset,
            Ground = Ground(GroundPattern.Patchwork, "Snow", 22f),
            Sky = new SkyData { Mode = SkyMode.Gradient, Top = "#7088B0", Bottom = "#E0E8F0", FadeColour = "#D8E0EC", FadeStart = 0.5f },
            Clouds = new CloudsData { Height = 50f, Density = 0.6f, Colour = "#E8ECF2", ShadowColour = "#A8B4C8", Layer = CloudLayer.Above },
        },

        EnvironmentPreset.LavaWorld => new EnvironmentData
        {
            Preset = preset,
            Ground = Ground(GroundPattern.Cracks, "Lava", 24f),
            Sky = new SkyData { Mode = SkyMode.Gradient, Top = "#200808", Bottom = "#A03010", HorizonHaze = "#FF6020", FadeColour = "#601808", FadeStart = 0.5f },
            Backdrop = [new SunBackdrop { Azimuth = -25f, Elevation = 25f, Size = 9f, Colour = "#FFE0A0", GlowColour = "#FF5010" }],
        },

        EnvironmentPreset.NightCity => new EnvironmentData
        {
            Preset = preset,
            Ground = Ground(GroundPattern.Grid, "Metal", 16f) with { Colours = ["#1A1E2A", "#30E0FF"], Scheme = null },
            Sky = new SkyData { Mode = SkyMode.Gradient, Top = "#05060E", Bottom = "#1A1A3A", HorizonHaze = "#4030A0", FadeColour = "#101020", FadeStart = 0.5f },
            Backdrop = [new MoonBackdrop { Azimuth = 20f, Elevation = 30f, Size = 6f, Phase = 0.35f }],
            Stars = new StarsData { Density = 0.6f, Layers = 2, Twinkle = 0.5f, Streak = 0f },
        },

        EnvironmentPreset.Space => new EnvironmentData
        {
            Preset = preset,
            Ground = Ground(GroundPattern.Flat, "Metal", 20f) with { Mode = GroundMode.None },
            Sky = new SkyData { Mode = SkyMode.Off, Top = "#000000", Bottom = "#000000" },
            Stars = new StarsData { Density = 1.2f },
            Backdrop = [new SunBackdrop { Azimuth = 40f, Elevation = 10f, Size = 5f }],
        },

        EnvironmentPreset.DeepSpaceNebula => new EnvironmentData
        {
            Preset = preset,
            Ground = Ground(GroundPattern.Flat, "Alien", 20f) with { Mode = GroundMode.None },
            Sky = new SkyData { Mode = SkyMode.Off, Top = "#000000", Bottom = "#000000" },
            Stars = new StarsData { Density = 1.5f, Colour = "#E0D8FF" },
            Backdrop =
            [
                new NebulaBackdrop { Azimuth = -10f, Elevation = 8f, Size = 60f, ColourA = "#8040C0", ColourB = "#30A0D0", Seed = 3 },
                new NebulaBackdrop { Azimuth = 50f, Elevation = -12f, Size = 35f, ColourA = "#C04080", ColourB = "#6040C0", Seed = 8 },
            ],
        },

        EnvironmentPreset.AsteroidField => new EnvironmentData
        {
            Preset = preset,
            Ground = Ground(GroundPattern.Flat, "Metal", 20f) with { Mode = GroundMode.None },
            Sky = new SkyData { Mode = SkyMode.Off, Top = "#000000", Bottom = "#000000" },
            Stars = new StarsData { Density = 1f },
            Backdrop =
            [
                new MoonBackdrop { Azimuth = -20f, Elevation = 15f, Size = 14f, Phase = 0.6f, Colour = "#B0A898", CraterSeed = 4 },
                new SunBackdrop { Azimuth = 60f, Elevation = 25f, Size = 4f },
            ],
        },

        _ => new EnvironmentData { Preset = preset },
    };

    private static GroundData Ground(GroundPattern pattern, string scheme, float scale) => new()
    {
        Pattern = pattern,
        Scheme = scheme,
        Colours = [.. Schemes[scheme]],
        PatternScale = scale,
    };
}
