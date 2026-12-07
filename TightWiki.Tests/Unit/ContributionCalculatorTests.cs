using TightWiki.Repository.Helpers;
using TightWiki.Repository.Models;

namespace TightWiki.Tests.Unit
{
    public class ContributionCalculatorTests
    {
        private static readonly DateTime Today = new DateTime(2026, 12, 5);

        private static DateTime[] Days(params int[] daysAgo)
            => daysAgo.Select(o => Today.AddDays(-o)).ToArray();

        [Fact]
        public void NoEditsHaveNoStreaks()
        {
            var streaks = ContributionCalculator.GetStreaks(Days(), Today);

            Assert.Equal(0, streaks.Longest);
            Assert.Equal(0, streaks.Current);
        }

        [Fact]
        public void SingleDayToday()
        {
            var streaks = ContributionCalculator.GetStreaks(Days(0), Today);

            Assert.Equal(1, streaks.Longest);
            Assert.Equal(1, streaks.Current);
        }

        [Fact]
        public void GapSplitsTheStreak()
        {
            var streaks = ContributionCalculator.GetStreaks(Days(10, 9, 8, 7, 3, 2), Today);

            Assert.Equal(4, streaks.Longest);
            Assert.Equal(0, streaks.Current);
        }

        [Fact]
        public void StreakEndingTodayIsCurrent()
        {
            var streaks = ContributionCalculator.GetStreaks(Days(20, 19, 2, 1, 0), Today);

            Assert.Equal(3, streaks.Longest);
            Assert.Equal(3, streaks.Current);
        }

        [Fact]
        public void StreakEndingYesterdayIsCurrent()
        {
            var streaks = ContributionCalculator.GetStreaks(Days(5, 4, 3, 2, 1), Today);

            Assert.Equal(5, streaks.Longest);
            Assert.Equal(5, streaks.Current);
        }

        [Fact]
        public void StreakEndingTheDayBeforeYesterdayIsNotCurrent()
        {
            var streaks = ContributionCalculator.GetStreaks(Days(4, 3, 2), Today);

            Assert.Equal(3, streaks.Longest);
            Assert.Equal(0, streaks.Current);
        }

        [Fact]
        public void LongestStreakCanBeOlderThanCurrent()
        {
            var streaks = ContributionCalculator.GetStreaks(Days(30, 29, 28, 27, 1, 0), Today);

            Assert.Equal(4, streaks.Longest);
            Assert.Equal(2, streaks.Current);
        }

        [Fact]
        public void StreakContinuesOverTheNewYear()
        {
            var days = new[] { new DateTime(2025, 12, 30), new DateTime(2025, 12, 31), new DateTime(2026, 1, 1), new DateTime(2026, 1, 2) };

            var streaks = ContributionCalculator.GetStreaks(days, new DateTime(2026, 1, 3));

            Assert.Equal(4, streaks.Longest);
            Assert.Equal(4, streaks.Current);
        }

        [Fact]
        public void StreakContinuesOverTheLeapDay()
        {
            var days = new[] { new DateTime(2028, 2, 28), new DateTime(2028, 2, 29), new DateTime(2028, 3, 1) };

            var streaks = ContributionCalculator.GetStreaks(days, new DateTime(2028, 3, 1));

            Assert.Equal(3, streaks.Longest);
            Assert.Equal(3, streaks.Current);
        }

        [Fact]
        public void StreakInTheFutureIsNotCurrent()
        {
            var streaks = ContributionCalculator.GetStreaks([Today.AddDays(1)], Today);

            Assert.Equal(1, streaks.Longest);
            Assert.Equal(0, streaks.Current);
        }

        [Fact]
        public void MissingDaysAreFilledWithZeros()
        {
            var counts = new List<TwContributionCount>
            {
                new() { Date = new DateTime(2025, 12, 30), Count = 2 },
                new() { Date = new DateTime(2026, 1, 2), Count = 5 },
                new() { Date = new DateTime(2020, 1, 1), Count = 9 }
            };

            var days = ContributionCalculator.FillMissingDays(counts, new DateTime(2025, 12, 29), new DateTime(2026, 1, 3));

            Assert.Equal(6, days.Count);
            Assert.Equal(new DateTime(2025, 12, 29), days[0].Date);
            Assert.Equal(new DateTime(2026, 1, 3), days[5].Date);
            Assert.Equal([0, 2, 0, 0, 5, 0], days.Select(o => o.Count));
        }

        [Fact]
        public void MissingMonthsAreFilledWithZeros()
        {
            var counts = new List<TwContributionCount>
            {
                new() { Date = new DateTime(2025, 11, 1), Count = 4 },
                new() { Date = new DateTime(2026, 1, 1), Count = 3 },
                new() { Date = new DateTime(2026, 1, 20), Count = 4 }
            };

            var months = ContributionCalculator.FillMissingMonths(counts, new DateTime(2026, 2, 17), 4);

            Assert.Equal(4, months.Count);
            Assert.Equal(new DateTime(2025, 11, 1), months[0].Date);
            Assert.Equal(new DateTime(2026, 2, 1), months[3].Date);
            Assert.Equal([4, 0, 7, 0], months.Select(o => o.Count));
        }

        [Fact]
        public void TwentyFourMonthsCoverTwoYears()
        {
            var months = ContributionCalculator.FillMissingMonths([], new DateTime(2026, 12, 5), 24);

            Assert.Equal(24, months.Count);
            Assert.Equal(new DateTime(2025, 1, 1), months[0].Date);
            Assert.Equal(new DateTime(2026, 12, 1), months[23].Date);
            Assert.All(months, o => Assert.Equal(0, o.Count));
        }
    }
}
