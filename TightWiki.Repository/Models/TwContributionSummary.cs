namespace TightWiki.Repository.Models
{
    /// <summary>
    /// The contributions of a single user, as shown on the public profile.
    /// </summary>
    public class TwContributionSummary
    {
        public int TotalRevisions { get; set; }
        public int PagesCreated { get; set; }

        /// <summary>
        /// The date of the most recent revision made by the user, or null if the user has never edited a page.
        /// </summary>
        public DateTime? LastEditDate { get; set; }
    }
}
