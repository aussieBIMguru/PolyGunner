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
    StormCity,
    SnowMoon,
    AshWastes,

    // ---- Round 8 ----
    Jungle,
    SpaceOcean,
    Lunar,
    SnowDay,
    DarkSpace,
    MoltenWorld,
    StationSpace,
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
        EnvironmentPreset.StormCity => "Storm City (night, rain)",
        EnvironmentPreset.SnowMoon => "Snow Moon (night, snow)",
        EnvironmentPreset.AshWastes => "Ash Wastes (dark, ash)",
        EnvironmentPreset.Jungle => "Jungle Canopy",
        EnvironmentPreset.SpaceOcean => "Space Ocean (green nebula)",
        EnvironmentPreset.Lunar => "Lunar (night, earthrise)",
        EnvironmentPreset.SnowDay => "Snow Day (snowfall)",
        EnvironmentPreset.DarkSpace => "Dark Space (black)",
        EnvironmentPreset.MoltenWorld => "Molten World (red haze)",
        EnvironmentPreset.StationSpace => "Station Space (armada)",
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

        // The dark presets set their sky a little brighter than it should look: Darkness dims it on the way to the screen.
        EnvironmentPreset.StormCity => new EnvironmentData
        {
            Preset = preset,
            Ground = Ground(GroundPattern.Grid, "Metal", 16f) with { Colours = ["#262A36", "#3A4050", "#40C8E8"], Scheme = null },
            Sky = new SkyData { Mode = SkyMode.Gradient, Top = "#141828", Bottom = "#3A4058", HorizonHaze = "#5A5A80", FadeColour = "#202436", FadeStart = 0.45f },
            Clouds = new CloudsData { Height = 70f, Density = 0.55f, Colour = "#4A5068", ShadowColour = "#2A2E40", Layer = CloudLayer.Above },
            CullDistance = 160f,
            Darkness = 0.7f,
            Weather = new WeatherData { Kind = WeatherKind.Rain, Intensity = 0.75f, Wind = 3f, Lightning = true },
        },

        EnvironmentPreset.SnowMoon => new EnvironmentData
        {
            Preset = preset,
            Ground = Ground(GroundPattern.Patchwork, "Snow", 24f),
            Sky = new SkyData { Mode = SkyMode.Gradient, Top = "#101830", Bottom = "#405880", HorizonHaze = "#7088B0", FadeColour = "#283850", FadeStart = 0.5f },
            Backdrop =
            [
                new PlanetBackdrop { Azimuth = -25f, Elevation = 22f, Size = 22f },
            ],
            Stars = new StarsData { Density = 0.8f, Twinkle = 0.4f, Streak = 0f },
            Darkness = 0.6f,
            Weather = new WeatherData { Kind = WeatherKind.Snow, Intensity = 0.6f, Wind = 2.5f },
        },

        EnvironmentPreset.AshWastes => new EnvironmentData
        {
            Preset = preset,
            Ground = Ground(GroundPattern.Cracks, "Lava", 26f) with { Colours = ["#2E2422", "#3C2E2A", "#E05A10", "#FF9A30"], Scheme = null },
            Sky = new SkyData { Mode = SkyMode.Gradient, Top = "#2A1814", Bottom = "#8A3818", HorizonHaze = "#D06020", FadeColour = "#4A2014", FadeStart = 0.45f },
            Backdrop = [new SunBackdrop { Azimuth = 30f, Elevation = 12f, Size = 7f, Colour = "#FFB070", GlowColour = "#C03010", GlowSize = 2.6f }],
            Darkness = 0.5f,
            Weather = new WeatherData { Kind = WeatherKind.Ash, Intensity = 0.7f, Wind = 1.5f },
        },

        // ---- Round 8 ----
        EnvironmentPreset.Jungle => new EnvironmentData
        {
            // The "ground" is the top of the canopy: a dense green floor of crowns just under the flight box.
            Preset = preset,
            Ground = Ground(GroundPattern.Patchwork, "Grass", 14f) with { Colours = ["#1E5A2A", "#2A7034", "#174A22", "#3A8A3A"], Scheme = null },
            Sky = new SkyData { Mode = SkyMode.Gradient, Top = "#4A8CC8", Bottom = "#C8E0C0", HorizonHaze = "#A8D0A0", FadeColour = "#7AA880", FadeStart = 0.5f },
            Clouds = new CloudsData { Height = 55f, Density = 0.3f, Layer = CloudLayer.Above },
            Backdrop = [new SunBackdrop { Azimuth = 20f, Elevation = 35f, Size = 6f }],
        },

        EnvironmentPreset.SpaceOcean => new EnvironmentData
        {
            Preset = preset,
            Ground = Ground(GroundPattern.Flat, "Alien", 20f) with { Mode = GroundMode.None },
            Sky = new SkyData { Mode = SkyMode.Gradient, Top = "#021810", Bottom = "#0A3A2A", FadeColour = "#0E4A36", FadeStart = 0.35f },
            Stars = new StarsData { Density = 0.8f, Colour = "#A0FFD0", Twinkle = 0.6f, Streak = 0.5f },
            Backdrop =
            [
                new NebulaBackdrop { Azimuth = 0f, Elevation = 5f, Size = 70f, ColourA = "#10804A", ColourB = "#20A0A0", Seed = 21 },
                new NebulaBackdrop { Azimuth = -60f, Elevation = -20f, Size = 40f, ColourA = "#307040", ColourB = "#1A5070", Seed = 22 },
            ],
            CullDistance = 150f,
        },

        EnvironmentPreset.Lunar => new EnvironmentData
        {
            Preset = preset,
            Ground = Ground(GroundPattern.Plates, "Metal", 26f) with { Colours = ["#8A8A88", "#6E6E6C", "#9C9C98"], Scheme = null },
            Sky = new SkyData { Mode = SkyMode.Solid, Top = "#000000", Bottom = "#000000", HorizonHaze = "#202430" },
            Stars = new StarsData { Density = 1.2f, Twinkle = 0.2f, Streak = 0f },
            Backdrop =
            [
                new PlanetBackdrop { Azimuth = -20f, Elevation = 18f, Size = 26f, Planet = new PlanetParams { Radius = 6f, Primary = "#1A5AB0", Secondary = "#3F8F4A", Tertiary = "#F0F6FF", Pattern = PlanetPattern.Continents, PatternSeed = 3, Atmosphere = "#80C0FF" } },
                new SunBackdrop { Azimuth = 70f, Elevation = 30f, Size = 4f },
            ],
            Darkness = 0.35f,
        },

        EnvironmentPreset.SnowDay => new EnvironmentData
        {
            Preset = preset,
            Ground = Ground(GroundPattern.Patchwork, "Snow", 22f),
            Sky = new SkyData { Mode = SkyMode.Gradient, Top = "#8098C0", Bottom = "#E8EEF4", HorizonHaze = "#F0F4F8", FadeColour = "#DCE4EE", FadeStart = 0.5f },
            Clouds = new CloudsData { Height = 50f, Density = 0.55f, Colour = "#F0F2F6", ShadowColour = "#B8C2D2", Layer = CloudLayer.Above },
            Weather = new WeatherData { Kind = WeatherKind.Snow, Intensity = 0.45f, Wind = 2f },
        },

        EnvironmentPreset.DarkSpace => new EnvironmentData
        {
            Preset = preset,
            Ground = Ground(GroundPattern.Flat, "Metal", 20f) with { Mode = GroundMode.None },
            Sky = new SkyData { Mode = SkyMode.Off, Top = "#000000", Bottom = "#000000", FadeColour = "#000000", FadeStart = 0.4f },
            Stars = new StarsData { Density = 0.4f, Colour = "#C0B8D8", Twinkle = 0.5f },
            Backdrop = [new NebulaBackdrop { Azimuth = 30f, Elevation = 10f, Size = 50f, ColourA = "#201030", ColourB = "#100818", Seed = 31 }],
            Darkness = 0.85f,
            CullDistance = 140f,
        },

        EnvironmentPreset.MoltenWorld => new EnvironmentData
        {
            Preset = preset,
            Ground = Ground(GroundPattern.Cracks, "Lava", 20f) with { Colours = ["#FF6A10", "#E04A08", "#3A1A10", "#FFB030"], Scheme = null },
            Sky = new SkyData { Mode = SkyMode.Gradient, Top = "#300806", Bottom = "#C04010", HorizonHaze = "#FF7020", FadeColour = "#802010", FadeStart = 0.45f },
            Backdrop = [new SunBackdrop { Azimuth = -15f, Elevation = 20f, Size = 12f, Colour = "#FFD080", GlowColour = "#FF3010", GlowSize = 2.4f }],
            Darkness = 0.2f,
            Weather = new WeatherData { Kind = WeatherKind.Ash, Intensity = 0.35f, Wind = 1f },
        },

        EnvironmentPreset.StationSpace => new EnvironmentData
        {
            Preset = preset,
            Ground = Ground(GroundPattern.Flat, "Metal", 20f) with { Mode = GroundMode.None },
            Sky = new SkyData { Mode = SkyMode.Off, Top = "#000000", Bottom = "#000000" },
            Stars = new StarsData { Density = 1.1f, Colour = "#FFE0D0" },
            Backdrop =
            [
                new PlanetBackdrop { Azimuth = 25f, Elevation = -15f, Size = 34f, Planet = new PlanetParams { Radius = 9f, Primary = "#5A2A20", Secondary = "#8A3A20", Tertiary = "#C07040", Pattern = PlanetPattern.Gas } },
                new SunBackdrop { Azimuth = -50f, Elevation = 20f, Size = 5f, Colour = "#FFE8D0", GlowColour = "#FF8040" },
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
