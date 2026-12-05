using TightWiki.Plugin.Models;
using TightWiki.Repository.Models;

namespace TightWiki.ViewModels.Admin
{
    public class ContributionReportViewModel
        : TwViewModel
    {
        public TwContributionReportFilter Filter { get; set; } = new();

        /// <summary>
        /// The selected roles and users, so the filter can show them again.
        /// </summary>
        public List<TwRole> SelectedRoles { get; set; } = new();
        public List<TwAccountProfile> SelectedUsers { get; set; } = new();

        public List<string> Namespaces { get; set; } = new();

        public TwContributionReport Report { get; set; } = new();
        public List<TwContributionReportUser> Users { get; set; } = new();
        public int PaginationPageCount { get; set; }

        /// <summary>
        /// The period is short enough to chart the edits per day, otherwise they are charted per month.
        /// </summary>
        public bool ChartByDay { get; set; }
        public List<TwContributionCount> ChartEdits { get; set; } = new();

        public List<int> HeatmapValues { get; set; } = new();
        public DateTime HeatmapFirstDay { get; set; }

        /// <summary>
        /// The index of the first heatmap day inside of the period, the days before it are faded.
        /// </summary>
        public int HeatmapFirstSelectedIndex { get; set; }
        public int MaxNamespaceEdits { get; set; }
    }
}
