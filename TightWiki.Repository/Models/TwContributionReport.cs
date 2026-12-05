namespace TightWiki.Repository.Models
{
    /// <summary>
    /// The summary of the users selected by a report filter, the comparison of the selected roles and the charts,
    /// all for the period and namespace of the filter. The daily series has an entry for every day of the period.
    /// </summary>
    public class TwContributionReport
    {
        public int UserCount { get; set; }
        public int ActiveUsers { get; set; }
        public int Edits { get; set; }
        public int PagesCreated { get; set; }
        public int PagesContributedTo { get; set; }
        public int ActiveDays { get; set; }
        public List<TwRoleContribution> Roles { get; set; } = new();
        public List<TwContributionCount> DailyEdits { get; set; } = new();
        public List<TwNamespaceEdits> TopNamespaces { get; set; } = new();
    }
}
