namespace TightWiki.Repository.Models
{
    /// <summary>
    /// A monthly count of one metric (Contributors, Pages or Registrations). The date is the first day of the month.
    /// </summary>
    public class TwWikiMonthlyCount
        : TwContributionCount
    {
        public string Metric { get; set; } = string.Empty;
    }
}
