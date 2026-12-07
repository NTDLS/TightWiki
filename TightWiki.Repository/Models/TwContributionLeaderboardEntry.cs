namespace TightWiki.Repository.Models
{
    /// <summary>
    /// One row of the contribution leaderboard: the contributions of a single user.
    /// </summary>
    public class TwContributionLeaderboardEntry
    {
        public Guid UserId { get; set; }
        public string AccountName { get; set; } = string.Empty;
        public string Navigation { get; set; } = string.Empty;
        public int TotalRevisions { get; set; }
        public int PagesCreated { get; set; }

        /// <summary>
        /// The number of revisions made by the user in the last 30 days.
        /// </summary>
        public int RecentEdits { get; set; }

        public int PaginationPageSize { get; set; }
        public int PaginationPageCount { get; set; }
    }
}
