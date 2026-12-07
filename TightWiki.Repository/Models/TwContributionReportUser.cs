namespace TightWiki.Repository.Models
{
    /// <summary>
    /// One row of the contribution report: the contributions of a single user in the period and namespace of the filter.
    /// </summary>
    public class TwContributionReportUser
    {
        public Guid UserId { get; set; }
        public string AccountName { get; set; } = string.Empty;
        public string Navigation { get; set; } = string.Empty;
        public int Edits { get; set; }
        public int PagesCreated { get; set; }
        public int ActiveDays { get; set; }

        /// <summary>
        /// The last edit within the period and namespace, null if there is none.
        /// </summary>
        public DateTime? LastEditDate { get; set; }

        public int PaginationPageSize { get; set; }
        public int PaginationPageCount { get; set; }
    }
}
