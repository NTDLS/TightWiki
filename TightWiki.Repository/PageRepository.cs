using DuoVia.FuzzyStrings;
using Microsoft.Extensions.Configuration;
using NTDLS.Helpers;
using NTDLS.SqliteDapperWrapper;
using TightWiki.Library;
using TightWiki.Library.Caching;
using TightWiki.Library.Extensions;
using TightWiki.Library.Security;
using TightWiki.Plugin;
using TightWiki.Plugin.Interfaces;
using TightWiki.Plugin.Interfaces.Repository;
using TightWiki.Plugin.Models;
using TightWiki.Repository.Helpers;
using static TightWiki.Plugin.TwConstants;

namespace TightWiki.Repository
{
    public class PageRepository
        : ITwPageRepository
    {
        readonly private ITwConfigurationRepository _configurationRepository;
        readonly private ITwStatisticsRepository _statisticsRepository;
        readonly private ITwAttachmentStorage _attachmentStorage;
        readonly private ITwLoggingRepository _loggingRepository;

        public SqliteManagedFactory PagesFactory { get; private set; }
        public SqliteManagedFactory DeletedPagesFactory { get; private set; }
        public SqliteManagedFactory DeletedPageRevisionsFactory { get; private set; }

        public PageRepository(IConfiguration configuration,
            ITwConfigurationRepository configurationRepository,
            ITwStatisticsRepository statisticsRepository,
            ITwAttachmentStorage attachmentStorage,
            ITwLoggingRepository loggingRepository)
        {
            _configurationRepository = configurationRepository;
            _statisticsRepository = statisticsRepository;
            _attachmentStorage = attachmentStorage;
            _loggingRepository = loggingRepository;

            var configDatabaseFile = configurationRepository.ConfigFactory.Ephemeral(o => o.NativeConnection.DataSource);

            var safeDbPath = Path.GetDirectoryName(configDatabaseFile)
                ?? throw new Exception("Could not determine directory of configuration database file");

            PagesFactory = new(configuration.GetDatabaseConnectionString("PagesConnection", "pages.db", Path.Combine(safeDbPath, "pages.db")));
            DeletedPagesFactory = new(configuration.GetDatabaseConnectionString("DeletedPagesConnection", "deletedpages.db", Path.Combine(safeDbPath, "deletedpages.db")));
            DeletedPageRevisionsFactory = new(configuration.GetDatabaseConnectionString("DeletedPageRevisionsConnection", "deletedpagerevisions.db", Path.Combine(safeDbPath, "deletedpagerevisions.db")));
        }

        public async Task<List<TwPage>> AutoCompletePage(string? searchText)
            => await PagesFactory.QueryAsync<TwPage>("AutoCompletePage.sql", new { SearchText = searchText ?? string.Empty });

        public async Task<List<string>> AutoCompleteNamespace(string? searchText)
            => await PagesFactory.QueryAsync<string>("AutoCompleteNamespace.sql", new { SearchText = searchText ?? string.Empty });

        public async Task<TwPage?> GetPageRevisionInfoById(int pageId, int? revision = null)
        {
            var param = new
            {
                PageId = pageId,
                Revision = revision
            };

            return await PagesFactory.QuerySingleOrDefaultAsync<TwPage>("GetPageRevisionInfoById.sql", param);
        }

        public async Task<TwProcessingInstructionCollection> GetPageProcessingInstructionsByPageId(int pageId)
        {
            var cacheKey = MemCacheKeyFunction.Build(MemCache.Category.Page, [pageId]);

            return (await MemCache.AddOrGetAsync(cacheKey, async () =>
            {
                var param = new
                {
                    PageId = pageId
                };

                return new TwProcessingInstructionCollection()
                {
                    Collection = (await PagesFactory.QueryAsync<TwProcessingInstruction>("GetPageProcessingInstructionsByPageId.sql", param)).ToList()
                };
            })).EnsureNotNull();
        }

        public async Task<List<TwPageTag>> GetPageTagsById(int pageId)
        {
            var cacheKey = MemCacheKeyFunction.Build(MemCache.Category.Page, [pageId]);

            return (await MemCache.AddOrGetAsync(cacheKey, async () =>
            {
                var param = new
                {
                    PageId = pageId
                };

                return await PagesFactory.QueryAsync<TwPageTag>("GetPageTagsById.sql", param);
            })).EnsureNotNull();
        }

        public async Task<List<TwPageRevision>> GetPageRevisionsInfoByNavigationPaged(
            string navigation, int pageNumber, string? orderBy = null, string? orderByDirection = null, int? pageSize = null)
        {
            pageSize ??= await _configurationRepository.Get<int>(TwConfigGroup.Customization, "Pagination Size");

            var param = new
            {
                Navigation = navigation,
                PageNumber = pageNumber,
                PageSize = pageSize
            };

            return await PagesFactory.EphemeralAsync(async o =>
            {
                using var users_db = o.Attach("users.db", "users_db");

                var query = RepositoryHelpers.TransposeOrderby("GetPageRevisionsInfoByNavigationPaged.sql", orderBy, orderByDirection);
                return await o.QueryAsync<TwPageRevision>(query, param);
            });
        }

        public async Task<List<TwPageRevision>> GetTopRecentlyModifiedPagesInfoByUserId(Guid userId, int topCount)
        {
            var param = new
            {
                UserId = userId,
                TopCount = topCount
            };

            return await PagesFactory.QueryAsync<TwPageRevision>("GetTopRecentlyModifiedPagesInfoByUserId.sql", param);
        }

        public async Task<string?> GetPageNavigationByPageId(int pageId)
        {
            var param = new
            {
                PageId = pageId
            };

            return await PagesFactory.ExecuteScalarAsync<string>("GetPageNavigationByPageId.sql", param);
        }

        public async Task<List<TwPage>> GetTopViewedPagesInfo(int topCount)
        {
            var param = new
            {
                TopCount = topCount
            };

            return await PagesFactory.EphemeralAsync(async o =>
            {
                using var statistics_db = o.Attach("statistics.db", "statistics_db");
                return await o.QueryAsync<TwPage>("GetTopViewedPagesInfo.sql", param);
            });
        }

        public async Task<List<TwPage>> GetTopEditedPagesInfo(int topCount)
        {
            var param = new
            {
                TopCount = topCount
            };

            return await PagesFactory.QueryAsync<TwPage>("GetTopEditedPagesInfo.sql", param);
        }

        public async Task<List<TwPage>> GetTopRecentlyModifiedPagesInfo(int topCount)
        {
            var param = new
            {
                TopCount = topCount
            };

            return await PagesFactory.QueryAsync<TwPage>("GetTopRecentlyModifiedPagesInfo.sql", param);
        }

        public async Task<List<TwPage>> GetTopRecentlyCreatedPagesInfo(int topCount)
        {
            var param = new
            {
                TopCount = topCount
            };

            return await PagesFactory.QueryAsync<TwPage>("GetTopRecentlyCreatedPagesInfo.sql", param);
        }

        private async Task<List<TwPageSearchToken>> GetFuzzyPageSearchTokens(List<TwPageToken> tokens, double minimumMatchScore)
        {
            return await PagesFactory.EphemeralAsync(async o =>
            {
                var param = new
                {
                    MinimumMatchScore = minimumMatchScore,
                    TokenCount = tokens.Count
                };

                using var tempTable = o.CreateTempTableFrom("TempSearchTerms", tokens.Distinct());
                return await o.QueryAsync<TwPageSearchToken>("GetFuzzyPageSearchTokens.sql", param);
            });
        }

        private async Task<List<TwPageSearchToken>> GetExactPageSearchTokens(List<TwPageToken> tokens, double minimumMatchScore)
        {
            return await PagesFactory.EphemeralAsync(async o =>
            {
                var param = new
                {
                    MinimumMatchScore = minimumMatchScore,
                    TokenCount = tokens.Count
                };

                using var tempTable = o.CreateTempTableFrom("TempSearchTerms", tokens.Distinct());
                return await o.QueryAsync<TwPageSearchToken>("GetExactPageSearchTokens.sql", param);
            });
        }

        /// <summary>The most search terms that are considered, any beyond this are ignored.</summary>
        private const int MaximumSearchTerms = 20;
        /// <summary>The longest search term that is considered, longer terms are truncated.</summary>
        private const int MaximumSearchTermLength = 64;

        /// <summary>
        /// Puts search terms in the same form as the indexed page tokens (lower case, letters and digits only, without accents),
        /// and limits their number and length.
        /// </summary>
        private static List<string> NormalizeSearchTerms(List<string> searchTerms)
        {
            return searchTerms
                .SelectMany(o => Utility.TokenizeText(o))
                .Select(o => o.ToLowerInvariant())
                .Select(o => o.Length > MaximumSearchTermLength ? o.Substring(0, MaximumSearchTermLength) : o)
                .Where(o => o.Length > 0)
                .Distinct()
                .Take(MaximumSearchTerms)
                .ToList();
        }

        private async Task<List<TwPageSearchToken>> GetMeteredPageSearchTokens(List<string> searchTerms, bool allowFuzzyMatching)
        {
            searchTerms = NormalizeSearchTerms(searchTerms);
            if (searchTerms.Count == 0)
            {
                return new List<TwPageSearchToken>();
            }

            var minimumMatchScore = await _configurationRepository.Get<float>(TwConfigGroup.Search, "Minimum Match Score");

            //The cache is cleared whenever a page is indexed, and the settings that change the result are part of the key.
            var cacheKey = MemCacheKeyFunction.Build(MemCache.Category.Search, [string.Join(',', searchTerms), allowFuzzyMatching, minimumMatchScore]);

            return (await MemCache.AddOrGetAsync(cacheKey, async () =>
            {
                var searchTokens = searchTerms.Select(o =>
                                    new TwPageToken
                                    {
                                        Token = o,
                                        DoubleMetaphone = o.ToDoubleMetaphone()
                                    }).ToList();

                if (allowFuzzyMatching == true)
                {
                    var allTokens = await GetExactPageSearchTokens(searchTokens, minimumMatchScore / 2.0);
                    var fuzzyTokens = await GetFuzzyPageSearchTokens(searchTokens, minimumMatchScore / 2.0);

                    allTokens.AddRange(fuzzyTokens);

                    //A page can be found by both an exact and a fuzzy match, the two contribute to the same score.
                    //The score that is filtered on is the same score that is reported and used for ordering.
                    return allTokens
                            .GroupBy(token => token.PageId)
                            .Select(group => new TwPageSearchToken
                            {
                                PageId = group.Key,
                                Match = Math.Min(1.0, group.Sum(g => g.Match)),
                                Weight = group.Sum(g => g.Weight),
                                Score = group.Sum(g => g.Score)
                            })
                            .Where(token => token.Score >= minimumMatchScore)
                            .ToList();
                }
                else
                {
                    //Without fuzzy matching there is nothing to combine with, so the full threshold applies (as it does when fuzzy matching is on).
                    return await GetExactPageSearchTokens(searchTokens, minimumMatchScore);
                }
            })).EnsureNotNull();
        }

        public async Task<List<TwPage>> PageSearch(List<string> searchTerms)
            => await PageSearch(searchTerms, null);

        public async Task<List<TwPage>> PageSearch(List<string> searchTerms, bool? allowFuzzyMatching)
        {
            if (searchTerms.Count == 0)
            {
                return new List<TwPage>();
            }

            allowFuzzyMatching ??= await _configurationRepository.Get<bool>(TwConfigGroup.Search, "Allow Fuzzy Matching");
            var meteredSearchTokens = await GetMeteredPageSearchTokens(searchTerms, allowFuzzyMatching == true);
            if (meteredSearchTokens.Count == 0)
            {
                return new List<TwPage>();
            }

            return await PagesFactory.EphemeralAsync(async o =>
            {
                var param = new
                {
                    MaximumScore = meteredSearchTokens.Max(t => t.Score)
                };

                using var users_db = o.Attach("users.db", "users_db");
                using var tempTable = o.CreateTempTableFrom("TempSearchTerms", meteredSearchTokens);
                return await o.QueryAsync<TwPage>("PageSearch.sql", param);
            });
        }

        public async Task<List<TwPage>> PageSearchPaged(List<string> searchTerms, int pageNumber, int? pageSize = null, bool? allowFuzzyMatching = null)
        {
            if (searchTerms.Count == 0)
            {
                return new List<TwPage>();
            }

            pageSize ??= await _configurationRepository.Get<int>(TwConfigGroup.Customization, "Pagination Size");
            allowFuzzyMatching ??= await _configurationRepository.Get<bool>(TwConfigGroup.Search, "Allow Fuzzy Matching");

            var meteredSearchTokens = await GetMeteredPageSearchTokens(searchTerms, allowFuzzyMatching == true);
            if (meteredSearchTokens.Count == 0)
            {
                return new List<TwPage>();
            }

            return await PagesFactory.EphemeralAsync(async o =>
            {
                var param = new
                {
                    PageNumber = pageNumber,
                    PageSize = pageSize,
                    MaximumScore = meteredSearchTokens.Max(t => t.Score)
                };

                using var users_db = o.Attach("users.db", "users_db");
                using var tempTable = o.CreateTempTableFrom("TempSearchTerms", meteredSearchTokens);
                var results = await o.QueryAsync<TwPage>("PageSearchPaged.sql", param);
                return results;
            });
        }

        public async Task<List<TwRelatedPage>> GetSimilarPagesPaged(int pageId, int similarity, int pageNumber, int? pageSize = null)
        {
            pageSize ??= await _configurationRepository.Get<int>(TwConfigGroup.Customization, "Pagination Size");

            var param = new
            {
                PageId = pageId,
                Similarity = similarity,
                PageNumber = pageNumber,
                PageSize = pageSize
            };

            return await PagesFactory.QueryAsync<TwRelatedPage>("GetSimilarPagesPaged.sql", param);
        }

        public async Task<List<TwRelatedPage>> GetRelatedPagesPaged(int pageId, int pageNumber, int? pageSize = null)
        {
            pageSize ??= await _configurationRepository.Get<int>(TwConfigGroup.Customization, "Pagination Size");

            var param = new
            {
                PageId = pageId,
                PageNumber = pageNumber,
                PageSize = pageSize
            };

            return await PagesFactory.QueryAsync<TwRelatedPage>("GetRelatedPagesPaged.sql", param);
        }

        public async Task<List<TwRelatedPage>> GetBacklinkPagesPaged(int pageId, int pageNumber, int? pageSize = null)
        {
            pageSize ??= await _configurationRepository.Get<int>(TwConfigGroup.Customization, "Pagination Size");

            var param = new
            {
                PageId = pageId,
                PageNumber = pageNumber,
                PageSize = pageSize
            };

            return await PagesFactory.QueryAsync<TwRelatedPage>("GetBacklinkPagesPaged.sql", param);
        }

        public async Task FlushPageCache(int pageId)
        {
            var pageNavigation = await GetPageNavigationByPageId(pageId);
            MemCache.ClearCategory(MemCacheKey.Build(MemCache.Category.Page, [pageNavigation]));
            MemCache.ClearCategory(MemCacheKey.Build(MemCache.Category.Page, [pageId]));
        }

        public async Task InsertPageComment(int pageId, Guid userId, string body)
        {
            var param = new
            {
                PageId = pageId,
                UserId = userId,
                Body = body,
                CreatedDate = DateTime.UtcNow
            };

            await PagesFactory.ExecuteAsync("InsertPageComment.sql", param);

            await FlushPageCache(pageId);
        }

        public async Task DeletePageCommentById(int pageId, int commentId)
        {
            var param = new
            {
                PageId = pageId,
                CommentId = commentId
            };

            await PagesFactory.ExecuteAsync("DeletePageCommentById.sql", param);

            await FlushPageCache(pageId);
        }

        public async Task DeletePageCommentByUserAndId(int pageId, Guid userId, int commentId)
        {
            var param = new
            {
                PageId = pageId,
                UserId = userId,
                CommentId = commentId
            };

            await PagesFactory.ExecuteAsync("DeletePageCommentByUserAndId.sql", param);

            await FlushPageCache(pageId);
        }

        public async Task<int> GetTotalPageCommentCount(int pageId)
            => await PagesFactory.ExecuteScalarAsync<int>("GetTotalPageCommentCount.sql", new { PageId = pageId });

        public async Task<List<TwPageComment>> GetPageCommentsPaged(string navigation, int pageNumber)
        {
            var paginationSize = await _configurationRepository.Get<int>(TwConfigGroup.Customization, "Pagination Size");

            var cacheKey = MemCacheKeyFunction.Build(MemCache.Category.Page, [navigation, pageNumber, paginationSize]);

            return (await MemCache.AddOrGetAsync(cacheKey, async () =>
            {
                var param = new
                {
                    Navigation = navigation,
                    PageNumber = pageNumber,
                    PageSize = paginationSize
                };

                return await PagesFactory.EphemeralAsync(async o =>
                {
                    using var users_db = o.Attach("users.db", "users_db");
                    return await o.QueryAsync<TwPageComment>("GetPageCommentsPaged.sql", param);
                });
            })).EnsureNotNull();
        }

        public async Task<List<TwNonexistentPage>> GetMissingPagesPaged(int pageNumber, string? orderBy = null, string? orderByDirection = null)
        {
            var paginationSize = await _configurationRepository.Get<int>(TwConfigGroup.Customization, "Pagination Size");

            var param = new
            {
                PageNumber = pageNumber,
                PageSize = paginationSize
            };

            var query = RepositoryHelpers.TransposeOrderby("GetMissingPagesPaged.sql", orderBy, orderByDirection);
            return await PagesFactory.QueryAsync<TwNonexistentPage>(query, param);
        }

        public async Task UpdateSinglePageReference(string pageNavigation, int pageId)
        {
            var param = new
            {
                @PageId = pageId,
                @PageNavigation = pageNavigation
            };

            await PagesFactory.ExecuteAsync("UpdateSinglePageReference.sql", param);

            await FlushPageCache(pageId);
        }

        public async Task UpdatePageReferences(int pageId, List<TwPageReference> referencesPageNavigations)
        {
            await PagesFactory.EphemeralAsync(async o =>
            {
                var param = new
                {
                    PageId = pageId
                };

                using var tempTable = o.CreateTempTableFrom("TempReferences", referencesPageNavigations.Distinct());
                return await o.QueryAsync<TwPage>("UpdatePageReferences.sql", param);
            });

            await FlushPageCache(pageId);
        }

        public async Task<List<TwPage>> GetAllPagesByInstructionPaged(int pageNumber, string? instruction = null)
        {
            var paginationSize = await _configurationRepository.Get<int>(TwConfigGroup.Customization, "Pagination Size");

            var param = new
            {
                PageNumber = pageNumber,
                PageSize = paginationSize,
                Instruction = instruction
            };

            return await PagesFactory.EphemeralAsync(async o =>
            {
                using var users_db = o.Attach("users.db", "users_db");
                return await o.QueryAsync<TwPage>("GetAllPagesByInstructionPaged.sql", param);
            });
        }

        public async Task<List<int>> GetDeletedPageIdsByTokens(List<string>? tokens)
        {
            if (tokens == null || tokens.Count == 0)
            {
                return new List<int>();
            }

            return await DeletedPagesFactory.EphemeralAsync(async o =>
            {
                var param = new
                {
                    TokenCount = tokens.Count
                };

                using var tempTable = o.CreateTempTableFrom("TempTokens", tokens);
                return await o.QueryAsync<int>("GetDeletedPageIdsByTokens.sql", param);
            });
        }

        public async Task<List<int>> GetPageIdsByTokens(List<string>? tokens)
        {
            if (tokens == null || tokens.Count == 0)
            {
                return new List<int>();
            }

            return await PagesFactory.EphemeralAsync(async o =>
            {
                var param = new
                {
                    TokenCount = tokens.Count
                };

                using var tempTable = o.CreateTempTableFrom("TempTokens", tokens);
                return await o.QueryAsync<int>("GetPageIdsByTokens.sql", param);
            });
        }

        public async Task<List<TwPage>> GetAllNamespacePagesPaged(int pageNumber, string namespaceName,
            string? orderBy = null, string? orderByDirection = null)
        {
            var paginationSize = await _configurationRepository.Get<int>(TwConfigGroup.Customization, "Pagination Size");

            var param = new
            {
                PageNumber = pageNumber,
                PageSize = paginationSize,
                Namespace = namespaceName
            };

            return await PagesFactory.EphemeralAsync(async o =>
            {
                using var users_db = o.Attach("users.db", "users_db");
                var query = RepositoryHelpers.TransposeOrderby("GetAllNamespacePagesPaged.sql", orderBy, orderByDirection);
                return await o.QueryAsync<TwPage>(query, param);
            });
        }

        /// <summary>
        /// Unlike the search, this method returns all pages and allows them to be paired down using the search terms.
        /// Whereas the search requires a search term to get results. The matching here is also exact, no score based matching.
        /// </summary>
        public async Task<List<TwPage>> GetAllPagesPaged(int pageNumber,
            string? orderBy = null, string? orderByDirection = null, List<string>? searchTerms = null)
        {
            var paginationSize = await _configurationRepository.Get<int>(TwConfigGroup.Customization, "Pagination Size");

            var param = new
            {
                PageNumber = pageNumber,
                PageSize = paginationSize
            };

            if (searchTerms?.Count > 0)
            {
                var pageIds = await GetPageIdsByTokens(searchTerms);

                return await PagesFactory.EphemeralAsync(async o =>
                {
                    using var users_db = o.Attach("users.db", "users_db");
                    using var deletedpagerevisions_db = o.Attach("deletedpagerevisions.db", "deletedpagerevisions_db");
                    using var tempTable = o.CreateTempTableFrom("TempPageIds", pageIds);

                    var query = RepositoryHelpers.TransposeOrderby("GetAllPagesByPageIdPaged.sql", orderBy, orderByDirection);
                    return await o.QueryAsync<TwPage>(query, param);
                });
            }

            return await PagesFactory.EphemeralAsync(async o =>
            {
                using var users_db = o.Attach("users.db", "users_db");
                using var deletedpagerevisions_db = o.Attach("deletedpagerevisions.db", "deletedpagerevisions_db");

                var query = RepositoryHelpers.TransposeOrderby("GetAllPagesPaged.sql", orderBy, orderByDirection);
                return await o.QueryAsync<TwPage>(query, param);
            });
        }

        /// <summary>
        /// Unlike the search, this method returns all pages and allows them to be paired down using the search terms.
        /// Whereas the search requires a search term to get results. The matching here is also exact, no score based matching.
        /// </summary>
        public async Task<List<TwPage>> GetAllDeletedPagesPaged(int pageNumber, string? orderBy = null,
            string? orderByDirection = null, List<string>? searchTerms = null)
        {
            var paginationSize = await _configurationRepository.Get<int>(TwConfigGroup.Customization, "Pagination Size");

            var param = new
            {
                PageNumber = pageNumber,
                PageSize = paginationSize
            };

            if (searchTerms?.Count > 0)
            {
                var pageIds = await GetDeletedPageIdsByTokens(searchTerms);
                return await DeletedPagesFactory.EphemeralAsync(async o =>
                {
                    using var users_db = o.Attach("users.db", "users_db");
                    using var tempTable = o.CreateTempTableFrom("TempPageIds", pageIds);

                    var query = RepositoryHelpers.TransposeOrderby("GetAllDeletedPagesByPageIdPaged.sql", orderBy, orderByDirection);
                    return await o.QueryAsync<TwPage>(query, param);
                });
            }

            return await DeletedPagesFactory.EphemeralAsync(async o =>
            {
                using var users_db = o.Attach("users.db", "users_db");
                var query = RepositoryHelpers.TransposeOrderby("GetAllDeletedPagesPaged.sql", orderBy, orderByDirection);
                return await o.QueryAsync<TwPage>(query, param);
            });
        }

        public async Task<List<TwNamespaceStat>> GetAllNamespacesPaged(int pageNumber, string? orderBy = null, string? orderByDirection = null)
        {
            var paginationSize = await _configurationRepository.Get<int>(TwConfigGroup.Customization, "Pagination Size");

            var param = new
            {
                PageNumber = pageNumber,
                PageSize = paginationSize
            };

            var query = RepositoryHelpers.TransposeOrderby("GetAllNamespacesPaged.sql", orderBy, orderByDirection);

            return await PagesFactory.QueryAsync<TwNamespaceStat>(query, param);
        }

        public async Task<List<string>> GetAllNamespaces()
            => await PagesFactory.QueryAsync<string>("GetAllNamespaces.sql");

        public async Task<List<TwPage>> GetAllPages()
            => await PagesFactory.QueryAsync<TwPage>("GetAllPages.sql");

        public async Task<List<TwPage>> GetAllTemplatePages()
            => await PagesFactory.QueryAsync<TwPage>("GetAllTemplatePages.sql");

        public async Task<List<TwFeatureTemplate>> GetAllFeatureTemplates()
        {
            return (await MemCache.AddOrGetAsync(MemCacheKeyFunction.Build(MemCache.Category.Configuration), async () =>
            {
                return (await PagesFactory.QueryAsync<TwFeatureTemplate>("GetAllFeatureTemplates.sql")).ToList();
            })).EnsureNotNull();
        }

        public async Task UpdatePageProcessingInstructions(int pageId, List<string> instructions)
        {
            await PagesFactory.EphemeralAsync(async o =>
            {
                var param = new
                {
                    PageId = pageId
                };

                instructions = instructions.Select(o => o.ToLowerInvariant()).Distinct().ToList();

                using var tempTable = o.CreateTempTableFrom("TempInstructions", instructions);
                return await o.QueryAsync<TwPage>("UpdatePageProcessingInstructions.sql", param);
            });

            await FlushPageCache(pageId);
        }

        public async Task<TwPage?> GetPageRevisionById(int pageId, int? revision = null)
        {
            return await MemCache.AddOrGetAsync(MemCacheKeyFunction.Build(MemCache.Category.Page, [pageId, revision]), async () =>
            {
                var param = new
                {
                    PageId = pageId,
                    Revision = revision
                };

                return await PagesFactory.QuerySingleOrDefaultAsync<TwPage>("GetPageRevisionById.sql", param);
            });
        }

        public async Task<List<TwPageToken>> GetSearchTokensByPageId(int pageId)
        {
            return await PagesFactory.QueryAsync<TwPageToken>("GetSearchTokensByPageId.sql",
                new { PageId = pageId });
        }

        public async Task SavePageSearchTokens(List<TwPageToken> items)
        {
            await PagesFactory.EphemeralAsync(async o =>
            {
                using var tempTable = o.CreateTempTableFrom("TempTokens", items.Distinct());
                return await o.QueryAsync<TwPage>("SavePageSearchTokens.sql");
            });
        }

        public async Task TruncateAllPageRevisions(string confirm)
        {
            if (confirm != "YES") //Are you REALLY sure?
            {
                return;
            }
            else
            {
                var revisionsBefore = await PagesFactory.QueryAsync<TwPageFileRevisionKey>("GetAllPageFileRevisionKeys.sql");

                await PagesFactory.EphemeralAsync(async o =>
                {
                    var transaction = o.BeginTransaction();
                    try
                    {
                        await o.ExecuteAsync("TruncateAllPageRevisions.sql");
                        transaction.Commit();
                    }
                    catch
                    {
                        transaction.Rollback();
                        throw;
                    }
                });

                await TruncateAttachmentContent(revisionsBefore);
            }
        }

        /// <summary>
        /// TruncateAllPageRevisions.sql keeps only the latest revision of each page file and renumbers it to revision 1.
        /// This does the same to the attachment storage: the latest revision's content becomes revision 1 and the
        ///  content of every other revision, and of page files that no longer exist, is deleted.
        /// </summary>
        private async Task TruncateAttachmentContent(List<TwPageFileRevisionKey> revisionsBefore)
        {
            var remainingPageFileIds = (await PagesFactory.QueryAsync<TwPageFileRevisionKey>("GetAllPageFileRevisionKeys.sql"))
                .Select(o => o.PageFileId).ToHashSet();

            foreach (var pageFile in revisionsBefore.GroupBy(o => o.PageFileId))
            {
                try
                {
                    var keptRevision = remainingPageFileIds.Contains(pageFile.Key)
                        ? pageFile.Max(o => o.Revision) : (int?)null;

                    foreach (var revision in pageFile.Select(o => o.Revision).Where(o => o != keptRevision))
                    {
                        _attachmentStorage.Delete(pageFile.Key, revision);
                    }

                    if (keptRevision != null)
                    {
                        _attachmentStorage.MoveRevision(pageFile.Key, keptRevision.Value, 1);
                    }
                }
                catch (Exception ex)
                {
                    await _loggingRepository.WriteException($"Failed to truncate the attachment content for page file {pageFile.Key}.",
                        ex.GetBaseException().Message, ex.StackTrace);
                }
            }
        }

        public async Task<int> GetCurrentPageRevision(int pageId)
        {
            return await MemCache.AddOrGetAsync(MemCacheKeyFunction.Build(MemCache.Category.Page, [pageId]), async () =>
            {
                var param = new
                {
                    PageId = pageId,
                };

                return await PagesFactory.ExecuteScalarAsync<int>("GetCurrentPageRevision.sql", param);
            });
        }

        public async Task<int> GetCurrentPageRevision(SqliteManagedInstance connection, int pageId)
        {
            return await MemCache.AddOrGetAsync(MemCacheKeyFunction.Build(MemCache.Category.Page, [pageId]), async () =>
            {
                var param = new
                {
                    PageId = pageId,
                };

                return await connection.ExecuteScalarAsync<int>("GetCurrentPageRevision.sql", param);
            });
        }

        public async Task<TwPage?> GetLimitedPageInfoByIdAndRevision(int pageId, int? revision = null)
        {
            var cacheKey = MemCacheKeyFunction.Build(MemCache.Category.Page, [pageId, revision]);

            return await MemCache.AddOrGetAsync(cacheKey, async () =>
            {
                var param = new
                {
                    PageId = pageId,
                    Revision = revision
                };

                return await PagesFactory.QuerySingleOrDefaultAsync<TwPage>("GetLimitedPageInfoByIdAndRevision.sql", param);
            });
        }

        /// <summary>
        /// Inserts a new page if Page.Id == 0, other wise updates the page. All metadata is written to the database.
        /// </summary>
        public async Task<int> UpsertPage(ITwEngine wikifier, ITwSharedLocalizationText localizer, TwPage page, ITwSessionState? sessionState = null)
        {
            bool isNewlyCreated = page.Id == 0;

            page.Id = await SavePage(page);

            await RefreshPageMetadata(wikifier, localizer, page, sessionState);

            if (isNewlyCreated)
            {
                //This will update the PageId of references that have been saved to the navigation link.
                await UpdateSinglePageReference(page.Navigation, page.Id);
            }

            return page.Id;
        }

        /// <summary>
        /// Rebuilds the page and writes all aspects to the database.
        /// </summary>
        /// <param name="sessionState"></param>
        /// <param name="query"></param>
        /// <param name="page"></param>
        public async Task RefreshPageMetadata(ITwEngine wikifier, ITwSharedLocalizationText localizer, TwPage page, ITwSessionState? sessionState = null)
        {
            //We omit function calls from the tokenization process because they are too dynamic for static searching.
            var state = await wikifier.Transform(localizer, sessionState, page, null, [TwMatchType.StandardFunction]);

            await UpdatePageTags(page.Id, state.Tags);
            await UpdatePageProcessingInstructions(page.Id, state.ProcessingInstructions);

            var pageTokens = (await ParsePageTokens(state)).Select(o =>
                      new TwPageToken
                      {
                          PageId = page.Id,
                          Token = o.Token,
                          DoubleMetaphone = o.DoubleMetaphone,
                          Weight = o.Weight
                      }).ToList();

            await SavePageSearchTokens(pageTokens);
            await UpdatePageReferences(page.Id, state.OutgoingLinks);

            //Cached search matches are now out of date.
            MemCache.ClearCategory(MemCache.Category.Search);

            MemCache.ClearCategory(MemCacheKey.Build(MemCache.Category.Page, [page.Id]));
            MemCache.ClearCategory(MemCacheKey.Build(MemCache.Category.Page, [page.Navigation]));
        }

        public async Task<List<TwAggregatedSearchToken>> ParsePageTokens(ITwEngineState state)
        {
            var parsedTokens = new List<WeightedSearchToken>();

            parsedTokens.AddRange(await ComputeParsedPageTokens(state.HtmlResult, 1));
            parsedTokens.AddRange(await ComputeParsedPageTokens(state.Page.Description, 1.2));
            parsedTokens.AddRange(await ComputeParsedPageTokens(string.Join(" ", state.Tags), 1.4));
            parsedTokens.AddRange(await ComputeParsedPageTokens(state.Page.Name, 1.6));

            var aggregatedTokens = parsedTokens.GroupBy(o => o.Token).Select(o => new TwAggregatedSearchToken
            {
                Token = o.Key,
                DoubleMetaphone = o.Key.ToDoubleMetaphone(),
                Weight = o.Sum(g => g.Weight)
            }).ToList();

            return aggregatedTokens;
        }

        internal async Task<List<WeightedSearchToken>> ComputeParsedPageTokens(string content, double weightMultiplier)
        {
            var searchConfig = await _configurationRepository.GetConfigurationEntryValuesByGroupName(TwConfigGroup.Search);

            var exclusionWords = searchConfig?.Value<string>("Word Exclusions")?
                .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries).Select(o => Utility.FoldDiacritics(o)).Distinct() ?? new List<string>();
            var strippedContent = Html.StripHtml(content);

            var tokens = Utility.TokenizeText(strippedContent);

            if (searchConfig?.Value<bool>("Split Camel Case") == true)
            {
                var allSplitTokens = new List<string>();

                foreach (var token in tokens)
                {
                    var splitTokens = Text.SplitCamelCase(token);
                    if (splitTokens.Count > 1)
                    {
                        splitTokens.ForEach(t => allSplitTokens.Add(t));
                    }
                }

                tokens.AddRange(allSplitTokens);
            }

            tokens = tokens.ConvertAll(d => d.ToLowerInvariant());

            tokens.RemoveAll(o => exclusionWords.Contains(o));

            var searchTokens = (from w in tokens
                                group w by w into g
                                select new WeightedSearchToken
                                {
                                    Token = g.Key,
                                    Weight = g.Count() * weightMultiplier
                                }).ToList();

            return searchTokens.Where(o => string.IsNullOrWhiteSpace(o.Token) == false).ToList();
        }

        /// <summary>
        /// Creates a new page or updates an existing page and its revision history in the data store.
        /// 
        /// DO NOT USE DIRECLTY: Use UpsertPage() instead.
        /// </summary>
        /// <remarks>If the page content or metadata has changed, a new revision is created and all
        /// attachments are associated with the latest revision. The method automatically manages transaction handling
        /// and revision incrementing.</remarks>
        /// <param name="page">The page to create or update. The page's properties determine whether a new page is created or an existing
        /// page is updated. Cannot be null.</param>
        /// <returns>The unique identifier of the created or updated page.</returns>
        private async Task<int> SavePage(TwPage page)
        {
            var pageUpsertParam = new
            {
                PageId = page.Id,
                Name = page.Name,
                Navigation = TwNamespaceNavigation.CleanAndValidate(page.Name),
                Description = page.Description,
                Body = page.Body ?? string.Empty,
                Namespace = page.Namespace,
                CreatedByUserId = page.CreatedByUserId,
                CreatedDate = page.CreatedDate,
                ModifiedByUserId = page.ModifiedByUserId,
                ModifiedDate = DateTime.UtcNow
            };

            var newDataHash = SecurityUtility.Crc32(page.Body ?? string.Empty);

            await PagesFactory.EphemeralAsync(async o =>
            {
                var transaction = o.BeginTransaction();

                try
                {
                    int currentPageRevision = 0;
                    bool hasPageChanged = false;

                    if (page.Id == 0)
                    {
                        //This is a new page, just insert it.
                        page.Id = await o.ExecuteScalarAsync<int>("CreatePage.sql", pageUpsertParam);
                        hasPageChanged = true;
                    }
                    else
                    {
                        //Get current page so we can determine if anything has changed.
                        var currentRevisionInfo = await GetLimitedPageInfoByIdAndRevision(page.Id)
                            ?? throw new Exception("The page could not be found.");

                        currentPageRevision = currentRevisionInfo.Revision;

                        //Determine if anything has actually changed.
                        hasPageChanged = currentRevisionInfo.Name != page.Name
                            || currentRevisionInfo.Namespace != page.Namespace
                            || currentRevisionInfo.Description != page.Description
                            || currentRevisionInfo.ChangeSummary != page.ChangeSummary
                            || currentRevisionInfo.DataHash != newDataHash;

                        //Only touch the page when it has changed, otherwise saving an unchanged page (including
                        //  re-seeding the help pages during an upgrade) would stamp it as modified without a new revision.
                        if (hasPageChanged)
                        {
                            await o.ExecuteAsync("UpdatePage.sql", pageUpsertParam);
                        }
                    }

                    if (hasPageChanged)
                    {
                        currentPageRevision++;

                        var updatePageRevisionNumberParam = new
                        {
                            PageId = page.Id,
                            PageRevision = currentPageRevision
                        };
                        //The page content has actually changed (according to the checksum), so we will bump the page revision.
                        await o.ExecuteAsync("UpdatePageRevisionNumber.sql", updatePageRevisionNumberParam);

                        var insertPageRevisionParam = new
                        {
                            PageId = page.Id,
                            Name = page.Name,
                            Namespace = page.Namespace,
                            Description = page.Description,
                            Body = page.Body,
                            DataHash = newDataHash,
                            PageRevision = currentPageRevision,
                            ChangeSummary = page.ChangeSummary ?? string.Empty,
                            ModifiedByUserId = page.ModifiedByUserId,
                            ModifiedDate = DateTime.UtcNow,
                        };
                        //Insert the new actual page revision entry (this is the data).
                        await o.ExecuteAsync("InsertPageRevision.sql", insertPageRevisionParam);

                        var reassociateAllPageAttachmentsParam = new
                        {
                            PageId = page.Id,
                            PageRevision = currentPageRevision,
                        };
                        //Associate all page attachments with the latest revision.
                        await o.ExecuteAsync("ReassociateAllPageAttachments.sql", reassociateAllPageAttachmentsParam);
                    }

                    transaction.Commit();
                }
                catch
                {
                    transaction.Rollback();
                    throw;
                }
            });

            return page.Id;
        }

        /// <summary>
        /// Gets the page info without the content.
        /// </summary>
        public async Task<TwPage?> GetPageInfoByNavigation(string navigation)
        {
            return await MemCache.AddOrGetAsync(MemCacheKeyFunction.Build(MemCache.Category.Page, [navigation]), async () =>
            {
                var param = new
                {
                    Navigation = navigation
                };

                return await PagesFactory.QuerySingleOrDefaultAsync<TwPage?>("GetPageInfoByNavigation.sql", param);
            });
        }

        public async Task<int> GetPageRevisionCountByPageId(int pageId)
        {
            return await MemCache.AddOrGetAsync(MemCacheKeyFunction.Build(MemCache.Category.Page, [pageId]), async () =>
            {
                var param = new
                {
                    PageId = pageId
                };

                return await PagesFactory.ExecuteScalarAsync<int>("GetPageRevisionCountByNavigation.sql", param);
            });
        }

        public async Task RestoreDeletedPageByPageId(int pageId)
        {
            var param = new
            {
                PageId = pageId
            };

            await PagesFactory.EphemeralAsync(async o =>
            {
                var transaction = o.BeginTransaction();
                try
                {
                    using var deletedpages_db = o.Attach("deletedpages.db", "deletedpages_db");
                    await o.ExecuteAsync("RestoreDeletedPageByPageId.sql", param);
                    transaction.Commit();
                }
                catch
                {
                    transaction.Rollback();
                    throw;
                }
            });

            await FlushPageCache(pageId);
            MemCache.ClearCategory(MemCache.Category.Search); //Pages that are deleted or restored change what can be found.
        }

        public async Task MovePageRevisionToDeletedById(int pageId, int revision, Guid userId)
        {
            var param = new
            {
                PageId = pageId,
                Revision = revision,
                DeletedByUserId = userId,
                DeletedDate = DateTime.UtcNow
            };

            await PagesFactory.EphemeralAsync(async o =>
            {
                var transaction = o.BeginTransaction();
                try
                {
                    using var deletedpagerevisions_db = o.Attach("deletedpagerevisions.db", "deletedpagerevisions_db");
                    await o.ExecuteAsync("MovePageRevisionToDeletedById.sql", param);
                    transaction.Commit();
                }
                catch
                {
                    transaction.Rollback();
                    throw;
                }
            });

            await FlushPageCache(pageId);
        }

        public async Task MovePageToDeletedById(int pageId, Guid userId)
        {
            var param = new
            {
                PageId = pageId,
                DeletedByUserId = userId,
                DeletedDate = DateTime.UtcNow
            };

            await PagesFactory.EphemeralAsync(async o =>
            {
                var transaction = o.BeginTransaction();
                try
                {
                    using var deletedpages_db = o.Attach("deletedpages.db", "deletedpages_db");

                    await o.ExecuteAsync("MovePageToDeletedById.sql", param);
                    transaction.Commit();
                    await _statisticsRepository.DeletePageStatisticsByPageId(pageId);
                }

                catch
                {
                    transaction.Rollback();
                    throw;
                }
            });

            await FlushPageCache(pageId);
            MemCache.ClearCategory(MemCache.Category.Search); //Pages that are deleted or restored change what can be found.
        }

        public async Task PurgeDeletedPageByPageId(int pageId)
        {
            var param = new
            {
                PageId = pageId
            };

            var purgedContent = await DeletedPagesFactory.QueryAsync<TwPageFileRevisionKey>("GetPageFileRevisionKeysByPageId.sql", param);
            await DeletedPagesFactory.ExecuteAsync("PurgeDeletedPageByPageId.sql", param);
            await DeleteUnreferencedAttachmentContent(purgedContent);

            await PurgeDeletedPageRevisionsByPageId(pageId);

            await FlushPageCache(pageId);
            MemCache.ClearCategory(MemCache.Category.Search); //Pages that are deleted or restored change what can be found.
        }

        public async Task PurgeDeletedPages()
        {
            var purgedContent = await DeletedPagesFactory.QueryAsync<TwPageFileRevisionKey>("GetAllPageFileRevisionKeys.sql");
            await DeletedPagesFactory.ExecuteAsync("PurgeDeletedPages.sql");
            await DeleteUnreferencedAttachmentContent(purgedContent);

            await PurgeDeletedPageRevisions();
        }

        public async Task<int> GetCountOfPageAttachmentsById(int pageId)
        {
            var param = new
            {
                PageId = pageId
            };

            return await PagesFactory.ExecuteScalarAsync<int>("GetCountOfPageAttachmentsById.sql", param);
        }

        public async Task<TwPage?> GetDeletedPageById(int pageId)
        {
            var param = new
            {
                PageId = pageId
            };

            return await DeletedPagesFactory.EphemeralAsync(async o =>
            {
                using var users_db = o.Attach("users.db", "users_db");
                return await o.QuerySingleOrDefaultAsync<TwPage>("GetDeletedPageById.sql", param);
            });
        }

        public async Task<TwPage?> GetLatestPageRevisionById(int pageId)
        {
            var param = new
            {
                PageId = pageId
            };

            return await PagesFactory.EphemeralAsync(async o =>
            {
                using var users_db = o.Attach("users.db", "users_db");
                return await o.QuerySingleOrDefaultAsync<TwPage>("GetLatestPageRevisionById.sql", param);
            });
        }

        public async Task<int> GetPageNextRevision(int pageId, int revision)
        {
            var param = new
            {
                PageId = pageId,
                Revision = revision
            };

            return await PagesFactory.ExecuteScalarAsync<int>("GetPageNextRevision.sql", param);
        }

        public async Task<int> GetPagePreviousRevision(int pageId, int revision)
        {
            var param = new
            {
                PageId = pageId,
                Revision = revision
            };

            return await PagesFactory.ExecuteScalarAsync<int>("GetPagePreviousRevision.sql", param);
        }

        public async Task<List<TwDeletedPageRevision>> GetDeletedPageRevisionsByIdPaged(int pageId, int pageNumber,
            string? orderBy = null, string? orderByDirection = null)
        {
            var paginationSize = await _configurationRepository.Get<int>(TwConfigGroup.Customization, "Pagination Size");

            var param = new
            {
                PageId = pageId,
                PageNumber = pageNumber,
                PageSize = paginationSize
            };

            return await DeletedPageRevisionsFactory.EphemeralAsync(async o =>
            {
                using var users_db = o.Attach("users.db", "users_db");

                var query = RepositoryHelpers.TransposeOrderby("GetDeletedPageRevisionsByIdPaged.sql", orderBy, orderByDirection);
                return await o.QueryAsync<TwDeletedPageRevision>(query, param);
            });
        }

        public async Task PurgeDeletedPageRevisions()
        {
            await DeletedPageRevisionsFactory.ExecuteAsync("PurgeDeletedPageRevisions.sql");
        }

        public async Task PurgeDeletedPageRevisionsByPageId(int pageId)
        {
            var param = new
            {
                PageId = pageId
            };

            await DeletedPageRevisionsFactory.ExecuteAsync("PurgeDeletedPageRevisionsByPageId.sql", param);

            await FlushPageCache(pageId);
        }

        public async Task PurgeDeletedPageRevisionByPageIdAndRevision(int pageId, int revision)
        {
            var param = new
            {
                PageId = pageId,
                Revision = revision
            };

            await DeletedPageRevisionsFactory.ExecuteAsync("PurgeDeletedPageRevisionByPageIdAndRevision.sql", param);

            await FlushPageCache(pageId);
        }

        public async Task RestoreDeletedPageRevisionByPageIdAndRevision(int pageId, int revision)
        {
            var param = new
            {
                PageId = pageId,
                Revision = revision
            };

            await DeletedPageRevisionsFactory.EphemeralAsync(async o =>
            {
                using var users_db = o.Attach("pages.db", "pages_db");
                await o.ExecuteAsync("RestoreDeletedPageRevisionByPageIdAndRevision.sql", param);
            });

            await FlushPageCache(pageId);
        }

        public async Task<TwDeletedPageRevision?> GetDeletedPageRevisionById(int pageId, int revision)
        {
            var param = new
            {
                PageId = pageId,
                Revision = revision
            };

            return await DeletedPageRevisionsFactory.EphemeralAsync(async o =>
            {
                using var users_db = o.Attach("users.db", "users_db");
                return await o.QueryFirstOrDefaultAsync<TwDeletedPageRevision>("GetDeletedPageRevisionById.sql", param);
            });
        }

        public async Task<TwPage?> GetPageRevisionByNavigation(TwNamespaceNavigation navigation, int? revision = null)
        {
            var param = new
            {
                Navigation = navigation.Canonical,
                Revision = revision
            };

            return await PagesFactory.EphemeralAsync(async o =>
            {
                using var users_db = o.Attach("users.db", "users_db");
                return await o.QuerySingleOrDefaultAsync<TwPage>("GetPageRevisionByNavigation.sql", param);
            });
        }

        public async Task<TwPage?> GetPageRevisionByNavigation(string givenNavigation, int? revision = null, bool refreshCache = false)
        {
            var navigation = new TwNamespaceNavigation(givenNavigation);

            var param = new
            {
                Navigation = navigation.Canonical,
                Revision = revision
            };

            var cacheKey = MemCacheKeyFunction.Build(MemCache.Category.Page, [navigation.Canonical, revision]);

            if (refreshCache)
            {
                MemCache.Remove(cacheKey);
            }

            return await MemCache.AddOrGetAsync(cacheKey, async () =>
            {
                return await PagesFactory.EphemeralAsync(async o =>
                {
                    using var users_db = o.Attach("users.db", "users_db");
                    return await o.QuerySingleOrDefaultAsync<TwPage>("GetPageRevisionByNavigation.sql", param);
                });
            });
        }

        #region Tags.

        public async Task<List<TwTagAssociation>> GetAssociatedTags(string tag)
            => await GetAssociatedTags(tag, null);

        public async Task<List<TwTagAssociation>> GetAssociatedTags(string? tag, string? namespaceName)
        {
            var param = new
            {
                Tag = string.IsNullOrWhiteSpace(tag) ? null : TwNavigation.Clean(tag),
                Namespace = string.IsNullOrWhiteSpace(namespaceName) ? null : namespaceName.Trim()
            };

            return await PagesFactory.QueryAsync<TwTagAssociation>("GetAssociatedTags.sql", param);
        }

        public async Task<List<TwPage>> GetPageInfoByNamespaces(List<string> namespaces)
        {
            return await PagesFactory.EphemeralAsync(async o =>
            {
                using var tempTable = o.CreateTempTableFrom("TempNamespaces", namespaces);
                return await o.QueryAsync<TwPage>("GetPageInfoByNamespaces.sql");
            });
        }

        public async Task<List<TwPage>> GetPageInfoByTags(IEnumerable<string> tags)
        {
            var cleanedTags = tags.Select(o => TwNavigation.Clean(o));

            return await PagesFactory.EphemeralAsync(async o =>
            {
                using var tempTable = o.CreateTempTableFrom("TempTags", cleanedTags);
                return await o.QueryAsync<TwPage>("GetPageInfoByTags.sql");
            });
        }

        public async Task<List<TwPage>> GetPageInfoByTag(string tag)
        {
            return await PagesFactory.EphemeralAsync(async o =>
            {
                using var tempTable = o.CreateTempTableFrom("TempTags", new List<string> { TwNavigation.Clean(tag) });
                return await o.QueryAsync<TwPage>("GetPageInfoByTags.sql");
            });
        }

        public async Task UpdatePageTags(int pageId, List<string> tags)
        {
            await PagesFactory.EphemeralAsync(async o =>
            {
                var paramTags = tags
                    .Select(o => new
                    {
                        Tag = o,
                        Navigation = TwNavigation.Clean(o)
                    })
                    .DistinctBy(o => o.Navigation);

                using var tempTable = o.CreateTempTableFrom("TempTags", paramTags);
                var param = new
                {
                    PageId = pageId
                };

                return await o.QueryAsync<TwPage>("UpdatePageTags.sql", param);
            });
        }

        #endregion

        #region Page Files.

        public async Task DetachPageRevisionAttachment(string pageNavigation, string fileNavigation, int pageRevision)
        {
            var param = new
            {
                PageNavigation = pageNavigation,
                FileNavigation = fileNavigation,
                PageRevision = pageRevision
            };

            await PagesFactory.ExecuteAsync("DetachPageRevisionAttachment.sql", param);
        }

        public async Task<TwRenameAttachmentResult> RenamePageAttachment(string pageNavigation, string fileNavigation, string newName)
        {
            var pageFileId = await PagesFactory.QuerySingleOrDefaultAsync<int?>("GetPageFileIdByPageNavigationAndFileNavigation.sql",
                new { PageNavigation = pageNavigation, FileNavigation = fileNavigation });
            if (pageFileId == null)
            {
                return TwRenameAttachmentResult.NotFound;
            }

            var changes = await PagesFactory.ExecuteScalarAsync<int>("RenamePageFile.sql",
                new { PageFileId = pageFileId, Name = newName, NewNavigation = TwNavigation.Clean(newName) });
            if (changes == 0)
            {
                return TwRenameAttachmentResult.NameInUse;
            }

            //Pages (this one and any that link to its files) and resized images are cached under the old name.
            MemCache.ClearCategory(MemCache.Category.Page);

            return TwRenameAttachmentResult.Renamed;
        }

        public async Task SetPageSourceHash(int pageId, int revision, string? sourceHash)
        {
            await PagesFactory.ExecuteAsync("SetPageSourceHash.sql",
                new { PageId = pageId, Revision = revision, SourceHash = string.IsNullOrWhiteSpace(sourceHash) ? null : sourceHash.Trim() });

            await FlushPageCache(pageId);
        }

        public async Task<bool> SetPageAttachmentCaption(string pageNavigation, string fileNavigation, string? caption)
        {
            var pageFileId = await PagesFactory.QuerySingleOrDefaultAsync<int?>("GetPageFileIdByPageNavigationAndFileNavigation.sql",
                new { PageNavigation = pageNavigation, FileNavigation = fileNavigation });
            if (pageFileId == null)
            {
                return false;
            }

            await PagesFactory.ExecuteAsync("SetPageFileCaption.sql",
                new { PageFileId = pageFileId, Caption = string.IsNullOrWhiteSpace(caption) ? null : caption.Trim() });

            //This page and any that show its images are cached with the old caption.
            MemCache.ClearCategory(MemCache.Category.Page);

            return true;
        }

        public async Task<List<TwPageAttachmentSummary>> GetAllPageAttachmentsPaged(int pageNumber,
            string? orderBy = null, string? orderByDirection = null, string? searchString = null, int status = 0)
        {
            var paginationSize = await _configurationRepository.Get<int>(TwConfigGroup.Customization, "Pagination Size");

            var param = new
            {
                PageNumber = pageNumber,
                PageSize = paginationSize,
                Search = searchString?.Trim() ?? string.Empty,
                Status = status
            };

            var query = RepositoryHelpers.TransposeOrderby("GetAllPageAttachmentsPaged.sql", orderBy, orderByDirection);
            return await PagesFactory.QueryAsync<TwPageAttachmentSummary>(query, param);
        }

        public async Task<TwPageAttachmentTotals> GetPageAttachmentTotals()
            => await PagesFactory.QuerySingleAsync<TwPageAttachmentTotals>("GetPageAttachmentTotals.sql");

        public async Task DeletePageAttachmentRevision(int pageFileId, int revision)
        {
            var param = new
            {
                PageFileId = pageFileId,
                Revision = revision
            };
            await PagesFactory.ExecuteAsync("DeletePageAttachmentRevision.sql", param);
            await DeleteUnreferencedAttachmentContent([new TwPageFileRevisionKey { PageFileId = pageFileId, Revision = revision }]);
        }

        public async Task<List<TwOrphanedPageAttachment>> GetOrphanedPageAttachmentsPaged(
            int pageNumber, string? orderBy = null, string? orderByDirection = null)
        {
            var paginationSize = await _configurationRepository.Get<int>(TwConfigGroup.Customization, "Pagination Size");

            var param = new
            {
                PageNumber = pageNumber,
                PageSize = paginationSize
            };

            var query = RepositoryHelpers.TransposeOrderby("GetOrphanedPageAttachments.sql", orderBy, orderByDirection);
            return await PagesFactory.QueryAsync<TwOrphanedPageAttachment>(query, param);
        }

        public async Task PurgeOrphanedPageAttachments()
        {
            var purgedContent = await PagesFactory.QueryAsync<TwPageFileRevisionKey>("GetOrphanedPageFileRevisionKeys.sql");
            await PagesFactory.ExecuteAsync("PurgeOrphanedPageAttachments.sql");
            await DeleteUnreferencedAttachmentContent(purgedContent);
        }

        public async Task PurgeOrphanedPageAttachment(int pageFileId, int revision)
        {
            var param = new
            {
                PageFileId = pageFileId,
                Revision = revision
            };
            await PagesFactory.ExecuteAsync("PurgeOrphanedPageAttachment.sql", param);
            await DeleteUnreferencedAttachmentContent([new TwPageFileRevisionKey { PageFileId = pageFileId, Revision = revision }]);
        }

        public async Task<List<TwPageFileAttachmentInfo>> GetPageFilesInfoByPageNavigationAndPageRevisionPaged(string pageNavigation, int pageNumber, int? pageSize = null, int? pageRevision = null)
        {
            pageSize ??= await _configurationRepository.Get<int>(TwConfigGroup.Customization, "Pagination Size");

            var param = new
            {
                PageNumber = pageNumber,
                PageSize = pageSize,
                PageNavigation = pageNavigation,
                PageRevision = pageRevision
            };
            return await PagesFactory.QueryAsync<TwPageFileAttachmentInfo>("GetPageFilesInfoByPageNavigationAndPageRevisionPaged.sql", param);
        }

        public async Task<TwPageFileAttachmentInfo?> GetPageFileAttachmentInfoByPageNavigationPageRevisionAndFileNavigation(string pageNavigation, string fileNavigation, int? pageRevision = null)
        {
            var param = new
            {
                PageNavigation = pageNavigation,
                FileNavigation = fileNavigation,
                PageRevision = pageRevision
            };

            return await PagesFactory.QuerySingleOrDefaultAsync<TwPageFileAttachmentInfo>("GetPageFileAttachmentInfoByPageNavigationPageRevisionAndFileNavigation.sql", param);
        }

        public async Task<TwPageFileAttachment?> GetPageFileAttachmentByPageNavigationFileRevisionAndFileNavigation(string pageNavigation, string fileNavigation, int? fileRevision = null, bool loadContent = true)
        {
            var param = new
            {
                PageNavigation = pageNavigation,
                FileNavigation = fileNavigation,
                FileRevision = fileRevision
            };

            var attachment = await PagesFactory.QuerySingleOrDefaultAsync<TwPageFileAttachment>("GetPageFileAttachmentByPageNavigationFileRevisionAndFileNavigation.sql", param);
            return loadContent ? await LoadAttachmentContent(attachment) : attachment;
        }

        public async Task<TwPageFileAttachment?> GetPageFileAttachmentByPageNavigationPageRevisionAndFileNavigation(string pageNavigation, string fileNavigation, int? pageRevision = null, bool loadContent = true)
        {
            //Cached separately with and without content, so the details of a large file can be cached without its content.
            var cacheKey = MemCacheKeyFunction.Build(MemCache.Category.Page, [pageNavigation, fileNavigation, pageRevision, loadContent]);

            return await MemCache.AddOrGetAsync(cacheKey, async () =>
            {
                var param = new
                {
                    PageNavigation = pageNavigation,
                    FileNavigation = fileNavigation,
                    PageRevision = pageRevision
                };

                var attachment = await PagesFactory.QuerySingleOrDefaultAsync<TwPageFileAttachment>(
                    "GetPageFileAttachmentByPageNavigationPageRevisionAndFileNavigation.sql", param);
                return loadContent ? await LoadAttachmentContent(attachment) : attachment;
            });
        }

        /// <summary>
        /// Fills in the content of an attachment from the attachment storage. Attachments uploaded before the
        /// storage existed are not there yet, they keep the content that was read from the database.
        /// </summary>
        private async Task<TwPageFileAttachment?> LoadAttachmentContent(TwPageFileAttachment? attachment)
        {
            if (attachment != null)
            {
                var content = await _attachmentStorage.ReadAllBytesAsync(attachment.Id, attachment.Revision);
                if (content != null)
                {
                    attachment.Data = content;
                }
            }
            return attachment;
        }

        public async Task<(int Moved, int Failed, int Remaining)> MoveAttachmentContentToStorage(CancellationToken cancellationToken = default)
        {
            int moved = 0, failed = 0, remaining = 0;

            foreach (var (databaseName, factory) in new[] { ("Pages", PagesFactory), ("DeletedPages", DeletedPagesFactory) })
            {
                var keys = await factory.QueryAsync<TwPageFileRevisionKey>("GetPageFileRevisionKeysWithDatabaseContent.sql");

                for (int i = 0; i < keys.Count; i++)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        remaining += keys.Count - i;
                        break;
                    }

                    var key = keys[i];
                    var param = new { key.PageFileId, key.Revision };

                    try
                    {
                        //Read one revision at a time, so only one file's content is in memory.
                        var content = await factory.ExecuteScalarAsync<byte[]>("GetPageFileRevisionDatabaseContent.sql", param);
                        if (content == null || content.Length == 0)
                        {
                            continue; //Deleted or already moved since the list was read.
                        }

                        await _attachmentStorage.WriteAsync(key.PageFileId, key.Revision, key.Name ?? string.Empty, content);

                        var written = await _attachmentStorage.ReadAllBytesAsync(key.PageFileId, key.Revision);
                        if (written == null || !written.AsSpan().SequenceEqual(content))
                        {
                            //Remove the bad copy so reads keep using the database content.
                            _attachmentStorage.Delete(key.PageFileId, key.Revision);
                            failed++;
                            await _loggingRepository.WriteException(
                                $"Attachment migration: the file written for page file {key.PageFileId}, revision {key.Revision} ({databaseName} database) did not match the database content. It was left in the database.");
                            continue;
                        }

                        await factory.ExecuteAsync("ClearPageFileRevisionDatabaseContent.sql", param);
                        moved++;

                        //If the row was purged while it was being copied, its file is not needed.
                        await DeleteUnreferencedAttachmentContent([key]);
                    }
                    catch (Exception ex)
                    {
                        failed++;
                        await _loggingRepository.WriteException(
                            $"Attachment migration: failed to move page file {key.PageFileId}, revision {key.Revision} ({databaseName} database). It was left in the database.",
                            ex.GetBaseException().Message, ex.StackTrace);
                    }
                }
            }

            return (moved, failed, remaining);
        }

        /// <summary>
        /// Deletes the stored content of page file revisions that are no longer in either the pages database or the
        ///  deleted pages database. Called after rows were deleted, with the keys of the rows that may have been removed.
        /// A failure here never fails the operation that deleted the rows: a file left behind is harmless.
        /// </summary>
        private async Task DeleteUnreferencedAttachmentContent(IEnumerable<TwPageFileRevisionKey> candidates)
        {
            foreach (var key in candidates.DistinctBy(o => (o.PageFileId, o.Revision)))
            {
                try
                {
                    var param = new { key.PageFileId, key.Revision };

                    if (await PagesFactory.ExecuteScalarAsync<int>("DoesPageFileRevisionExist.sql", param) == 0
                        && await DeletedPagesFactory.ExecuteScalarAsync<int>("DoesPageFileRevisionExist.sql", param) == 0)
                    {
                        _attachmentStorage.Delete(key.PageFileId, key.Revision);
                    }
                }
                catch (Exception ex)
                {
                    await _loggingRepository.WriteException($"Failed to delete the attachment content for page file {key.PageFileId}, revision {key.Revision}.",
                        ex.GetBaseException().Message, ex.StackTrace);
                }
            }
        }

        public async Task<List<TwPageFileAttachmentInfo>> GetPageFileAttachmentRevisionsByPageAndFileNavigationPaged(string pageNavigation, string fileNavigation, int pageNumber)
        {
            var paginationSize = await _configurationRepository.Get<int>(TwConfigGroup.Customization, "Pagination Size");

            var param = new
            {
                PageNavigation = pageNavigation,
                FileNavigation = fileNavigation,
                PageNumber = pageNumber,
                PageSize = paginationSize
            };

            return await PagesFactory.EphemeralAsync(async o =>
            {
                using var users_db = o.Attach("users.db", "users_db");

                var result = await o.QueryAsync<TwPageFileAttachmentInfo>(
                    "GetPageFileAttachmentRevisionsByPageAndFileNavigationPaged.sql", param);

                return result;
            });
        }

        public async Task<List<TwPageFileAttachmentInfo>> GetPageFilesInfoByPageId(int pageId)
        {
            var param = new
            {
                PageId = pageId
            };

            return await PagesFactory.QueryAsync<TwPageFileAttachmentInfo>("GetPageFilesInfoByPageId.sql", param);
        }

        public async Task<TwPageFileRevisionAttachmentInfo?> GetPageFileInfoByFileNavigation(SqliteManagedInstance connection, int pageId, string fileNavigation)
        {
            var param = new
            {
                PageId = pageId,
                Navigation = fileNavigation,
            };

            return await connection.QuerySingleOrDefaultAsync<TwPageFileRevisionAttachmentInfo>("GetPageFileInfoByFileNavigation.sql", param);
        }

        public async Task<TwPageFileRevisionAttachmentInfo?> GetPageCurrentRevisionAttachmentByFileNavigation(SqliteManagedInstance connection, int pageId, string fileNavigation)
        {
            var param = new
            {
                PageId = pageId,
                Navigation = fileNavigation,
            };

            return await connection.QuerySingleOrDefaultAsync<TwPageFileRevisionAttachmentInfo>("GetPageCurrentRevisionAttachmentByFileNavigation.sql", param);
        }

        public async Task UpsertPageFile(TwPageFileAttachment item, Guid userId)
            => await UpsertPageFile(item, SecurityUtility.Crc32(item.Data),
                async (pageFileId, revision) => await _attachmentStorage.WriteAsync(pageFileId, revision, item.Name, item.Data), userId);

        public async Task<bool> UpsertPageFileFromIncoming(TwPageFileAttachment item, string incomingPath, int dataHash, Guid userId)
            => await UpsertPageFile(item, dataHash,
                (pageFileId, revision) => { _attachmentStorage.Import(pageFileId, revision, item.Name, incomingPath); return Task.CompletedTask; }, userId);

        /// <summary>
        /// Attaches a file to the current revision of a page. A new file revision is only created when the content
        ///  differs (by hash) from the revision that is currently attached.
        /// </summary>
        /// <param name="storeContent">Puts the content into the attachment storage as the given page file id and revision.
        /// Only called when a new revision is created, before its row is inserted.</param>
        /// <returns>True if a new file revision was created, false if the content was unchanged.</returns>
        private async Task<bool> UpsertPageFile(TwPageFileAttachment item, int newDataHash, Func<int, int, Task> storeContent, Guid userId)
        {
            bool hasFileChanged = false;

            //The content written to the attachment storage, so it can be removed if the database changes are rolled back.
            TwPageFileRevisionKey? writtenContent = null;

            await PagesFactory.EphemeralAsync(async o =>
            {
                var transaction = o.BeginTransaction();

                try
                {
                    var pageFileInfo = await GetPageFileInfoByFileNavigation(o, item.PageId, item.FileNavigation);
                    if (pageFileInfo == null)
                    {
                        //If the page file does not exist, then insert it.

                        var InsertPageFileParam = new
                        {
                            PageId = item.PageId,
                            Name = item.Name,
                            FileNavigation = item.FileNavigation,
                            ContentType = item.ContentType,
                            Size = item.Size,
                            CreatedDate = item.CreatedDate
                        };

                        o.Execute("InsertPageFile.sql", InsertPageFileParam);

                        //Get the id of the newly inserted page file.
                        pageFileInfo = await GetPageFileInfoByFileNavigation(o, item.PageId, item.FileNavigation)
                                        ?? throw new Exception("Failed find newly inserted page attachment.");

                        hasFileChanged = true;
                    }


                    int currentFileRevision = 0;

                    var currentlyAttachedFile = await GetPageCurrentRevisionAttachmentByFileNavigation(o, item.PageId, item.FileNavigation);
                    if (currentlyAttachedFile != null)
                    {
                        //The PageFile exists and a revision of it is attached to this page revision.
                        //Keep track of the file revision, and determine if the file has changed (via the file hash).

                        currentFileRevision = currentlyAttachedFile.Revision;
                        hasFileChanged = currentlyAttachedFile.DataHash != newDataHash;
                    }
                    else
                    {
                        //The file either does not exist or is not attached to the current page revision.
                        hasFileChanged = true;

                        //We determined earlier that the PageFile does exist, so keep track of the file revision.
                        currentFileRevision = pageFileInfo.Revision;
                    }

                    if (hasFileChanged)
                    {
                        currentFileRevision++;

                        //Get the current page revision so that we can associate the page file attachment with the current page revision.
                        int currentPageRevision = await GetCurrentPageRevision(o, item.PageId);

                        var updatePageFileRevisionParam = new
                        {
                            PageFileId = pageFileInfo.PageFileId,
                            FileRevision = currentFileRevision
                        };

                        //The file has changed (or is newly inserted), bump the file revision.
                        await o.ExecuteAsync("UpdatePageFileRevision.sql", updatePageFileRevisionParam);

                        //Writing over the content of a revision that already exists would replace a file that is in use, so stop
                        //  here. Before attachments were stored on disk, the insert below would have failed for the same reason.
                        if (await o.ExecuteScalarAsync<int>("DoesPageFileRevisionExist.sql",
                            new { PageFileId = pageFileInfo.PageFileId, Revision = currentFileRevision }) != 0)
                        {
                            throw new Exception($"Revision {currentFileRevision} of page file {pageFileInfo.PageFileId} already exists.");
                        }

                        //The content goes to the attachment storage before its row is inserted, so a row never points at missing content.
                        await storeContent(pageFileInfo.PageFileId, currentFileRevision);
                        writtenContent = new TwPageFileRevisionKey { PageFileId = pageFileInfo.PageFileId, Revision = currentFileRevision };

                        var insertPageFileRevisionParam = new
                        {
                            PageFileId = pageFileInfo.PageFileId,
                            ContentType = item.ContentType,
                            Size = item.Size,
                            CreatedDate = item.CreatedDate,
                            CreatedByUserId = userId,
                            Data = Array.Empty<byte>(), //The content is in the attachment storage, the column is only used by older attachments.
                            FileRevision = currentFileRevision,
                            DataHash = newDataHash,
                        };

                        await o.ExecuteAsync("InsertPageFileRevision.sql", insertPageFileRevisionParam);

                        var associatePageFileAttachmentWithPageRevisionParam = new
                        {
                            PageId = item.PageId,
                            PageFileId = pageFileInfo.PageFileId,
                            PageRevision = currentPageRevision,
                            FileRevision = currentFileRevision,
                            PreviousFileRevision = currentlyAttachedFile?.Revision //This is so we can disassociate the previous file revision.
                        };

                        //Associate the latest version of the file with the latest version of the page.
                        await o.ExecuteAsync("AssociatePageFileAttachmentWithPageRevision.sql", associatePageFileAttachmentWithPageRevisionParam);
                    }

                    transaction.Commit();
                }
                catch
                {
                    transaction.Rollback();

                    if (writtenContent != null)
                    {
                        _attachmentStorage.Delete(writtenContent.PageFileId, writtenContent.Revision);
                    }
                    throw;
                }
            });

            return hasFileChanged;
        }

        #endregion

        #region Current page editors.

        public async Task UpsertCurrentPageEditor(int pageId, Guid userId, string accountName)
            => await PagesFactory.ExecuteAsync("UpsertCurrentPageEditor.sql", new
            {
                PageId = pageId,
                UserId = userId.ToString(),
                AccountName = accountName,
                UTCDate = DateTime.UtcNow.ToString("o"),
                DeleteThresholdDate = DateTime.UtcNow.AddDays(-1).ToString("o")
            });

        public async Task DeleteCurrentPageEditor(int pageId, Guid userId)
            => await PagesFactory.ExecuteAsync("DeleteCurrentPageEditor.sql", new
            {
                PageId = pageId,
                UserId = userId.ToString()
            });

        public async Task<List<string>> GetCurrentPageEditors(int pageId, int windowMinutes = 5)
            => await PagesFactory.QueryAsync<string>("GetCurrentPageEditors.sql", new
            {
                PageId = pageId,
                ThresholdDate = DateTime.UtcNow.AddMinutes(-windowMinutes).ToString("o")
            });

        #endregion
    }
}
