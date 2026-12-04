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
    }
}
