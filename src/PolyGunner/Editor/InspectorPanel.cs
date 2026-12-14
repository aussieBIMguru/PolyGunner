using System.Numerics;
using ImGuiNET;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Crew;
using PolyGunner.Game.Data;
using PolyGunner.Game.Editing;
using PolyGunner.Game.Enemies;

namespace PolyGunner.Editor;

/// <summary>
/// The Inspector: every field of the selected item(s); with nothing selected, the level's own settings and its
/// Environment tab (preset dropdown, ground, sky, clouds, backdrop, stars).
/// </summary>
internal static class InspectorPanel
{
    /// <summary>A tab to bring to the front once ("Level", "Environment" or "Briefing"), for documentation screenshots.</summary>
    public static string? ShowTab { get; set; }

    public static void Draw(EditorDocument doc, LevelViewport viewport, Action previewBriefing, MusicPicker music)
    {
        if (doc.Level is not { } level)
        {
            ImGui.TextDisabled("No level open.");
            return;
        }

        List<PlacementRef> selection = [.. doc.Selection.Where(s => Placements.Exists(level, s))];
        if (selection.Count == 1)
        {
            DrawItem(doc, level, selection[0]);
            return;
        }

        if (selection.Count > 1)
        {
            DrawMany(doc, level, selection);
            return;
        }

        if (ImGui.BeginTabBar("##levelTabs"))
        {
            if (Tab("Level"))
            {
                DrawLevel(doc, level, viewport, music);
                ImGui.EndTabItem();
            }

            if (Tab("Environment"))
            {
                DrawEnvironment(doc, level, music);
                ImGui.EndTabItem();
            }

            if (Tab("Briefing"))
            {
                BriefingPanel.Draw(doc, level, previewBriefing);
                ImGui.EndTabItem();
            }

            ImGui.EndTabBar();
            ShowTab = null;
        }
    }

    // A tab item; brought to the front on the one frame ShowTab names it. (ImGui.NET only takes flags with an open
    // flag, which adds a close button, so that overload is used for that one frame only.)
    private static bool Tab(string label)
    {
        if (!string.Equals(ShowTab, label, StringComparison.OrdinalIgnoreCase))
        {
            return ImGui.BeginTabItem(label);
        }

        bool open = true;
        return ImGui.BeginTabItem(label, ref open, ImGuiTabItemFlags.SetSelected);
    }

    // ---- One item -------------------------------------------------------------------------------------

    private static void DrawItem(EditorDocument doc, LevelFile level, PlacementRef item)
    {
        ImGui.TextColored(new Vector4(1f, 0.85f, 0.3f, 1f), Placements.Label(level, item));
        ImGui.Separator();
        Widgets.Float(doc, "At##item", Placements.GetAt(level, item), v => Placements.SetAt(level, item, v), 1f, 0f, 100000f, "%.0f");
        PlacementsData p = level.Placements;
        // Crew events are best written for a slot ("Wingmate 2"), so they suit whatever squad the player puts together;
        // a named pilot still works, with a stand-in if they're not flying.
        string[] squad = [.. SquadSetup.Slots.Skip(1).Select(s => s.Value), .. Roster.All.Select(p => p.Value)];

        switch (item.Kind)
        {
            case PlacementKind.Prop:
            {
                PropPlacement prop = p.Props[item.Index];
                Widgets.Enum(doc, "Kind##prop", prop.Kind, v => prop.Kind = v);
                Widgets.Float(doc, "X##prop", prop.X, v => prop.X = v, 0.1f);
                Widgets.Float(doc, "Y##prop", prop.Y, v => prop.Y = v, 0.1f);
                Widgets.Help(PropPlacementKinds.IsBoxCentred(prop.Kind) ? "Centred on (X, Y) in the screen box." : "Height above the ground (or box height in space).");
                Widgets.Float(doc, "Yaw##prop", prop.Yaw, v => prop.Yaw = v, 1f, -180f, 180f, "%.0f deg");
                Widgets.Vector3Field(doc, "Scale##prop", prop.Scale.ToVector3(), v => prop.Scale = Vec3.From(Vector3.Max(v, new Vector3(0.05f))));
                if (prop.Kind == PropPlacementKind.Shutter)
                {
                    Widgets.Enum(doc, "Arrow##prop", (ShutterArrow)Math.Clamp(prop.Variant, 0, 3), v => prop.Variant = (int)v);
                    Widgets.Help("Which way it slides (75%) as the player nears. Shooting it flips the arrow.");
                }
                else if (prop.Kind == PropPlacementKind.LavaPlume)
                {
                    Widgets.Int(doc, "Timing##prop", prop.Variant, v => prop.Variant = v, 0, 6);
                    Widgets.Help("Shifts the vent's place in its 4.2 s cycle (0-6), so neighbours blow in turn.");
                }
                else if (PropPlacementKinds.IsInteractive(prop.Kind))
                {
                    Widgets.Help(prop.Kind switch
                    {
                        PropPlacementKind.HangarDoor => "A tunnel with a door across its mouth; six hits on the lock roll it up.",
                        PropPlacementKind.CycleGate => "One hit on the lock starts the doors opening and shutting on a rhythm.",
                        _ => "Four hits on the lock open the doors for good.",
                    });
                }
                break;
            }

            case PlacementKind.Wave:
            {
                WavePlacement wave = p.Waves[item.Index];
                Widgets.Enum(doc, "Enemy##wave", wave.Kind, v => wave.Kind = v);
                Widgets.Int(doc, "Count##wave", wave.Count, v => wave.Count = v, 1, 24);
                Widgets.Vector2Field(doc, "Offset##wave", wave.Offset.ToVector2(), v => wave.Offset = Vec2.From(v));
                Widgets.Vector2Field(doc, "Step##wave", wave.Step.ToVector2(), v => wave.Step = Vec2.From(v));
                Widgets.Float(doc, "Ahead##wave", wave.Ahead, v => wave.Ahead = v, 1f, -200f, 600f, "%.0f");
                Widgets.Help("How far ahead of the player the wave appears when it triggers.");
                Widgets.Float(doc, "Ahead step##wave", wave.AheadStep, v => wave.AheadStep = v, 0.5f, -100f, 100f);
                Widgets.Float(doc, "Direction##wave", wave.Direction, v => wave.Direction = v, 0.1f, -1f, 1f);
                string[] bonusNames = ["None", .. Enum.GetNames<PickupKind>()];
                int bonus = wave.Bonus is { } b ? (int)b + 1 : 0;
                if (ImGui.Combo("Bonus##wave", ref bonus, bonusNames, bonusNames.Length))
                {
                    PickupKind? chosen = bonus == 0 ? null : (PickupKind)(bonus - 1);
                    doc.Edit("wave.bonus", false, _ => wave.Bonus = chosen);
                }

                break;
            }

            case PlacementKind.Tail:
            {
                TailPlacement tail = p.Tails[item.Index];
                Widgets.Int(doc, "Count##tail", tail.Count, v => tail.Count = v, 1, 8);
                Widgets.Vector2Field(doc, "Offset##tail", tail.Offset.ToVector2(), v => tail.Offset = Vec2.From(v));
                Widgets.Vector2Field(doc, "Step##tail", tail.Step.ToVector2(), v => tail.Step = Vec2.From(v));
                ImGui.TextWrapped("Chasers come up from behind, sit on your tail, and overshoot if you brake.");
                break;
            }

            case PlacementKind.CrewEvent:
            {
                CrewEventPlacement crew = p.CrewEvents[item.Index];
                Widgets.Enum(doc, "Kind##crew", crew.Kind, v => crew.Kind = v);
                Widgets.Choice(doc, "Who##crew", crew.Who, squad, v => crew.Who = v);
                break;
            }

            case PlacementKind.Assist:
            {
                AssistPlacement assist = p.Assists[item.Index];
                Widgets.Choice(doc, "Who##assist", assist.Who ?? "Any", ["Any", .. squad], v => assist.Who = v == "Any" ? null : v);
                ImGui.TextWrapped("If that wingmate (or anyone, for Any) is still flying, they swoop in and take out a target.");
                break;
            }

            case PlacementKind.ScatterZone:
            {
                ScatterZone zone = p.ScatterZones[item.Index];
                Widgets.Check(doc, "Whole level##zone", zone.WholeLevel, v => zone.WholeLevel = v);
                if (!zone.WholeLevel)
                {
                    Widgets.Float(doc, "Length##zone", zone.Length, v => zone.Length = MathF.Max(10f, v), 5f, 10f, 20000f, "%.0f");
                }

                Widgets.Int(doc, "Seed##zone", zone.Seed, v => zone.Seed = v);
                Widgets.Float(doc, "Density##zone", zone.Density, v => zone.Density = MathF.Max(0.05f, v), 0.02f, 0.05f, 4f, "%.2f");
                ImGui.Text("Puts down:");
                foreach (ScatterKind kind in Enum.GetValues<ScatterKind>())
                {
                    Widgets.Check(doc, $"{kind}##zoneKind", zone.Kinds.Contains(kind), on =>
                    {
                        if (on && !zone.Kinds.Contains(kind))
                        {
                            zone.Kinds.Add(kind);
                        }
                        else if (!on)
                        {
                            zone.Kinds.Remove(kind);
                        }
                    });
                }

                ImGui.TextWrapped("Pillar, Block and Arch need ground. Armada lines the route with capital ships: shoot out their windows to sink them.");
                break;
            }
        }

        ImGui.Spacing();
        if (ImGui.Button("Delete"))
        {
            doc.DeleteSelection();
        }

        ImGui.SameLine();
        if (item.Kind is not (PlacementKind.Midway or PlacementKind.PreBoss or PlacementKind.Goal) && ImGui.Button("Duplicate"))
        {
            doc.DuplicateSelection();
        }
    }

    private static void DrawMany(EditorDocument doc, LevelFile level, List<PlacementRef> selection)
    {
        ImGui.TextColored(new Vector4(1f, 0.85f, 0.3f, 1f), $"{selection.Count} items selected");
        ImGui.Separator();
        ImGui.Text("Move along the rail:");
        foreach (float step in new[] { -100f, -10f, 10f, 100f })
        {
            if (ImGui.Button($"{step:+0;-0}##shift{step}"))
            {
                doc.MoveSelection(step, false);
            }

            ImGui.SameLine();
        }

        ImGui.NewLine();

        List<PlacementRef> boxed = [.. selection.Where(s => Placements.GetBox(level, s) is not null)];
        if (boxed.Count > 0)
        {
            ImGui.Text($"Box position ({boxed.Count} items):");
            Vector2 first = Placements.GetBox(level, boxed[0])!.Value;
            Widgets.Float(doc, "X (all)##many", first.X, v => boxed.ForEach(s => Placements.SetBox(level, s, Placements.GetBox(level, s)!.Value with { X = v })), 0.1f);
            Widgets.Float(doc, "Y (all)##many", first.Y, v => boxed.ForEach(s => Placements.SetBox(level, s, Placements.GetBox(level, s)!.Value with { Y = v })), 0.1f);
        }

        ImGui.Spacing();
        if (ImGui.Button("Delete all"))
        {
            doc.DeleteSelection();
        }

        ImGui.SameLine();
        if (ImGui.Button("Duplicate all"))
        {
            doc.DuplicateSelection();
        }
    }

    // ---- The level itself -------------------------------------------------------------------------------

    private static void DrawLevel(EditorDocument doc, LevelFile level, LevelViewport viewport, MusicPicker music)
    {
        ImGui.TextDisabled($"id: {level.Id}");
        Widgets.Text(doc, "Name##level", level.Name, v => level.Name = v);
        Widgets.Text(doc, "Planet name##level", level.PlanetName ?? string.Empty, v => level.PlanetName = v.Length == 0 ? null : v);
        Widgets.Help("Shown on the briefing. Empty: the galaxy body's name.");
        Widgets.Enum(doc, "Mode##level", level.Mode, v => level.Mode = v);
        if (level.Mode == LevelMode.Dogfight)
        {
            Widgets.Enum(doc, "Dogfight goal##level", level.DogfightGoal, v => level.DogfightGoal = v);
            Widgets.Help("Aces: shoot down every ace. Station: knock out the Fangship's ten guns; the aces launch as they fall.");
        }

        Widgets.Float(doc, "Base speed##level", level.Rail.BaseSpeed, v => level.Rail.BaseSpeed = v, 0.5f, 10f, 150f);
        Widgets.Check(doc, "Random assists##level", level.RandomAssists, v => level.RandomAssists = v);

        ImGui.SeparatorText("Checkpoints");
        Widgets.Float(doc, "Goal##cp", level.Placements.Checkpoints.Goal, v => level.Placements.Checkpoints.Goal = MathF.Max(1f, v), 5f, 1f, 100000f, "%.0f");
        OptionalDistance(doc, "Midway##cp", level.Placements.Checkpoints.Midway, level.Placements.Checkpoints.Goal * 0.5f, v => level.Placements.Checkpoints.Midway = v);
        OptionalDistance(doc, "Pre-boss##cp", level.Placements.Checkpoints.PreBoss, level.Placements.Checkpoints.Goal * 0.88f, v => level.Placements.Checkpoints.PreBoss = v);

        ImGui.SeparatorText("Boss");
        string[] bossNames = [.. BossCatalog.All.Select(b => b.Name)];
        int bossIndex = Math.Max(0, BossCatalog.All.ToList().FindIndex(b => b.Id == level.Boss));
        if (ImGui.Combo("Boss##level", ref bossIndex, bossNames, bossNames.Length))
        {
            string chosen = BossCatalog.All[bossIndex].Id;
            doc.Edit("level.boss", false, _ => level.Boss = chosen);
        }

        Widgets.Help("Fought when the player reaches the goal; the level ends when it's beaten. None: the level ends at the goal.");

        if (BossCatalog.HasBoss(level.Boss))
        {
            string? theme = MusicTracks.BossThemeFor(level.Boss);
            bool overridden = !string.IsNullOrWhiteSpace(level.BossMusic);
            if (ImGui.Checkbox("Own boss music##level", ref overridden))
            {
                string? value = overridden ? theme ?? MusicTracks.Action : null;
                doc.Edit("level.bossMusic", false, _ => level.BossMusic = value);
            }

            if (!string.IsNullOrWhiteSpace(level.BossMusic))
            {
                music.Draw(doc, "Boss music##level", level.BossMusic, v => level.BossMusic = v);
            }
            else
            {
                ImGui.TextDisabled($"Boss theme: {MusicTracks.Find(theme)?.Name ?? "(none)"}");
            }

            Widgets.Help("The boss brings its own theme when the fight starts. Tick to pick a different track for this level.");
            DrawBossPilot(doc, level);
        }

        ImGui.SeparatorText("Scatter zones (procedural)");
        int wholeZones = level.Placements.ScatterZones.Count(z => z.WholeLevel);
        ImGui.TextWrapped($"{level.Placements.ScatterZones.Count} zones ({wholeZones} whole-level). Place one from the palette, then pick what it puts down in its inspector.");
        if (ImGui.Button("Add whole-level zone##zones"))
        {
            doc.Edit("zones.add", false, _ => level.Placements.ScatterZones.Add(new ScatterZone { WholeLevel = true, Seed = 1 + level.Placements.ScatterZones.Count }));
        }

        ImGui.SeparatorText("Rail");
        ImGui.Text($"{level.Rail.ControlPoints.Count} control points, {LevelEditing.RailLength(level):0} units, {LevelEditing.DurationSeconds(level) / 60f:0.0} min");
        ImGui.TextWrapped("Drag points in the plan inset (top right of the view). Double-click the line to add a point; Del removes the selected one.");
        if (ImGui.Button("New weaving rail..."))
        {
            ImGui.OpenPopup("##newRail");
        }

        if (ImGui.BeginPopup("##newRail"))
        {
            ImGui.InputInt("Points", ref _newRailPoints);
            ImGui.InputInt("Seed", ref _newRailSeed);
            _newRailPoints = Math.Clamp(_newRailPoints, 3, 200);
            if (ImGui.Button("Replace rail"))
            {
                int points = _newRailPoints, seed = _newRailSeed;
                doc.Edit("rail.new", false, _ => level.Rail.ControlPoints = LevelEditing.WeavingRail(points, seed));
                ImGui.CloseCurrentPopup();
            }

            ImGui.EndPopup();
        }

        if (viewport.SelectedRailPoint is int index && index >= 0 && index < level.Rail.ControlPoints.Count)
        {
            Vec3 point = level.Rail.ControlPoints[index];
            Widgets.Vector3Field(doc, $"Point {index}##railPoint", point.ToVector3(), v => level.Rail.ControlPoints[index] = Vec3.From(v), 1f);
        }
    }

    /// <summary>
    /// Who flies the boss (the boss's own pilot, nobody, or any boss pilot or Fang ace) and, per cue, the level's own
    /// lines in place of the built-in ones (one per row; empty keeps the built-in lines).
    /// </summary>
    private static void DrawBossPilot(EditorDocument doc, LevelFile level)
    {
        PilotId? fallback = BossPilots.DefaultFor(level.Boss);
        string defaultLabel = fallback is { } f ? $"Boss's own ({Roster.Profile(f).Name})" : "Boss's own (none)";
        List<string> ids = [string.Empty, BossPilots.None, .. BossPilots.Choosable.Select(p => p.Value)];
        string[] names = [defaultLabel, "Nobody (silent)", .. BossPilots.Choosable.Select(p => Roster.Profile(p).Name)];
        string current = level.BossPilot?.Pilot ?? string.Empty;
        int index = Math.Max(0, ids.IndexOf(current));
        if (ImGui.Combo("Pilot##bossPilot", ref index, names, names.Length))
        {
            string chosen = ids[index];
            doc.Edit("level.bossPilot", false, _ =>
            {
                level.BossPilot ??= new BossPilotData();
                level.BossPilot.Pilot = chosen.Length == 0 ? null : chosen;
                if (level.BossPilot.Pilot is null && level.BossPilot.Lines.Count == 0)
                {
                    level.BossPilot = null;
                }
            });
        }

        Widgets.Help("Who talks on the radio during the fight: taunts, reactions to hits, the dying line. Any boss can have one.");

        PilotId? pilot = BossPilots.Resolve(level.Boss, level.BossPilot);
        if (pilot is not { } speaker || !ImGui.TreeNode("Pilot lines##bossPilot"))
        {
            return;
        }

        foreach (BossPilotCue cue in Enum.GetValues<BossPilotCue>())
        {
            string key = cue.ToString();
            List<string>? own = level.BossPilot?.Lines.GetValueOrDefault(key);
            string text = own is null ? string.Empty : string.Join('\n', own);
            ImGui.TextDisabled($"{cue}: {(own is null ? "built-in" : $"{own.Count} own")}");
            if (ImGui.InputTextMultiline($"##bossLines{key}", ref text, 2048, new System.Numerics.Vector2(-1f, 54f)))
            {
                string value = text;
                doc.Edit($"bossPilot.lines.{key}", ImGui.IsItemActive(), _ =>
                {
                    level.BossPilot ??= new BossPilotData();
                    List<string> lines = [.. value.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Trim().Length > 0)];
                    if (lines.Count == 0)
                    {
                        level.BossPilot.Lines.Remove(key);
                    }
                    else
                    {
                        level.BossPilot.Lines[key] = lines;
                    }
                });
            }

            if (own is null && ImGui.IsItemHovered())
            {
                ImGui.SetTooltip(string.Join('\n', BossPilots.Lines(speaker, cue)));
            }
        }

        ImGui.TextDisabled("One line per row, at most 90 characters. {lead} is the player's name.");
        ImGui.TreePop();
    }

    private static int _newRailPoints = 30;
    private static int _newRailSeed = 1;

    private static void OptionalDistance(EditorDocument doc, string label, float? value, float fallback, Action<float?> set)
    {
        bool on = value is not null;
        if (ImGui.Checkbox($"##{label}.on", ref on))
        {
            bool enabled = on;
            doc.Edit(label + ".on", false, _ => set(enabled ? MathF.Round(fallback / 10f) * 10f : null));
        }

        ImGui.SameLine();
        if (value is { } v)
        {
            Widgets.Float(doc, label, v, x => set(x), 5f, 0f, 100000f, "%.0f");
        }
        else
        {
            ImGui.TextDisabled(label.Split("##")[0] + " (none)");
        }
    }

    // ---- Environment ------------------------------------------------------------------------------------

    private static void DrawEnvironment(EditorDocument doc, LevelFile level, MusicPicker music)
    {
        EnvironmentData env = level.Environment;

        // Preset: fills every field; all still editable afterwards.
        EnvironmentPreset[] presets = Enum.GetValues<EnvironmentPreset>();
        string[] presetNames = [.. presets.Select(EnvironmentPresets.DisplayName)];
        int presetIndex = env.Preset is { } preset ? Array.IndexOf(presets, preset) : -1;
        if (ImGui.Combo("Preset##env", ref presetIndex, presetNames, presetNames.Length) && presetIndex >= 0)
        {
            EnvironmentPreset chosen = presets[presetIndex];
            doc.Edit("env.preset", false, _ => LevelEditing.ApplyPreset(level, chosen));
        }

        Widgets.Help("Fills in every field below. You can still change any of them.");
        Widgets.Float(doc, "Cull distance##env", env.CullDistance, v => env.CullDistance = v, 1f, 60f, 400f, "%.0f");
        music.Draw(doc, "Music##env", env.Music, v => env.Music = v);
        Widgets.Help("The level's track; it starts from the top at the level start and on every restart. Play listens to it.");

        if (ImGui.CollapsingHeader("Ground", ImGuiTreeNodeFlags.DefaultOpen))
        {
            GroundData ground = env.Ground;
            Widgets.Enum(doc, "Mode##ground", ground.Mode, v => ground.Mode = v);
            Widgets.Help("None means space: no ground, no ground collision, and a crash explodes in mid-air.");
            if (ground.Mode == GroundMode.Planet)
            {
                Widgets.Enum(doc, "Pattern##ground", ground.Pattern, v => ground.Pattern = v);
                string[] schemes = [.. EnvironmentPresets.Schemes.Keys];
                int schemeIndex = ground.Scheme is { } s ? Array.IndexOf(schemes, s) : -1;
                if (ImGui.Combo("Scheme##ground", ref schemeIndex, schemes, schemes.Length) && schemeIndex >= 0)
                {
                    string scheme = schemes[schemeIndex];
                    doc.Edit("ground.scheme", false, _ =>
                    {
                        ground.Scheme = scheme;
                        ground.Colours = [.. EnvironmentPresets.Schemes[scheme]];
                    });
                }

                for (int i = 0; i < ground.Colours.Count; i++)
                {
                    int index = i;
                    Widgets.Colour(doc, $"Colour {i + 1}##ground{i}", ground.Colours[i], v =>
                    {
                        ground.Colours[index] = v;
                        ground.Scheme = null;
                    });
                }

                if (ground.Colours.Count < 4 && ImGui.SmallButton("+ colour"))
                {
                    doc.Edit("ground.addColour", false, _ => ground.Colours.Add(ground.Colours[^1]));
                }

                if (ground.Colours.Count > 2)
                {
                    ImGui.SameLine();
                    if (ImGui.SmallButton("- colour"))
                    {
                        doc.Edit("ground.removeColour", false, _ => ground.Colours.RemoveAt(ground.Colours.Count - 1));
                    }
                }

                Widgets.Float(doc, "Pattern scale##ground", ground.PatternScale, v => ground.PatternScale = v, 0.5f, 8f, 200f);
                Widgets.Int(doc, "Seed##ground", ground.Seed, v => ground.Seed = v);
            }
        }

        if (ImGui.CollapsingHeader("Sky", ImGuiTreeNodeFlags.DefaultOpen))
        {
            SkyData sky = env.Sky;
            Widgets.Enum(doc, "Mode##sky", sky.Mode, v => sky.Mode = v);
            if (sky.Mode != SkyMode.Off)
            {
                Widgets.Colour(doc, "Top##sky", sky.Top, v => sky.Top = v);
                if (sky.Mode == SkyMode.Gradient)
                {
                    Widgets.Colour(doc, "Bottom##sky", sky.Bottom, v => sky.Bottom = v);
                }

                Widgets.OptionalColour(doc, "Horizon haze##sky", sky.HorizonHaze, sky.Bottom, v => sky.HorizonHaze = v);
            }

            Widgets.OptionalColour(doc, "Distance fade##sky", sky.FadeColour, sky.Bottom, v => sky.FadeColour = v);
            if (sky.FadeColour is not null)
            {
                Widgets.Float(doc, "Fade start##sky", sky.FadeStart, v => sky.FadeStart = v, 0.01f, 0f, 0.95f, "%.2f");
                Widgets.Help("Fraction of the cull distance where distant things start fading.");
            }
        }

        if (ImGui.CollapsingHeader("Night and weather"))
        {
            Widgets.Float(doc, "Darkness##env", env.Darkness, v => env.Darkness = Math.Clamp(v, 0f, 1f), 0.01f, 0f, 1f, "%.2f");
            Widgets.Help("0 is daylight. Higher dims the sun and sky; shots, lava and enemies light their surroundings, and skyscraper windows light up.");

            bool weatherOn = env.Weather is not null;
            if (ImGui.Checkbox("Weather on##weather", ref weatherOn))
            {
                bool enabled = weatherOn;
                doc.Edit("weather.on", false, _ => env.Weather = enabled ? new WeatherData() : null);
            }

            if (env.Weather is { } weather)
            {
                Widgets.Enum(doc, "Kind##weather", weather.Kind, v => weather.Kind = v);
                Widgets.Float(doc, "Intensity##weather", weather.Intensity, v => weather.Intensity = Math.Clamp(v, 0f, 1f), 0.01f, 0f, 1f, "%.2f");
                Widgets.Float(doc, "Wind##weather", weather.Wind, v => weather.Wind = v, 0.1f, -20f, 20f);
                if (weather.Kind == WeatherKind.Rain)
                {
                    Widgets.Check(doc, "Lightning##weather", weather.Lightning, v => weather.Lightning = v);
                }
            }
        }

        if (ImGui.CollapsingHeader("Fog zones"))
        {
            ImGui.TextWrapped("Stretches of fog along the rail: a snowstorm, red haze, green murk, black fog. Each thickens over its ramp and thins again.");
            for (int i = 0; i < env.FogZones.Count; i++)
            {
                FogZone zone = env.FogZones[i];
                int index = i;
                ImGui.PushID($"fog{i}");
                ImGui.SeparatorText($"Zone {i + 1}");
                Widgets.Float(doc, "At##fog", zone.At, v => zone.At = MathF.Max(0f, v), 5f, 0f, 100000f, "%.0f");
                Widgets.Float(doc, "Length##fog", zone.Length, v => zone.Length = MathF.Max(10f, v), 5f, 10f, 100000f, "%.0f");
                Widgets.Float(doc, "Ramp##fog", zone.Ramp, v => zone.Ramp = MathF.Max(1f, v), 1f, 1f, 1000f, "%.0f");
                Widgets.Colour(doc, "Colour##fog", zone.Colour, v => zone.Colour = v);
                Widgets.Float(doc, "Visibility##fog", zone.Visibility, v => zone.Visibility = MathF.Max(FogZone.MinVisibility, v), 1f, FogZone.MinVisibility, 400f, "%.0f");
                Widgets.Float(doc, "Darken##fog", zone.Darken, v => zone.Darken = Math.Clamp(v, 0f, 1f), 0.01f, 0f, 1f, "%.2f");
                if (ImGui.SmallButton("Remove##fog"))
                {
                    doc.Edit("fog.remove", false, _ => env.FogZones.RemoveAt(index));
                }

                ImGui.PopID();
            }

            if (ImGui.Button("Add fog zone##fog"))
            {
                float at = MathF.Round(LevelEditing.RailLength(level) * 0.4f / 10f) * 10f;
                doc.Edit("fog.add", false, _ => env.FogZones.Add(new FogZone { At = at }));
            }
        }

        if (ImGui.CollapsingHeader("Clouds"))
        {
            bool on = env.Clouds is not null;
            if (ImGui.Checkbox("Clouds on##clouds", ref on))
            {
                bool enabled = on;
                doc.Edit("clouds.on", false, _ => env.Clouds = enabled ? new CloudsData() : null);
            }

            if (env.Clouds is { } clouds)
            {
                Widgets.Enum(doc, "Layer##clouds", clouds.Layer, v => clouds.Layer = v);
                Widgets.Float(doc, "Height##clouds", clouds.Height, v => clouds.Height = v, 0.5f, -200f, 400f);
                Widgets.Float(doc, "Density##clouds", clouds.Density, v => clouds.Density = v, 0.01f, 0f, 1f, "%.2f");
                Widgets.Float(doc, "Size min##clouds", clouds.SizeMin, v => clouds.SizeMin = v, 0.5f, 2f, 200f);
                Widgets.Float(doc, "Size max##clouds", clouds.SizeMax, v => clouds.SizeMax = v, 0.5f, 2f, 300f);
                Widgets.Colour(doc, "Colour##clouds", clouds.Colour, v => clouds.Colour = v);
                Widgets.Colour(doc, "Shadow##clouds", clouds.ShadowColour, v => clouds.ShadowColour = v);
                Widgets.Float(doc, "Drift##clouds", clouds.Drift, v => clouds.Drift = v, 0.1f, -40f, 40f);
            }
        }

        if (ImGui.CollapsingHeader("Backdrop"))
        {
            DrawBackdrop(doc, env);
        }

        if (ImGui.CollapsingHeader("Stars"))
        {
            bool on = env.Stars is not null;
            if (ImGui.Checkbox("Stars on##stars", ref on))
            {
                bool enabled = on;
                doc.Edit("stars.on", false, _ => env.Stars = enabled ? new StarsData() : null);
            }

            if (env.Stars is { } stars)
            {
                Widgets.Float(doc, "Density##stars", stars.Density, v => stars.Density = v, 0.02f, 0f, 2.5f, "%.2f");
                Widgets.Int(doc, "Layers##stars", stars.Layers, v => stars.Layers = v, 1, 3);
                Widgets.Colour(doc, "Tint##stars", stars.Colour, v => stars.Colour = v);
                Widgets.Float(doc, "Twinkle##stars", stars.Twinkle, v => stars.Twinkle = v, 0.01f, 0f, 1f, "%.2f");
                Widgets.Float(doc, "Streak##stars", stars.Streak, v => stars.Streak = v, 0.05f, 0f, 4f, "%.2f");
                Widgets.Help("How far stars stretch into lines while boosting.");
            }
        }
    }

    private static void DrawBackdrop(EditorDocument doc, EnvironmentData env)
    {
        ImGui.TextDisabled($"{env.Backdrop.Count} of {EnvironmentData.MaxBackdrop}");
        if (env.Backdrop.Count < EnvironmentData.MaxBackdrop)
        {
            foreach ((string name, Func<BackdropItem> create) in new (string, Func<BackdropItem>)[]
            {
                ("+ Sun", () => new SunBackdrop()),
                ("+ Moon", () => new MoonBackdrop { Azimuth = 30f }),
                ("+ Planet", () => new PlanetBackdrop { Azimuth = -30f, Size = 14f }),
                ("+ Nebula", () => new NebulaBackdrop { Size = 50f, Elevation = 25f }),
            })
            {
                if (ImGui.SmallButton(name))
                {
                    doc.Edit("backdrop.add", false, _ => env.Backdrop.Add(create()));
                }

                ImGui.SameLine();
            }

            ImGui.NewLine();
        }

        for (int i = 0; i < env.Backdrop.Count; i++)
        {
            BackdropItem item = env.Backdrop[i];
            ImGui.PushID(i);
            bool open = ImGui.TreeNodeEx($"{item.KindName} {i + 1}", ImGuiTreeNodeFlags.DefaultOpen);
            ImGui.SameLine();
            int index = i;
            if (ImGui.SmallButton("Remove"))
            {
                doc.Edit("backdrop.remove", false, _ => env.Backdrop.RemoveAt(index));
                if (open)
                {
                    ImGui.TreePop();
                }

                ImGui.PopID();
                break;
            }

            if (open)
            {
                Widgets.Float(doc, "Azimuth", item.Azimuth, v => item.Azimuth = v, 0.5f, -180f, 180f, "%.0f deg");
                Widgets.Float(doc, "Elevation", item.Elevation, v => item.Elevation = v, 0.5f, -30f, 89f, "%.0f deg");
                Widgets.Float(doc, "Size", item.Size, v => item.Size = v, 0.2f, 0.5f, 120f, "%.1f deg");
                switch (item)
                {
                    case SunBackdrop sun:
                        Widgets.Colour(doc, "Colour", sun.Colour, v => sun.Colour = v);
                        Widgets.Colour(doc, "Glow", sun.GlowColour, v => sun.GlowColour = v);
                        Widgets.Float(doc, "Glow size", sun.GlowSize, v => sun.GlowSize = v, 0.02f, 1f, 5f, "%.2f");
                        break;
                    case MoonBackdrop moon:
                        Widgets.Colour(doc, "Colour", moon.Colour, v => moon.Colour = v);
                        Widgets.Float(doc, "Phase", moon.Phase, v => moon.Phase = v, 0.005f, 0f, 1f, "%.2f");
                        Widgets.Int(doc, "Crater seed", moon.CraterSeed, v => moon.CraterSeed = v);
                        break;
                    case NebulaBackdrop nebula:
                        Widgets.Colour(doc, "Colour A", nebula.ColourA, v => nebula.ColourA = v);
                        Widgets.Colour(doc, "Colour B", nebula.ColourB, v => nebula.ColourB = v);
                        Widgets.Int(doc, "Seed", nebula.Seed, v => nebula.Seed = v);
                        break;
                    case PlanetBackdrop planet:
                        DrawPlanet(doc, planet.Planet);
                        break;
                }

                ImGui.TreePop();
            }

            ImGui.PopID();
        }
    }

    /// <summary>Planet parameters (shared with the galaxy editor in P5).</summary>
    public static void DrawPlanet(EditorDocument doc, PlanetParams planet)
    {
        Widgets.Enum(doc, "Pattern", planet.Pattern, v => planet.Pattern = v);
        Widgets.Colour(doc, "Primary", planet.Primary, v => planet.Primary = v);
        Widgets.Colour(doc, "Secondary", planet.Secondary, v => planet.Secondary = v);
        Widgets.Colour(doc, "Tertiary", planet.Tertiary, v => planet.Tertiary = v);
        Widgets.Int(doc, "Pattern seed", planet.PatternSeed, v => planet.PatternSeed = v);
        Widgets.Int(doc, "Detail", planet.Detail, v => planet.Detail = v, 1, 3);
        Widgets.Float(doc, "Spin", planet.SpinSpeed, v => planet.SpinSpeed = v, 0.2f, -90f, 90f, "%.0f deg/s");
        Widgets.Float(doc, "Tilt", planet.AxialTilt, v => planet.AxialTilt = v, 0.5f, -90f, 90f, "%.0f deg");
        Widgets.OptionalColour(doc, "Atmosphere", planet.Atmosphere, "#80C0FF", v => planet.Atmosphere = v);
        bool rings = planet.Rings is not null;
        if (ImGui.Checkbox("Rings", ref rings))
        {
            bool on = rings;
            doc.Edit("planet.rings", false, _ => planet.Rings = on ? new PlanetRings() : null);
        }

        if (planet.Rings is { } r)
        {
            Widgets.Float(doc, "Ring inner", r.Inner, v => r.Inner = v, 0.01f, 1.05f, 4f, "%.2f");
            Widgets.Float(doc, "Ring outer", r.Outer, v => r.Outer = v, 0.01f, 1.1f, 5f, "%.2f");
            Widgets.Float(doc, "Ring tilt", r.Tilt, v => r.Tilt = v, 0.5f, -90f, 90f, "%.0f deg");
            Widgets.Colour(doc, "Ring colour", r.Colour, v => r.Colour = v);
            Widgets.Int(doc, "Ring bands", r.Bands, v => r.Bands = v, 1, 8);
        }
    }
}
