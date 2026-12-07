using TightWiki.Library;
using TightWiki.Library.Dummy;

namespace TightWiki.Tests.Unit
{
    public class RelativeAgeTests
    {
        private static string Age(DateTime from, DateTime to)
            => Utility.GetRelativeAge(from, to, new TwVerbatimLocalizationText());

        [Fact]
        public void SameDayIsToday()
        {
            Assert.Equal("today", Age(new DateTime(2026, 12, 4, 0, 5, 0), new DateTime(2026, 12, 4, 23, 55, 0)));
        }

        [Fact]
        public void DateInTheFutureIsToday()
        {
            Assert.Equal("today", Age(new DateTime(2026, 12, 5), new DateTime(2026, 12, 4)));
        }

        [Fact]
        public void OneDayIsSingular()
        {
            Assert.Equal("1 day ago", Age(new DateTime(2026, 12, 3), new DateTime(2026, 12, 4)));
        }

        [Fact]
        public void ZeroPartsAreLeftOut()
        {
            Assert.Equal("1 year, 3 days ago", Age(new DateTime(2025, 12, 1), new DateTime(2026, 12, 4)));
            Assert.Equal("2 years ago", Age(new DateTime(2024, 12, 4), new DateTime(2026, 12, 4)));
        }

        [Fact]
        public void YearsMonthsAndDaysAreCalendarBased()
        {
            Assert.Equal("2 years, 3 months, 5 days ago", Age(new DateTime(2024, 9, 1), new DateTime(2026, 12, 6)));
        }

        [Fact]
        public void MonthBoundaryIsNotAFullMonth()
        {
            Assert.Equal("30 days ago", Age(new DateTime(2026, 3, 1), new DateTime(2026, 3, 31)));
            Assert.Equal("1 month ago", Age(new DateTime(2026, 2, 28), new DateTime(2026, 3, 28)));
            Assert.Equal("27 days ago", Age(new DateTime(2026, 1, 31), new DateTime(2026, 2, 27)));
            Assert.Equal("1 month ago", Age(new DateTime(2026, 1, 31), new DateTime(2026, 2, 28)));
        }

        [Fact]
        public void LeapDayAnniversaryInANonLeapYear()
        {
            Assert.Equal("1 year ago", Age(new DateTime(2024, 2, 29), new DateTime(2025, 2, 28)));
            Assert.Equal("11 months, 29 days ago", Age(new DateTime(2024, 2, 29), new DateTime(2025, 2, 27)));
            Assert.Equal("3 years, 11 months, 30 days ago", Age(new DateTime(2024, 2, 29), new DateTime(2028, 2, 28)));
        }

        [Fact]
        public void LeapYearHasAnExtraDay()
        {
            Assert.Equal("2 months, 1 day ago", Age(new DateTime(2024, 2, 28), new DateTime(2024, 4, 29)));
            Assert.Equal("1 year ago", Age(new DateTime(2023, 12, 31), new DateTime(2024, 12, 31)));
            Assert.Equal("1 year, 1 day ago", Age(new DateTime(2023, 2, 28), new DateTime(2024, 2, 29)));
        }
    }
}
