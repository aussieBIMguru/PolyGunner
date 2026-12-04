using PolyGunner.Game.Audio;
using PolyGunner.Game.Briefing;
using PolyGunner.Game.Crew;
using PolyGunner.Game.Data;
using PolyGunner.Game.Hud;

namespace PolyGunner.Tests.Briefing;

public class CommanderTests
{
    [Fact]
    public void CommanderPortraits_Are32x32_WithEveryColourDefined()
    {
        foreach (BriefingSpeaker commander in Commanders.All)
        {
            Portrait portrait = commander.Portrait;
            Assert.Equal(Portrait.CommanderSize, portrait.Rows.Length);
            int index = 0;
            foreach (string row in portrait.Rows.Concat(portrait.MouthOpen.Values).Concat(portrait.Blink.Values))
            {
                Assert.True(row.Length == Portrait.CommanderSize, $"{commander.Id} row {index} is {row.Length} wide: {row}");
                Assert.All(row, key => Assert.True(key == '.' || portrait.Palette.ContainsKey(key), $"No colour for '{key}' in {row}"));
                index++;
            }
        }
    }

    [Fact]
    public void Speakers_ResolveCommandersTheLeadAndPilots()
    {
        var settings = new CampaignSettings { LeadPilot = "Sable" };

        Assert.True(BriefingSpeaker.Resolve("Hale", settings).IsCommander);
        Assert.Equal("WARLORD KRAGG", BriefingSpeaker.Resolve("Kragg", settings).Name);
        Assert.Equal("Sable", BriefingSpeaker.Resolve(BriefingLine.LeadSpeaker, settings).Id);
        Assert.Equal(Portraits.Rook, BriefingSpeaker.Resolve("Rook", settings).Portrait);
        Assert.False(BriefingSpeaker.Resolve("Rook", settings).IsCommander);
    }

    [Fact]
    public void TheValidatorKnowsTheCommanders()
    {
        Assert.Equal(["Hale", "Kragg"], CampaignValidator.Commanders);
    }
}

public class BriefingPlayerTests
{
    private static readonly CampaignSettings _settings = new();

    private static BriefingPlayer Player(params BriefingLine[] lines) =>
        new(lines, id => BriefingSpeaker.Resolve(id, _settings), 3f);

    private static void Run(BriefingPlayer player, float seconds, SoundQueue sounds)
    {
        for (float t = 0f; t < seconds; t += 0.05f)
        {
            player.Update(0.05f, sounds);
        }
    }

    [Fact]
    public void Lines_PlayInOrder_ThenTheBriefingEnds()
    {
        var sounds = new SoundQueue();
        BriefingPlayer player = Player(
            new BriefingLine { Speaker = "Hale", Text = "Go.", Hold = 0.5f },
            new BriefingLine { Speaker = "Kragg", Text = "No.", Hold = 0.5f });

        Assert.Equal(-1, player.Index);
        Assert.Equal("Hale", player.Speaker.Id); // the first commander waits on screen
        Run(player, 1.2f, sounds);
        Assert.Equal(0, player.Index);

        Run(player, 1.5f, sounds);
        Assert.Equal(1, player.Index);
        Assert.Equal("Kragg", player.Speaker.Id);

        Run(player, 2f, sounds);
        Assert.True(player.IsDone);
        Assert.False(player.WasSkipped);
    }

    [Fact]
    public void Fire_FinishesTyping_ThenMovesOn()
    {
        var sounds = new SoundQueue();
        BriefingPlayer player = Player(
            new BriefingLine { Speaker = "Hale", Text = "A rather long line that takes a while to type out.", Hold = 9f },
            new BriefingLine { Speaker = "Hale", Text = "Second.", Hold = 9f });

        player.Advance(sounds); // starts straight away
        Assert.Equal(0, player.Index);
        Run(player, 0.3f, sounds);
        Assert.True(player.IsTalking);

        player.Advance(sounds);
        Assert.Equal(player.Current!.Text.Length, player.VisibleCharacters);
        Assert.Equal(0, player.Index);

        player.Advance(sounds);
        Assert.Equal(1, player.Index);
    }

    [Fact]
    public void Start_SkipsEverything()
    {
        var sounds = new SoundQueue();
        BriefingPlayer player = Player(new BriefingLine { Speaker = "Hale", Text = "Listen up." });
        player.Skip(sounds);

        Assert.True(player.IsDone);
        Assert.True(player.WasSkipped);
    }

    [Fact]
    public void Typing_PlaysTheSpeakersVoice()
    {
        var sounds = new SoundQueue();
        BriefingPlayer player = Player(new BriefingLine { Speaker = "Kragg", Text = "Come and try it, little pilots." });
        Run(player, 2.5f, sounds);

        Assert.True(sounds.Contains(Sfx.VoiceKragg));
        Assert.True(sounds.Contains(Sfx.CommsOpen));
    }

    [Fact]
    public void NoLines_EndsSoonAfterThePlanetArrives()
    {
        var sounds = new SoundQueue();
        BriefingPlayer player = Player();
        Run(player, 3f + BriefingPlayer.EmptyLinger + 0.2f, sounds);

        Assert.True(player.IsDone);
    }
}
