namespace Readr.Models;

/// <summary>A mood shelf. Class names are full Tailwind strings so the compiler can find them.</summary>
public record Mood(string Name, string Dot, string Soft, string Text);

public static class Moods
{
    public static readonly IReadOnlyList<Mood> All = new List<Mood>
    {
        new("Cozy",         "bg-peach-500",  "bg-peach-100",  "text-peach-600"),
        new("Comfort read", "bg-[#D7A3A0]",  "bg-[#F6E6E4]",  "text-[#A0605C]"),
        new("Sad",          "bg-[#8FA3B5]",  "bg-[#E7EDF2]",  "text-[#56708A]"),
        new("Study",        "bg-sage-600",   "bg-sage-100",   "text-sage-700"),
        new("Adventurous",  "bg-[#C9A85C]",  "bg-[#F5EDD9]",  "text-[#8A6C2C]"),
        new("Inspiring",    "bg-[#A99BC4]",  "bg-[#EEEAF5]",  "text-[#6A5A92]"),
    };

    public static Mood Get(string name) =>
        All.FirstOrDefault(m => m.Name == name) ?? new Mood(name, "bg-sage-400", "bg-sage-100", "text-sage-700");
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

/// <summary>A book's flower takes the colour of its first mood shelf, so the garden looks varied like a real one.</summary>
public static class FlowerColors
{
    public static readonly FlowerPalette Default = new("#D98F6B", "#EBB89D", "#B86F4F", "#F1D3C2");   // peach

    private static readonly Dictionary<string, FlowerPalette> ByMood = new()
    {
        ["Cozy"]         = Default,
        ["Comfort read"] = new("#D49A98", "#EDC6C3", "#9E5A57", "#F2DCDA"),   // rose
        ["Sad"]          = new("#8FA6BC", "#C4D3E0", "#566F88", "#DCE5EC"),   // cornflower
        ["Study"]        = new("#F3EFE2", "#FFFFFF", "#C9A85C", "#F7F4EA"),   // daisy
        ["Adventurous"]  = new("#E2BC58", "#F1DA97", "#A47C2A", "#F5E8C2"),   // buttercup
        ["Inspiring"]    = new("#A897C9", "#D2C8E7", "#67578F", "#E6E0F2"),   // lavender
    };

    public static FlowerPalette For(Book book) =>
        book.Moods.Count > 0 && ByMood.TryGetValue(book.Moods[0], out var p) ? p : Default;
}