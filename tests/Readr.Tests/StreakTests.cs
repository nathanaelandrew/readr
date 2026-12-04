using Readr.Services.Data;

namespace Readr.Tests;

/// <summary>The reading streak: days in a row, counting back from today.</summary>
public class StreakTests
{
    private static readonly DateOnly Today = new(2026, 12, 2);

    private static int Streak(params int[] daysAgo) =>
        BookRepository.CalculateStreak(daysAgo.Select(d => Today.AddDays(-d)), Today);

    [Fact]
    public void No_reading_means_no_streak() => Assert.Equal(0, Streak());

    [Fact]
    public void Counts_days_in_a_row_including_today() => Assert.Equal(3, Streak(0, 1, 2));

    [Fact]
    public void Streak_survives_until_you_read_today() => Assert.Equal(2, Streak(1, 2));

    [Fact]
    public void A_missed_day_ends_the_streak() => Assert.Equal(2, Streak(0, 1, 3, 4));

    [Fact]
    public void Reading_two_days_ago_only_is_no_streak() => Assert.Equal(0, Streak(2));
}