using NTDLS.SqliteDapperWrapper;
using TightWiki.Plugin.Interfaces.Repository;
using TightWiki.Repository.Models;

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

        public ContributionRepository(ITwPageRepository pageRepository)
        {
            _pagesFactory = pageRepository.PagesFactory;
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
    }
}
