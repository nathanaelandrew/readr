namespace Readr.Tests;

/// <summary>Colours for the mood shelves people make themselves.</summary>
public class ShelfColorTests
{
    [Theory]
    [InlineData("#abc", "#AABBCC")]
    [InlineData("d98f6b", "#D98F6B")]
    [InlineData("  #D98F6B ", "#D98F6B")]
    [InlineData("red", "#7A9E7E")]       // not a hex colour: falls back to sage
    [InlineData(null, "#7A9E7E")]
    public void Colours_are_cleaned_up(string? input, string expected)
    {
        Assert.Equal(expected, ColorMath.Normalize(input));
    }

    [Fact]
    public void Mix_blends_between_two_colours()
    {
        Assert.Equal("#000000", ColorMath.Mix("#000000", "#FFFFFF", 0));
        Assert.Equal("#808080", ColorMath.Mix("#000000", "#FFFFFF", 0.5));
        Assert.Equal("#FFFFFF", ColorMath.Mix("#000000", "#FFFFFF", 1));
    }

    [Fact]
    public void Chip_text_is_readable_for_every_offered_colour()
    {
        foreach (var (_, hex) in Moods.Swatches)
        {
            var mood = Mood.FromColor("Test", hex);
            Assert.True(ColorMath.Contrast(mood.Text, mood.Soft) >= 4.5, $"{hex} text isn't readable");
        }
    }

    [Theory]
    [InlineData("#FFFF00")]   // bright yellow
    [InlineData("#FFFFFF")]   // white
    public void Chip_text_is_readable_even_for_very_light_colours(string hex)
    {
        var mood = Mood.FromColor("Test", hex);
        Assert.True(ColorMath.Contrast(mood.Text, mood.Soft) >= 4.5);
    }

    [Fact]
    public void Only_shelves_with_an_id_are_custom()
    {
        Assert.False(Mood.FromColor("Preview", "#D98F6B").IsCustom);
        Assert.True(Mood.FromColor("Rainy days", "#8FA3B5", Guid.NewGuid()).IsCustom);
        Assert.All(Moods.BuiltIn, m => Assert.False(m.IsCustom));
    }
}