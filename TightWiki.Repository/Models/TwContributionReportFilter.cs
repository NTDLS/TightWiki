namespace TightWiki.Repository.Models
{
    /// <summary>
    /// Selects the users and the period of a contribution report. The users are the selected users plus the members
    /// of the selected roles, or all users with a profile when both lists are empty.
    /// </summary>
    public class TwContributionReportFilter
    {
        public List<Guid> UserIds { get; set; } = new();
        public List<int> RoleIds { get; set; } = new();

        /// <summary>
        /// The first day of the period (UTC), included.
        /// </summary>
        public DateTime From { get; set; }

        /// <summary>
        /// The last day of the period (UTC), included.
        /// </summary>
        public DateTime To { get; set; }

        /// <summary>
        /// Only this namespace is counted. Null means all namespaces and an empty string means pages without a namespace.
        /// </summary>
        public string? Namespace { get; set; }
    }
}
