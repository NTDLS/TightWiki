using TightWiki.Repository.Models;

namespace TightWiki.ViewModels.Profile
{
    public class LeaderboardViewModel
        : TwViewModel
    {
        public List<TwContributionLeaderboardEntry> Entries { get; set; } = new();
        public int PaginationPageCount { get; set; }

        /// <summary>
        /// The rank of the first entry on the page, so the rank continues across pages.
        /// </summary>
        public int FirstRank { get; set; } = 1;

        /// <summary>
        /// True when the names link to the public profiles, which is only the case when public profiles are enabled.
        /// </summary>
        public bool LinkToProfiles { get; set; }

        public TwWikiTrends Trends { get; set; } = new();
        public List<int> HeatmapValues { get; set; } = new();
        public int HeatmapTotal { get; set; }
        public int MaxNamespaceEdits { get; set; }
    }
}
