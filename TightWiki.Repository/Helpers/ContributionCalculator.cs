using TightWiki.Repository.Models;

namespace TightWiki.Repository.Helpers
{
    /// <summary>
    /// Pure helpers that turn the per-day edit counts of a user into the displayed series and streaks.
    /// All dates are UTC days.
    /// </summary>
    public static class ContributionCalculator
    {
        /// <summary>
        /// Calculates the longest run of consecutive days with an edit and the current run.
        /// The current run is the one ending today or yesterday, otherwise it is zero.
        /// The days must be unique, sorted ascending and without a time, which is how the query returns them.
        /// </summary>
        public static (int Longest, int Current) GetStreaks(IEnumerable<DateTime> editDays, DateTime today)
        {
            int longest = 0;
            int run = 0;
            DateTime? previous = null;
            foreach (var day in editDays)
            {
                if (previous != null && (day - previous.Value).Days == 1)
                {
                    run++;
                }
                else
                {
                    run = 1;
                }

                if (run > longest)
                {
                    longest = run;
                }
                previous = day;
            }

            //The last run is the current one only if it reaches yesterday or today.
            int current = 0;
            if (previous != null)
            {
                var daysSinceLast = (today.Date - previous.Value).Days;
                if (daysSinceLast >= 0 && daysSinceLast <= 1)
                {
                    current = run;
                }
            }

            return (longest, current);
        }

        /// <summary>
        /// Returns one entry for every day from "from" to "to" (both included), zero for days without an edit.
        /// Counts outside of the range are ignored.
        /// </summary>
        public static List<TwContributionCount> FillMissingDays(IEnumerable<TwContributionCount> counts, DateTime from, DateTime to)
        {
            var countsByDay = new Dictionary<DateTime, int>();
            foreach (var item in counts)
            {
                countsByDay[item.Date.Date] = item.Count;
            }

            var result = new List<TwContributionCount>();
            for (var day = from.Date; day <= to.Date; day = day.AddDays(1))
            {
                countsByDay.TryGetValue(day, out int count);
                result.Add(new TwContributionCount { Date = day, Count = count });
            }
            return result;
        }

        /// <summary>
        /// Returns one entry for each of the "monthCount" months ending with the month of "lastMonth",
        /// zero for months without an edit. The counts are per day (or per month) and the entries of a month are summed.
        /// The date of an entry is the first day of its month.
        /// </summary>
        public static List<TwContributionCount> FillMissingMonths(IEnumerable<TwContributionCount> counts, DateTime lastMonth, int monthCount)
        {
            var countsByMonth = new Dictionary<DateTime, int>();
            foreach (var item in counts)
            {
                var month = new DateTime(item.Date.Year, item.Date.Month, 1);
                countsByMonth.TryGetValue(month, out int sum);
                countsByMonth[month] = sum + item.Count;
            }

            var firstMonth = new DateTime(lastMonth.Year, lastMonth.Month, 1).AddMonths(1 - monthCount);
            var result = new List<TwContributionCount>();
            for (int i = 0; i < monthCount; i++)
            {
                var month = firstMonth.AddMonths(i);
                countsByMonth.TryGetValue(month, out int count);
                result.Add(new TwContributionCount { Date = month, Count = count });
            }
            return result;
        }
    }
}
