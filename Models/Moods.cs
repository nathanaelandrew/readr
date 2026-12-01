namespace Readr.Models;

/// <summary>
/// A mood shelf. Colours are hex values (not Tailwind classes) so shelves the user creates
/// can have any colour. Dot = the small circle, Soft = chip background, Text = chip text.
/// Id is set only for the user's own shelves.
/// </summary>
public sealed record Mood(string Name, string Dot, string Soft, string Text, FlowerPalette Flower, Guid? Id = null)
{
    public bool IsCustom => Id is not null;

    public string DotStyle => $"background-color:{Dot}";
    public string ChipStyle => $"background-color:{Soft};color:{Text}";
    public string TextStyle => $"color:{Text}";

    /// <summary>A shelf the user made: every shade is worked out from the one colour they picked.</summary>
    public static Mood FromColor(string name, string color, Guid? id = null)
    {
        var c = ColorMath.Normalize(color);
        var soft = ColorMath.Mix(c, "#FFFFFF", 0.84);
        return new Mood(name, c, soft, ColorMath.ReadableOn(c, soft),
            new FlowerPalette(
                Outer: c,
                Inner: ColorMath.Mix(c, "#FFFFFF", 0.45),
                Center: ColorMath.Mix(c, "#000000", 0.35),
                Pale: ColorMath.Mix(c, "#FFFFFF", 0.70)),
            id);
    }
}

public static class Moods
{
    /// <summary>The shelves everyone starts with.</summary>
    public static readonly IReadOnlyList<Mood> BuiltIn = new List<Mood>
    {
        new("Cozy",         "#D98F6B", "#F8E6DC", "#C4764F", FlowerColors.Default),
        new("Comfort read", "#D7A3A0", "#F6E6E4", "#A0605C", new("#D49A98", "#EDC6C3", "#9E5A57", "#F2DCDA")),   // rose
        new("Sad",          "#8FA3B5", "#E7EDF2", "#56708A", new("#8FA6BC", "#C4D3E0", "#566F88", "#DCE5EC")),   // cornflower
        new("Study",        "#658A69", "#EEF2EA", "#4F6C52", new("#F3EFE2", "#FFFFFF", "#C9A85C", "#F7F4EA")),   // daisy
        new("Adventurous",  "#C9A85C", "#F5EDD9", "#8A6C2C", new("#E2BC58", "#F1DA97", "#A47C2A", "#F5E8C2")),   // buttercup
        new("Inspiring",    "#A99BC4", "#EEEAF5", "#6A5A92", new("#A897C9", "#D2C8E7", "#67578F", "#E6E0F2")),   // lavender
    };

    /// <summary>Colours offered when making a shelf (any other colour can be picked too).</summary>
    public static readonly IReadOnlyList<(string Name, string Hex)> Swatches = new[]
    {
        ("Peach", "#D98F6B"), ("Coral", "#E07A6F"), ("Rose", "#D7A3A0"), ("Orchid", "#C27BB0"),
        ("Lavender", "#A99BC4"), ("Periwinkle", "#7F8FD0"), ("Slate", "#8FA3B5"), ("Teal", "#5FA59C"),
        ("Sage", "#7A9E7E"), ("Moss", "#97AE55"), ("Ochre", "#C9A85C"), ("Bark", "#A47551"),
    };

    public const int MaxNameLength = 24;
    public const int MaxCustomShelves = 20;

    /// <summary>For a name that isn't any shelf (shouldn't happen, but never crash on old data).</summary>
    public static Mood Fallback(string name) => new(name, "#97B59A", "#EEF2EA", "#4F6C52", FlowerColors.Default);
}

/// <summary>Small colour helpers for user-picked shelf colours.</summary>
public static class ColorMath
{
    /// <summary>"#abc", "abcdef" or "#ABCDEF" → "#ABCDEF". Anything unreadable becomes sage.</summary>
    public static string Normalize(string? hex)
    {
        var h = (hex ?? "").Trim().TrimStart('#');
        if (h.Length == 3) h = string.Concat(h.Select(c => $"{c}{c}"));
        return h.Length == 6 && h.All(Uri.IsHexDigit) ? "#" + h.ToUpperInvariant() : "#7A9E7E";
    }

    /// <summary>Blends a toward b. amount 0 = a, 1 = b.</summary>
    public static string Mix(string a, string b, double amount)
    {
        var (r1, g1, b1) = Rgb(a);
        var (r2, g2, b2) = Rgb(b);
        int M(int x, int y) => (int)Math.Round(x + (y - x) * amount);
        return $"#{M(r1, r2):X2}{M(g1, g2):X2}{M(b1, b2):X2}";
    }

    /// <summary>A darker shade of color that is easy to read on background (WCAG contrast 4.5:1).</summary>
    public static string ReadableOn(string color, string background)
    {
        var text = Mix(color, "#000000", 0.25);
        for (var step = 0.3; Contrast(text, background) < 4.5 && step <= 0.9; step += 0.05)
            text = Mix(color, "#000000", step);
        return text;
    }

    public static double Contrast(string a, string b)
    {
        var (l1, l2) = (Luminance(a), Luminance(b));
        return (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
    }

    private static double Luminance(string hex)
    {
        var (r, g, b) = Rgb(hex);
        static double Lin(int c) { var s = c / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
        return 0.2126 * Lin(r) + 0.7152 * Lin(g) + 0.0722 * Lin(b);
    }

    private static (int R, int G, int B) Rgb(string hex)
    {
        var h = Normalize(hex);
        return (Convert.ToInt32(h[1..3], 16), Convert.ToInt32(h[3..5], 16), Convert.ToInt32(h[5..7], 16));
    }
}

public static class StageInfo
{
    public static IReadOnlyList<GrowthStage> All { get; } =
        new[] { GrowthStage.Seed, GrowthStage.Sprout, GrowthStage.Growing, GrowthStage.Bloom };

    public static string Label(GrowthStage s) => s switch
    {
        GrowthStage.Seed => "Seed",
        GrowthStage.Sprout => "Sprout",
        GrowthStage.Growing => "Growing",
        _ => "Bloom"
    };

    public static string Hint(GrowthStage s) => s switch
    {
        GrowthStage.Seed => "Just planted — open it to start growing.",
        GrowthStage.Sprout => "You've started reading. Keep watering!",
        GrowthStage.Growing => "Past halfway. Almost ready to bloom.",
        _ => "Finished. Your rating decides how full it blooms."
    };

    public static string Pill(GrowthStage s) => s switch
    {
        GrowthStage.Seed => "bg-[#F2EBE0] text-[#8A6F52]",
        GrowthStage.Sprout => "bg-sage-100 text-sage-700",
        GrowthStage.Growing => "bg-sage-200 text-sage-700",
        _ => "bg-peach-100 text-peach-600"
    };
}

public record FlowerPalette(string Outer, string Inner, string Center, string Pale);

/// <summary>The default flower colours (peach), for books on no shelf.</summary>
public static class FlowerColors
{
    public static readonly FlowerPalette Default = new("#D98F6B", "#EBB89D", "#B86F4F", "#F1D3C2");
}