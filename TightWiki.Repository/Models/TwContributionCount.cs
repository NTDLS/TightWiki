namespace TightWiki.Repository.Models
{
    /// <summary>
    /// The number of edits made on a day, or in a month (then the date is the first day of the month).
    /// </summary>
    public class TwContributionCount
    {
        public DateTime Date { get; set; }
        public int Count { get; set; }
    }
}
