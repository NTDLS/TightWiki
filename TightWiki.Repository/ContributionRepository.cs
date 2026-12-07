using NTDLS.SqliteDapperWrapper;
using TightWiki.Plugin.Interfaces.Repository;
using TightWiki.Repository.Helpers;
using TightWiki.Repository.Models;
using static TightWiki.Plugin.TwConstants;

namespace TightWiki.Repository
{
    /// <summary>
    /// Summarizes what users have contributed to the wiki. Only the pages database is read, so deleted pages and
    /// their revisions are never counted.
    /// </summary>
    /// <remarks>
    /// This is not part of ITwPageRepository because that interface is a public contract for plugins
    /// and its models live in TightWiki.Plugin.
    /// </remarks>
    public class ContributionRepository
    {
        private readonly SqliteManagedFactory _pagesFactory;
        private readonly ITwConfigurationRepository _configurationRepository;

        public ContributionRepository(ITwPageRepository pageRepository, ITwConfigurationRepository configurationRepository)
        {
            _pagesFactory = pageRepository.PagesFactory;
            _configurationRepository = configurationRepository;
        }

        /// <summary>
        /// Returns the contributions of a user, or null if the user has no profile.
        /// </summary>
        public async Task<TwContributionSummary?> GetContributionSummaryByUserId(Guid userId)
        {
            return await _pagesFactory.EphemeralAsync(async o =>
            {
                using var users_db = o.Attach("users.db", "users_db");
                return await o.QuerySingleOrDefaultAsync<TwContributionSummary>("GetContributionSummaryByUserId.sql", new { UserId = userId });
            });
        }

        /// <summary>
        /// Returns the contributions of a user grouped by namespace, most contributed to first.
        /// Pages without a namespace are returned with an empty namespace.
        /// </summary>
        public async Task<List<TwNamespaceContribution>> GetContributionsByNamespaceByUserId(Guid userId)
            => await _pagesFactory.QueryAsync<TwNamespaceContribution>("GetContributionsByNamespaceByUserId.sql", new { UserId = userId });

        /// <summary>
        /// Returns the number of edits of a user for each day with an edit, oldest first, for the whole history.
        /// Active days, the first edit, streaks, the heatmap and the months are all derived from this one series.
        /// </summary>
        //The days are UTC days, not days in the time zone of the user.
        //PageRevision.ModifiedByUserId has no index, so the query scans the table.
        public async Task<List<TwContributionCount>> GetEditsPerDayByUserId(Guid userId)
            => await _pagesFactory.QueryAsync<TwContributionCount>("GetEditsPerDayByUserId.sql", new { UserId = userId });

        /// <summary>
        /// Returns the pages with the most revisions made by a user, the most edited first.
        /// </summary>
        public async Task<List<TwMostEditedPage>> GetMostEditedPagesByUserId(Guid userId, int topCount = 5)
            => await _pagesFactory.QueryAsync<TwMostEditedPage>("GetMostEditedPagesByUserId.sql", new { UserId = userId, TopCount = topCount });

        /// <summary>
        /// Returns the total views of the pages created by a user, or null if no view statistics
        /// exist for any of them (nothing has been viewed or the statistics are not collected).
        /// </summary>
        public async Task<int?> GetViewsOfCreatedPagesByUserId(Guid userId)
        {
            return await _pagesFactory.EphemeralAsync(async o =>
            {
                using var statistics_db = o.Attach("statistics.db", "statistics_db");
                return await o.ExecuteScalarAsync<int?>("GetViewsOfCreatedPagesByUserId.sql", new { UserId = userId });
            });
        }

        /// <summary>
        /// Returns the totals, the monthly trends of the last 24 months, the daily edits and the most edited namespaces
        /// of the last 12 months of the whole wiki.
        /// Only edits of users with a profile are counted.
        /// </summary>
        //The trends are calculated on every view and scan the whole PageRevision table.
        public async Task<TwWikiTrends> GetWikiTrends(int topNamespaceCount = 10)
        {
            var now = DateTime.UtcNow;
            var param = new
            {
                RecentSince = now.AddDays(-30),
                MonthlySince = new DateTime(now.Year, now.Month, 1).AddMonths(-23),
                DailySince = now.Date.AddYears(-1).AddDays(1),
                TopCount = topNamespaceCount
            };

            return await _pagesFactory.EphemeralAsync(async o =>
            {
                using var users_db = o.Attach("users.db", "users_db");

                var monthly = await o.QueryAsync<TwWikiMonthlyCount>("GetWikiMonthlyTrends.sql", param);
                //The daily edits cover the 24 months, the months are summed from them and the heatmap uses the last 12 months.
                var daily = await o.QueryAsync<TwContributionCount>("GetWikiEditsPerDay.sql", param);

                var trends = await o.QuerySingleAsync<TwWikiTrends>("GetWikiSummary.sql", param);
                trends.MonthlyEdits = ContributionCalculator.FillMissingMonths(daily, now, 24);
                trends.MonthlyPages = ContributionCalculator.FillMissingMonths(monthly.Where(m => m.Metric == "Pages"), now, 24);
                trends.MonthlyRegistrations = ContributionCalculator.FillMissingMonths(monthly.Where(m => m.Metric == "Registrations"), now, 24);
                trends.MonthlyContributors = ContributionCalculator.FillMissingMonths(monthly.Where(m => m.Metric == "Contributors"), now, 24);
                trends.DailyEdits = ContributionCalculator.FillMissingDays(daily, param.DailySince, now);
                trends.TopNamespaces = await o.QueryAsync<TwNamespaceEdits>("GetWikiTopNamespaces.sql", param);
                return trends;
            });
        }

        /// <summary>
        /// Returns one page of the contribution leaderboard. Only users with a profile and at least one contribution are listed.
        /// The default order is the most revisions first.
        /// </summary>
        public async Task<List<TwContributionLeaderboardEntry>> GetContributionLeaderboardPaged(int pageNumber, string? orderBy = null, string? orderByDirection = null, int? pageSize = null)
        {
            pageSize ??= await _configurationRepository.Get<int>(TwConfigGroup.Customization, "Pagination Size");

            //The "recent" window is fixed at 30 days.
            var param = new
            {
                PageNumber = pageNumber,
                PageSize = pageSize,
                RecentSince = DateTime.UtcNow.AddDays(-30)
            };

            return await _pagesFactory.EphemeralAsync(async o =>
            {
                using var users_db = o.Attach("users.db", "users_db");
                var query = RepositoryHelpers.TransposeOrderby("GetContributionLeaderboardPaged.sql", orderBy, orderByDirection);
                return await o.QueryAsync<TwContributionLeaderboardEntry>(query, param);
            });
        }

        /// <summary>
        /// Returns the summary of the users selected by the filter, the comparison of the selected roles and the charts.
        /// Only edits of users with a profile in the period and namespace of the filter are counted.
        /// </summary>
        public async Task<TwContributionReport> GetContributionReport(TwContributionReportFilter filter, int topNamespaceCount = 10)
        {
            return await RunReportQuery(filter, async o =>
            {
                var report = await o.QuerySingleAsync<TwContributionReport>("GetContributionReportSummary.sql");

                if (filter.RoleIds.Count > 0)
                {
                    report.Roles = await o.QueryAsync<TwRoleContribution>("GetContributionReportRoles.sql");
                }

                var daily = await o.QueryAsync<TwContributionCount>("GetContributionReportEditsPerDay.sql");
                report.DailyEdits = ContributionCalculator.FillMissingDays(daily, filter.From.Date, filter.To.Date);
                report.TopNamespaces = await o.QueryAsync<TwNamespaceEdits>("GetContributionReportTopNamespaces.sql", new { TopCount = topNamespaceCount });
                return report;
            });
        }

        /// <summary>
        /// Returns one page of the users selected by the filter with their contributions in the period and namespace
        /// of the filter. Users without a contribution are included with zeros. The default order is the most edits first.
        /// </summary>
        public async Task<List<TwContributionReportUser>> GetContributionReportUsersPaged(TwContributionReportFilter filter, int pageNumber, string? orderBy = null, string? orderByDirection = null, int? pageSize = null)
        {
            pageSize ??= await _configurationRepository.Get<int>(TwConfigGroup.Customization, "Pagination Size");

            return await RunReportQuery(filter, async o =>
            {
                var param = new { PageNumber = pageNumber, PageSize = pageSize };
                var query = RepositoryHelpers.TransposeOrderby("GetContributionReportUsersPaged.sql", orderBy, orderByDirection);
                return await o.QueryAsync<TwContributionReportUser>(query, param);
            });
        }

        /// <summary>
        /// Builds the temporary tables with the selected users and their edits and pages once, so that every part of
        /// the report reads the same data, runs the query on the same connection and drops the tables again.
        /// </summary>
        private async Task<T> RunReportQuery<T>(TwContributionReportFilter filter, Func<SqliteManagedInstance, Task<T>> query)
        {
            var param = new
            {
                AllUsers = filter.UserIds.Count == 0 && filter.RoleIds.Count == 0,
                From = filter.From.Date,
                ToExclusive = filter.To.Date.AddDays(1),
                filter.Namespace
            };

            //CreateTempTableFrom has no Guid overload, so the ids go in as text. Guid.ToString() is lower case while the
            //profiles may store upper case, so the query compares them case-insensitively.
            var userIds = filter.UserIds.Select(o => o.ToString()).ToList();

            return await _pagesFactory.EphemeralAsync(async o =>
            {
                using var users_db = o.Attach("users.db", "users_db");
                using var tempUserIds = o.CreateTempTableFrom("TempReportUserIds", userIds);
                using var tempRoleIds = o.CreateTempTableFrom("TempReportRoleIds", filter.RoleIds);
                try
                {
                    await o.ExecuteAsync("CreateContributionReportData.sql", param);
                    return await query(o);
                }
                finally
                {
                    await o.ExecuteAsync("DropContributionReportData.sql");
                }
            });
        }
    }
}
