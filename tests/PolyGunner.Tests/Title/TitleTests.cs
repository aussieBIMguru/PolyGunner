using System.Numerics;
using PolyGunner.Game.Hud;
using PolyGunner.Game.Scenes;

namespace PolyGunner.Tests.Title;

/// <summary>The title screen's art logo and the dogfight's flight paths.</summary>
public sealed class TitleTests
{
    [Fact]
    public void Every_letter_of_the_logo_has_an_art_glyph()
    {
        Assert.True(TitleLogo.CanSetInArt("POLYGUNNER"));
        Assert.True(TitleLogo.CanSetInArt("polygunner"));
        Assert.False(TitleLogo.CanSetInArt("STAR FIGHTER"));
        Assert.False(TitleLogo.CanSetInArt(string.Empty));
    }

    [Fact]
    public void Art_glyphs_are_rectangular_and_use_only_known_cells()
    {
        foreach (char c in TitleLogo.ArtLetters)
        {
            IReadOnlyList<string> rows = TitleLogo.ArtGlyph(c)!;
            Assert.Equal(TitleLogo.ArtGlyphHeight, rows.Count);
            Assert.All(rows, row => Assert.Equal(rows[0].Length, row.Length));
            Assert.All(rows, row => Assert.All(row, cell => Assert.Contains(cell, "#.7913")));
        }
    }

    [Fact]
    public void The_logo_lays_out_in_art_and_fits_the_screen()
    {
        var logo = new TitleLogo("PolyGunner");

        Assert.True(logo.IsArt);
        Assert.Equal("POLYGUNNER", logo.Text);
        Assert.InRange(logo.Width, 200, 300);
        Assert.Equal((TitleLogo.ArtGlyphHeight * TitleLogo.ArtCellScale) + 4, logo.Height);
        Assert.True(CountLetterPixels(logo) > 1000);
    }

    [Fact]
    public void Other_titles_fall_back_to_pixel_font_glyphs_in_the_same_style()
    {
        var logo = new TitleLogo("Star Raiders 2");

        Assert.False(logo.IsArt);
        Assert.InRange(logo.Width, 1, 320);
        Assert.True(CountLetterPixels(logo) > 100);
    }

    [Fact]
    public void An_empty_title_draws_nothing()
    {
        var logo = new TitleLogo(string.Empty);

        Assert.Equal(0, logo.Width);
        Assert.Equal(0, logo.Height);
    }

    [Fact]
    public void Chrome_runs_light_to_a_dark_horizon_to_gold()
    {
        Vector3 top = TitleLogo.Chrome(0.44f), horizon = TitleLogo.Chrome(0.5f), bottom = TitleLogo.Chrome(1f);

        Assert.True(top.Length() > horizon.Length() * 2f);
        Assert.True(bottom.X > bottom.Z);
    }

    [Fact]
    public void Flight_paths_are_finite_on_screen_and_always_moving()
    {
        for (int route = 0; route < TitleScene.RouteCount; route++)
        {
            for (float t = 0f; t < 120f; t += 0.1f)
            {
                TitleScene.FlightPose pose = TitleScene.RoutePose(route, t);

                Assert.True(float.IsFinite(pose.Position.X) && float.IsFinite(pose.Position.Y) && float.IsFinite(pose.Position.Z));
                Assert.InRange(pose.Position.Z, -70f, -20f);
                Assert.InRange(MathF.Abs(pose.Position.X), 0f, 30f);
                Assert.InRange(pose.Velocity.Length(), 1f, 40f);
                Assert.Equal(1f, pose.Forward.Length(), 3);
                Assert.Equal(1f, pose.Up.Length(), 3);
                Assert.Equal(0f, Vector3.Dot(pose.Forward, pose.Up), 3);
                Assert.Equal(TitleScene.RoutePosition(route, t), pose.Position);
            }
        }
    }

    [Fact]
    public void Hostiles_go_down_now_and_then_and_come_back()
    {
        int downs = 0, ups = 0;
        for (int flier = 0; flier < TitleScene.FlierCount; flier++)
        {
            bool sawDown = false, sawUp = false;
            for (float t = 0f; t < TitleScene.KillPeriod * 2f; t += 0.05f)
            {
                bool down = TitleScene.IsDown(flier, t);
                sawDown |= down;
                sawUp |= !down;
            }

            downs += sawDown ? 1 : 0;
            ups += sawUp ? 1 : 0;
        }

        Assert.True(downs >= 2);
        Assert.Equal(TitleScene.FlierCount, ups);
    }

    private static int CountLetterPixels(TitleLogo logo)
    {
        int count = 0;
        for (int y = 0; y < logo.Height; y++)
        {
            for (int x = 0; x < logo.Width; x++)
            {
                count += logo.IsLetterPixel(x, y) ? 1 : 0;
            }
        }

        return count;
    }
}
