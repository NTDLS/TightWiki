namespace TightWiki.Repository.Models
{
    /// <summary>
    /// The activity of the whole wiki. The four totals come from the summary query. Active contributors are the users
    /// who edited a page in the last 30 days. The monthly series cover the last 24 months and the daily series the
    /// last 12 months, both ending today, with zeros for the periods without any activity.
    /// </summary>
    public class TwWikiTrends
    {
        public int TotalEdits { get; set; }
        public int TotalPages { get; set; }
        public int RegisteredUsers { get; set; }
        public int ActiveContributors { get; set; }
        public List<TwContributionCount> MonthlyEdits { get; set; } = new();
        public List<TwContributionCount> MonthlyPages { get; set; } = new();
        public List<TwContributionCount> MonthlyRegistrations { get; set; } = new();
        public List<TwContributionCount> MonthlyContributors { get; set; } = new();
        public List<TwContributionCount> DailyEdits { get; set; } = new();
        public List<TwNamespaceEdits> TopNamespaces { get; set; } = new();
    }
}
