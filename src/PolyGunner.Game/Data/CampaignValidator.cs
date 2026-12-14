using PolyGunner.Game.Crew;
using PolyGunner.Game.Enemies;
using PolyGunner.Game.Flight;

namespace PolyGunner.Game.Data;

/// <summary>How bad a validation issue is. Errors block play-testing and export.</summary>
public enum IssueSeverity
{
    Warning,
    Error,
}

/// <summary>Which part of the campaign an issue is about.</summary>
public enum IssueArea
{
    Campaign,
    Galaxy,
    Level,
}

/// <summary>Where an issue is, so the editor can jump to it.</summary>
/// <param name="Area">Campaign settings, galaxy or a level.</param>
/// <param name="LevelId">The level, when <see cref="Area"/> is Level.</param>
/// <param name="Path">Where inside it, for example <c>placements.waves[3]</c> or <c>nodes[cinder]</c>.</param>
public readonly record struct IssueTarget(IssueArea Area, string? LevelId, string Path);

/// <summary>One validation finding.</summary>
public sealed record ValidationIssue(IssueSeverity Severity, IssueTarget Target, string Message)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{Severity}: {(Target.LevelId is null ? Target.Area.ToString() : Target.LevelId)} {Target.Path} - {Message}";
}

/// <summary>Checks a campaign for mistakes before play-testing or export. Pure; never throws.</summary>
public static class CampaignValidator
{
    /// <summary>Speakers who aren't pilots but can appear in briefings.</summary>
    public static IReadOnlyList<string> Commanders { get; } = [.. Crew.Commanders.All.Select(c => c.Id)];

    /// <summary>Validates the whole campaign.</summary>
    public static List<ValidationIssue> Validate(Campaign campaign)
    {
        var issues = new List<ValidationIssue>();
        ValidateSettings(campaign.Info, issues);
        ValidateGalaxy(campaign, issues);

        foreach (LevelFile level in campaign.Levels.Values)
        {
            ValidateLevel(level, campaign.Info.Settings, issues);
        }

        return issues;
    }

    /// <summary>Validates one level against the squad settings.</summary>
    public static void ValidateLevel(LevelFile level, CampaignSettings settings, List<ValidationIssue> issues)
    {
        void Add(IssueSeverity severity, string path, string message) =>
            issues.Add(new ValidationIssue(severity, new IssueTarget(IssueArea.Level, level.Id, path), message));

        if (level.Mode == LevelMode.Dogfight)
        {
            // A dogfight is free flight: the rail, checkpoints and placements are unused.
            if (level.Placements.Waves.Count + level.Placements.Tails.Count + level.Placements.CrewEvents.Count + level.Placements.Assists.Count > 0)
            {
                Add(IssueSeverity.Warning, "placements", "Dogfight levels ignore waves, tails, crew events and assists.");
            }

            ValidateSurroundings(level, settings, Add);
            return;
        }

        if (level.DogfightGoal != DogfightGoal.Aces)
        {
            Add(IssueSeverity.Warning, "dogfightGoal", "The dogfight goal only matters in a dogfight level.");
        }

        // ---- Rail ------------------------------------------------------------------------------------
        if (level.Rail.ControlPoints.Count < 2)
        {
            Add(IssueSeverity.Error, "rail.controlPoints", "The rail needs at least two control points.");
            return; // nothing else can be measured
        }

        if (level.Rail.BaseSpeed <= 0f)
        {
            Add(IssueSeverity.Error, "rail.baseSpeed", "Base speed must be above zero.");
        }

        float length = new RailPath([.. level.Rail.ControlPoints.Select(p => p.ToVector3())]).Length;

        // ---- Checkpoints -------------------------------------------------------------------------------
        CheckpointsData checkpoints = level.Placements.Checkpoints;
        if (checkpoints.Goal <= 0f)
        {
            Add(IssueSeverity.Error, "placements.checkpoints.goal", "The level needs a goal.");
        }
        else if (checkpoints.Goal > length)
        {
            Add(IssueSeverity.Error, "placements.checkpoints.goal", $"The goal ({checkpoints.Goal:0}) is past the end of the rail ({length:0}).");
        }

        if (checkpoints.Midway is { } midway && (midway <= 0f || midway >= checkpoints.Goal))
        {
            Add(IssueSeverity.Error, "placements.checkpoints.midway", "The midway ring must come before the goal.");
        }

        if (checkpoints.PreBoss is { } preBoss)
        {
            if (preBoss >= checkpoints.Goal)
            {
                Add(IssueSeverity.Error, "placements.checkpoints.preBoss", "The pre-boss ring must come before the goal.");
            }

            if (checkpoints.Midway is { } m && m >= preBoss)
            {
                Add(IssueSeverity.Error, "placements.checkpoints.preBoss", "The midway ring must come before the pre-boss ring.");
            }
        }

        // ---- Placements ---------------------------------------------------------------------------------
        PlacementsData p = level.Placements;
        HashSet<string> wingmates = new(settings.Wingmates, StringComparer.Ordinal);

        for (int i = 0; i < p.Waves.Count; i++)
        {
            WavePlacement wave = p.Waves[i];
            if (wave.Count < 1)
            {
                Add(IssueSeverity.Error, $"placements.waves[{i}]", "A wave needs at least one enemy.");
            }

            if (!EnemyKinds.IsPlaceable(wave.Kind))
            {
                Add(IssueSeverity.Error, $"placements.waves[{i}]", $"{wave.Kind} can't be placed as a wave.");
            }

            if (EnemyKinds.NeedsGround(wave.Kind) && level.Environment.Ground.Mode == GroundMode.None)
            {
                Add(IssueSeverity.Warning, $"placements.waves[{i}]", $"{wave.Kind} needs ground, but this level has none.");
            }

            CheckAt(wave.At, $"placements.waves[{i}]");
        }

        for (int i = 0; i < p.Tails.Count; i++)
        {
            CheckAt(p.Tails[i].At, $"placements.tails[{i}]");
            if (p.Tails[i].Count < 1)
            {
                Add(IssueSeverity.Error, $"placements.tails[{i}]", "A tail point needs at least one chaser.");
            }
        }

        for (int i = 0; i < p.CrewEvents.Count; i++)
        {
            CrewEventPlacement crew = p.CrewEvents[i];
            CheckAt(crew.At, $"placements.crewEvents[{i}]");
            // The lead always gives the intro, whoever is named. Other events written for a pilot who isn't flying
            // still play, with another wingmate standing in: worth a warning, not a block.
            if (crew.Kind != CrewEventPlacementKind.Intro && !wingmates.Contains(crew.Who) && !IsWingmateSlot(crew.Who))
            {
                Add(IssueSeverity.Warning, $"placements.crewEvents[{i}]", $"'{crew.Who}' isn't one of the wingmates; another will stand in.");
            }
        }

        for (int i = 0; i < p.Assists.Count; i++)
        {
            CheckAt(p.Assists[i].At, $"placements.assists[{i}]");
            if (p.Assists[i].Who is { } who && !wingmates.Contains(who) && !IsWingmateSlot(who))
            {
                Add(IssueSeverity.Warning, $"placements.assists[{i}]", $"'{who}' isn't one of the wingmates; any wingmate will do.");
            }
        }

        bool hasGround = level.Environment.Ground.Mode == GroundMode.Planet;
        for (int i = 0; i < p.Props.Count; i++)
        {
            PropPlacement prop = p.Props[i];
            string path = $"placements.props[{i}]";
            CheckAt(prop.At, path);
            if (prop.Kind == PropPlacementKind.Shutter && prop.Variant is < 0 or > 3)
            {
                Add(IssueSeverity.Error, path, "A shutter's arrow must be 0 (up), 1 (down), 2 (left) or 3 (right).");
            }

            if (!hasGround && prop.Kind is PropPlacementKind.LavaPlume or PropPlacementKind.HangarDoor or PropPlacementKind.Hangar
                    or PropPlacementKind.Boulder or PropPlacementKind.Hill or PropPlacementKind.Skyscraper)
            {
                Add(IssueSeverity.Warning, path, $"A {prop.Kind} stands on the ground, and this level has none; it will hang in space.");
            }

            if (PropPlacementKinds.IsInteractive(prop.Kind) && prop.At < Obstacles.SpawnAhead)
            {
                Add(IssueSeverity.Warning, path, $"Within {Obstacles.SpawnAhead:0} of the start it will pop in late; move it further along.");
            }
        }

        for (int i = 0; i < p.ScatterZones.Count; i++)
        {
            if (!hasGround && p.ScatterZones[i].Kinds.Contains(ScatterKind.LavaPlumes))
            {
                Add(IssueSeverity.Warning, $"placements.scatterZones[{i}]", "Lava plumes need ground to erupt from.");
            }
        }

        for (int i = 0; i < p.ScatterZones.Count; i++)
        {
            ScatterZone zone = p.ScatterZones[i];
            string path = $"placements.scatterZones[{i}]";
            if (!zone.WholeLevel)
            {
                CheckAt(zone.At, path);
                if (zone.Length <= 0f)
                {
                    Add(IssueSeverity.Error, path, "A zone needs a length above zero.");
                }
            }

            if (zone.Kinds.Count == 0)
            {
                Add(IssueSeverity.Warning, path, "This zone has nothing to put down.");
            }

            if (zone.Density <= 0f)
            {
                Add(IssueSeverity.Error, path, "Density must be above zero.");
            }
        }

        // ---- Boss ------------------------------------------------------------------------------------------
        if (!string.IsNullOrWhiteSpace(level.BossMusic) && !Audio.MusicTracks.IsKnown(level.BossMusic))
        {
            Add(IssueSeverity.Warning, "bossMusic", $"Unknown boss music track '{level.BossMusic}'; the fight will be silent.");
        }

        if (!BossCatalog.IsKnown(level.Boss))
        {
            Add(IssueSeverity.Error, "boss", $"Unknown boss '{level.Boss}'.");
        }
        else if (BossCatalog.HasBoss(level.Boss) && checkpoints.PreBoss is null)
        {
            Add(IssueSeverity.Warning, "placements.checkpoints.preBoss", "A boss level should have a pre-boss ring to respawn at.");
        }

        ValidateBossPilot(level, Add);
        ValidateStations(level, Add);
        ValidateSurroundings(level, settings, Add);

        void CheckAt(float at, string path)
        {
            if (at < 0f || at > length)
            {
                Add(IssueSeverity.Warning, path, $"At {at:0} is off the rail (0 to {length:0}).");
            }
        }
    }

    /// <summary>The boss's pilot: a known pilot, known cues, and lines short enough for the comms window.</summary>
    /// <summary>True if <paramref name="who"/> names a wingmate's slot ("Wingmate 2"), which always has someone in it.</summary>
    private static bool IsWingmateSlot(string? who) =>
        who is { Length: > 0 } && SquadSetup.IsSlot(new PilotId(who)) && new PilotId(who) != SquadSetup.LeadSlot;

    private static void ValidateBossPilot(LevelFile level, Action<IssueSeverity, string, string> add)
    {
        if (level.BossPilot is not { } data)
        {
            return;
        }

        if (!BossCatalog.HasBoss(level.Boss))
        {
            add(IssueSeverity.Warning, "bossPilot", "This level has no boss, so its boss pilot never speaks.");
        }

        if (data.Pilot is { Length: > 0 } pilot && pilot != BossPilots.None && !BossPilots.IsKnown(pilot))
        {
            add(IssueSeverity.Error, "bossPilot.pilot", $"Unknown boss pilot '{pilot}'.");
        }

        foreach ((string cue, List<string> lines) in data.Lines)
        {
            if (!Enum.TryParse(cue, out BossPilotCue _))
            {
                add(IssueSeverity.Warning, $"bossPilot.lines.{cue}", $"'{cue}' isn't a pilot cue; those lines are never said.");
            }

            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i].Length > CrewLines.MaxLength)
                {
                    add(IssueSeverity.Error, $"bossPilot.lines.{cue}[{i}]", $"Line is {lines[i].Length} characters; the most is {CrewLines.MaxLength}.");
                }
            }
        }
    }

    /// <summary>
    /// Stations: their tunnels are built section by section along the rail, so the rail should run nearly straight
    /// through them, and they should end before the goal.
    /// </summary>
    private static void ValidateStations(LevelFile level, Action<IssueSeverity, string, string> add)
    {
        List<PropPlacement> props = level.Placements.Props;
        if (!props.Any(p => p.Kind == PropPlacementKind.Station))
        {
            return;
        }

        var rail = new RailPath([.. level.Rail.ControlPoints.Select(p => p.ToVector3())]);
        for (int i = 0; i < props.Count; i++)
        {
            if (props[i].Kind != PropPlacementKind.Station)
            {
                continue;
            }

            string path = $"placements.props[{i}]";
            (float start, _, float end) = LevelBuilder.StationSpan(props[i], rail);
            if (end > level.Placements.Checkpoints.Goal)
            {
                add(IssueSeverity.Warning, path, "The station runs past the goal; the boss fight will start inside it.");
            }

            float bend = 0f;
            System.Numerics.Vector3 entrance = rail.Evaluate(start).Forward;
            for (float d = start + 20f; d <= end; d += 20f)
            {
                float cosine = Math.Clamp(System.Numerics.Vector3.Dot(rail.Evaluate(d).Forward, entrance), -1f, 1f);
                bend = MathF.Max(bend, MathF.Acos(cosine));
            }

            if (bend > 15f * MathF.PI / 180f)
            {
                add(IssueSeverity.Warning, path, $"The rail bends {bend * 180f / MathF.PI:0} degrees inside this station; its walls will kink. Straighten the rail here.");
            }

            if (level.Placements.Tails.Any(t => t.At >= start - 50f && t.At <= end))
            {
                add(IssueSeverity.Warning, path, "Tail chasers spawn inside this station; nothing should chase you through a tunnel.");
            }
        }
    }

    /// <summary>The checks every level gets, however it plays: its environment and its briefing.</summary>
    private static void ValidateSurroundings(LevelFile level, CampaignSettings settings, Action<IssueSeverity, string, string> report)
    {
        void Add(IssueSeverity severity, string path, string message) => report(severity, path, message);

        HashSet<string> wingmates = new(settings.Wingmates, StringComparer.Ordinal);

        // ---- Environment ----------------------------------------------------------------------------------
        EnvironmentData env = level.Environment;
        if (env.Ground.Mode == GroundMode.None && env.Stars is null && env.Backdrop.Count == 0)
        {
            Add(IssueSeverity.Warning, "environment", "A space level with no stars and no backdrop shows no sense of movement.");
        }

        if (env.Darkness is < 0f or > 1f)
        {
            Add(IssueSeverity.Error, "environment.darkness", "Darkness runs from 0 (day) to 1.");
        }

        if (env.Weather is { } weather && weather.Intensity is < 0f or > 1f)
        {
            Add(IssueSeverity.Error, "environment.weather.intensity", "Weather intensity runs from 0 to 1.");
        }

        if (env.Backdrop.Count > EnvironmentData.MaxBackdrop)
        {
            Add(IssueSeverity.Error, "environment.backdrop", $"At most {EnvironmentData.MaxBackdrop} backdrop items.");
        }

        for (int i = 0; i < env.FogZones.Count; i++)
        {
            FogZone zone = env.FogZones[i];
            string path = $"environment.fogZones[{i}]";
            if (zone.Length <= 0f)
            {
                Add(IssueSeverity.Error, path, "A fog zone needs a length above zero.");
            }

            if (zone.Visibility < FogZone.MinVisibility)
            {
                Add(IssueSeverity.Warning, path, $"Visibility under {FogZone.MinVisibility:0} is raised to it in play.");
            }

            if (zone.Darken is < 0f or > 1f)
            {
                Add(IssueSeverity.Error, path, "Darken runs from 0 to 1.");
            }

            if (!HexColour.TryParse(zone.Colour, out _))
            {
                Add(IssueSeverity.Error, path, $"'{zone.Colour}' isn't a #RRGGBB colour.");
            }
        }

        if (!Audio.MusicTracks.IsKnown(env.Music))
        {
            Add(IssueSeverity.Warning, "environment.music", $"Unknown music track '{env.Music}'; the level will be silent.");
        }

        if (env.Ground.Colours.Count is < 2 or > 4)
        {
            Add(IssueSeverity.Error, "environment.ground.colours", "The ground needs 2 to 4 colours.");
        }

        if (env.Ground.Colours.Any(c => !HexColour.TryParse(c, out _)))
        {
            Add(IssueSeverity.Error, "environment.ground.colours", "Ground colours must be #RRGGBB.");
        }

        // ---- Briefing -----------------------------------------------------------------------------------------
        for (int i = 0; i < level.Briefing.Lines.Count; i++)
        {
            BriefingLine line = level.Briefing.Lines[i];
            if (line.Text.Length > BriefingLine.MaxLength)
            {
                Add(IssueSeverity.Error, $"briefing.lines[{i}]", $"Line is {line.Text.Length} characters; the most is {BriefingLine.MaxLength}.");
            }

            bool speakerOk = Commanders.Contains(line.Speaker) || line.Speaker == BriefingLine.LeadSpeaker ||
                             line.Speaker == settings.LeadPilot || wingmates.Contains(line.Speaker);
            if (!speakerOk)
            {
                Add(IssueSeverity.Error, $"briefing.lines[{i}]", $"'{line.Speaker}' isn't a commander or in the squad.");
            }
        }
    }

    private static void ValidateSettings(CampaignFile info, List<ValidationIssue> issues)
    {
        void Add(string path, string message) =>
            issues.Add(new ValidationIssue(IssueSeverity.Error, new IssueTarget(IssueArea.Campaign, null, path), message));

        CampaignSettings s = info.Settings;
        if (!Roster.IsKnown(s.LeadPilot))
        {
            Add("settings.leadPilot", $"Unknown pilot '{s.LeadPilot}'.");
        }

        if (s.Wingmates.Count != 3)
        {
            Add("settings.wingmates", "Choose exactly three wingmates.");
        }

        if (s.Wingmates.Distinct(StringComparer.Ordinal).Count() != s.Wingmates.Count)
        {
            Add("settings.wingmates", "Each wingmate must be a different pilot.");
        }

        if (s.Wingmates.Contains(s.LeadPilot))
        {
            Add("settings.wingmates", "The lead pilot can't also be a wingmate.");
        }

        foreach (string wingmate in s.Wingmates.Where(w => !Roster.IsKnown(w)))
        {
            Add("settings.wingmates", $"Unknown pilot '{wingmate}'.");
        }

        if (s.StartingLives < 1)
        {
            Add("settings.startingLives", "Start with at least one life.");
        }

        if (s.StartingBombs < 0)
        {
            Add("settings.startingBombs", "Starting bombs can't be negative.");
        }
    }

    private static void ValidateGalaxy(Campaign campaign, List<ValidationIssue> issues)
    {
        void Add(IssueSeverity severity, string path, string message) =>
            issues.Add(new ValidationIssue(severity, new IssueTarget(IssueArea.Galaxy, null, path), message));

        GalaxyFile galaxy = campaign.Galaxy;
        if (!Audio.MusicTracks.IsKnown(galaxy.Music))
        {
            Add(IssueSeverity.Warning, "music", $"Unknown music track '{galaxy.Music}'; the map will be silent.");
        }

        var nodes = new Dictionary<string, NodeData>(StringComparer.Ordinal);
        foreach (NodeData node in galaxy.Nodes)
        {
            if (!nodes.TryAdd(node.Id, node))
            {
                Add(IssueSeverity.Error, $"nodes[{node.Id}]", "Two nodes share this id.");
            }

            if (!campaign.Levels.ContainsKey(node.LevelId))
            {
                Add(IssueSeverity.Error, $"nodes[{node.Id}]", $"Level '{node.LevelId}' doesn't exist.");
            }

            if (node.BodyId is { } bodyId && galaxy.Bodies.All(b => b.Id != bodyId))
            {
                Add(IssueSeverity.Error, $"nodes[{node.Id}]", $"Body '{bodyId}' doesn't exist.");
            }

            if (node.BodyId is null && node.Position is null)
            {
                Add(IssueSeverity.Error, $"nodes[{node.Id}]", "A node needs a body or a position.");
            }
        }

        foreach (BodyData body in galaxy.Bodies.GroupBy(b => b.Id).Where(g => g.Count() > 1).Select(g => g.First()))
        {
            Add(IssueSeverity.Error, $"bodies[{body.Id}]", "Two bodies share this id.");
        }

        var outgoing = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (LinkData link in galaxy.Links)
        {
            if (!nodes.ContainsKey(link.FromNodeId) || !nodes.ContainsKey(link.ToNodeId))
            {
                Add(IssueSeverity.Error, $"links[{link.FromNodeId}->{link.ToNodeId}]", "The link joins a node that doesn't exist.");
                continue;
            }

            if (!outgoing.TryGetValue(link.FromNodeId, out List<string>? list))
            {
                outgoing[link.FromNodeId] = list = [];
            }

            list.Add(link.ToNodeId);
        }

        string start = campaign.Info.StartNodeId;
        if (!nodes.ContainsKey(start))
        {
            issues.Add(new ValidationIssue(IssueSeverity.Error, new IssueTarget(IssueArea.Campaign, null, "startNodeId"),
                string.IsNullOrEmpty(start) ? "No start node is set." : $"Start node '{start}' doesn't exist."));
            return;
        }

        // Reachability from the start, and any route leading back into it.
        var reached = new HashSet<string>(StringComparer.Ordinal) { start };
        var frontier = new Queue<string>([start]);
        bool loopsToStart = false;
        while (frontier.Count > 0)
        {
            string current = frontier.Dequeue();
            foreach (string next in outgoing.GetValueOrDefault(current) ?? [])
            {
                loopsToStart |= next == start;
                if (reached.Add(next))
                {
                    frontier.Enqueue(next);
                }
            }
        }

        foreach (NodeData node in galaxy.Nodes.Where(n => !reached.Contains(n.Id)))
        {
            Add(IssueSeverity.Error, $"nodes[{node.Id}]", "This node can't be reached from the start.");
        }

        if (loopsToStart)
        {
            Add(IssueSeverity.Warning, "links", "A route leads back into the start node.");
        }

        foreach (LevelFile level in campaign.Levels.Values.Where(l => galaxy.Nodes.All(n => n.LevelId != l.Id)))
        {
            issues.Add(new ValidationIssue(IssueSeverity.Warning, new IssueTarget(IssueArea.Level, level.Id, string.Empty),
                "This level isn't on the galaxy map, so it can't be played in the campaign."));
        }
    }
}
