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
