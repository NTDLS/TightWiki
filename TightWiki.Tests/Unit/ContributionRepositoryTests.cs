using TightWiki.Library.Dummy;
using TightWiki.Plugin;
using TightWiki.Plugin.Models;
using TightWiki.Repository.Models;

namespace TightWiki.Tests.Unit
{
    [Collection("Markup Tests")]
    public class ContributionRepositoryTests(TwEngineFixture fixture)
        : IClassFixture<TwEngineFixture>
    {
        private async Task<Guid> CreateUser()
        {
            var userId = Guid.NewGuid();
            await fixture.Artifacts.DatabaseManager.UsersRepository.CreateProfile(userId, $"Contributor {userId:N}");
            return userId;
        }

        private async Task<TwPage> SavePage(Guid userId, string name, int existingPageId = 0, string bodySuffix = "")
        {
            var page = new TwPage()
            {
                Id = existingPageId,
                Name = name,
                Navigation = TwNamespaceNavigation.CleanAndValidate(name),
                Body = "The body of " + name + bodySuffix,
                CreatedByUserId = userId,
                ModifiedByUserId = userId,
                CreatedDate = DateTime.UtcNow,
                ModifiedDate = DateTime.UtcNow
            };
            page.Id = await fixture.Artifacts.DatabaseManager.PageRepository.UpsertPage(fixture.Artifacts.Engine, new TwVerbatimLocalizationText(), page);
            return page;
        }

        [Fact]
        public async Task UserWithoutEditsHasZeroCounts()
        {
            var userId = await CreateUser();

            var summary = await fixture.Artifacts.DatabaseManager.ContributionRepository.GetContributionSummaryByUserId(userId);

            Assert.NotNull(summary);
            Assert.Equal(0, summary.TotalRevisions);
            Assert.Equal(0, summary.PagesCreated);
            Assert.Null(summary.LastEditDate);
        }

        [Fact]
        public async Task UserWithoutProfileHasNoSummary()
        {
            var summary = await fixture.Artifacts.DatabaseManager.ContributionRepository.GetContributionSummaryByUserId(Guid.NewGuid());

            Assert.Null(summary);
        }

        [Fact]
        public async Task CreatingAndEditingAPageIsCounted()
        {
            var userId = await CreateUser();
            var name = $"Contribution {Guid.NewGuid():N}";

            var page = await SavePage(userId, name);
            await SavePage(userId, name, page.Id, " (edited)");

            var summary = await fixture.Artifacts.DatabaseManager.ContributionRepository.GetContributionSummaryByUserId(userId);

            Assert.NotNull(summary);
            Assert.Equal(2, summary.TotalRevisions);
            Assert.Equal(1, summary.PagesCreated);
            Assert.NotNull(summary.LastEditDate);
            Assert.True(Math.Abs((DateTime.UtcNow - summary.LastEditDate.Value).TotalMinutes) < 5);
        }

        [Fact]
        public async Task DeletedPageIsNotCounted()
        {
            var userId = await CreateUser();

            await SavePage(userId, $"Contribution kept {Guid.NewGuid():N}");
            var deletedPage = await SavePage(userId, $"Contribution deleted {Guid.NewGuid():N}");
            await fixture.Artifacts.DatabaseManager.PageRepository.MovePageToDeletedById(deletedPage.Id, userId);

            var summary = await fixture.Artifacts.DatabaseManager.ContributionRepository.GetContributionSummaryByUserId(userId);

            Assert.NotNull(summary);
            Assert.Equal(1, summary.TotalRevisions);
            Assert.Equal(1, summary.PagesCreated);
        }

        [Fact]
        public async Task UserWithoutEditsHasNoChartData()
        {
            var userId = await CreateUser();
            var repository = fixture.Artifacts.DatabaseManager.ContributionRepository;

            Assert.Empty(await repository.GetEditsPerDayByUserId(userId));
            Assert.Empty(await repository.GetMostEditedPagesByUserId(userId));
            Assert.Null(await repository.GetViewsOfCreatedPagesByUserId(userId));
        }

        [Fact]
        public async Task EditsAreCountedPerDay()
        {
            var userId = await CreateUser();
            var repository = fixture.Artifacts.DatabaseManager.ContributionRepository;
            var name = $"Contribution {Guid.NewGuid():N}";

            var page = await SavePage(userId, name);
            await SavePage(userId, name, page.Id, " (edited)");
            await SavePage(userId, name, page.Id, " (edited again)");
            var deletedPage = await SavePage(userId, $"Contribution deleted {Guid.NewGuid():N}");
            await fixture.Artifacts.DatabaseManager.PageRepository.MovePageToDeletedById(deletedPage.Id, userId);

            //Move the first revision of the user to an old date.
            await fixture.Artifacts.DatabaseManager.PageRepository.PagesFactory.ExecuteAsync(
                "UPDATE PageRevision SET ModifiedDate = @OldDate WHERE rowid = (SELECT MIN(rowid) FROM PageRevision WHERE ModifiedByUserId = @UserId)",
                new { OldDate = new DateTime(2025, 3, 15, 23, 59, 0), UserId = userId });

            var days = await repository.GetEditsPerDayByUserId(userId);
            Assert.Equal(2, days.Count);
            Assert.Equal(new DateTime(2025, 3, 15), days[0].Date);
            Assert.Equal(1, days[0].Count);
            Assert.Equal(DateTime.UtcNow.Date, days[1].Date);
            Assert.Equal(2, days[1].Count);

        }

        [Fact]
        public async Task MostEditedPagesAreOrderedAndLimited()
        {
            var userId = await CreateUser();
            var repository = fixture.Artifacts.DatabaseManager.ContributionRepository;
            var mostEditedName = $"Contribution most {Guid.NewGuid():N}";

            var mostEdited = await SavePage(userId, mostEditedName);
            await SavePage(userId, mostEditedName, mostEdited.Id, " (edited)");
            await SavePage(userId, mostEditedName, mostEdited.Id, " (edited again)");
            for (int i = 0; i < 5; i++)
            {
                await SavePage(userId, $"Contribution other {i} {Guid.NewGuid():N}");
            }
            var deletedPage = await SavePage(userId, $"Contribution deleted {Guid.NewGuid():N}");
            await fixture.Artifacts.DatabaseManager.PageRepository.MovePageToDeletedById(deletedPage.Id, userId);

            var pages = await repository.GetMostEditedPagesByUserId(userId);

            Assert.Equal(5, pages.Count);
            Assert.Equal(mostEditedName, pages[0].Name);
            Assert.Equal(TwNamespaceNavigation.CleanAndValidate(mostEditedName), pages[0].Navigation);
            Assert.Equal(3, pages[0].Revisions);
            Assert.DoesNotContain(pages, o => o.Name == deletedPage.Name);
            Assert.Single(await repository.GetMostEditedPagesByUserId(userId, 1));
        }

        [Fact]
        public async Task ViewsOfCreatedPagesAreSummed()
        {
            var author = await CreateUser();
            var editor = await CreateUser();
            var repository = fixture.Artifacts.DatabaseManager.ContributionRepository;
            var statistics = fixture.Artifacts.DatabaseManager.StatisticsRepository;

            var first = await SavePage(author, $"Contribution views {Guid.NewGuid():N}");
            var second = await SavePage(author, $"Contribution views {Guid.NewGuid():N}");
            var deletedPage = await SavePage(author, $"Contribution deleted {Guid.NewGuid():N}");
            await statistics.IncrementPageViewCount(deletedPage.Id);
            await fixture.Artifacts.DatabaseManager.PageRepository.MovePageToDeletedById(deletedPage.Id, author);
            await SavePage(editor, first.Name, first.Id, " (edited by editor)");

            //Saving a page may already create its statistics, so only the difference is checked.
            var viewsBefore = await repository.GetViewsOfCreatedPagesByUserId(author) ?? 0;
            await statistics.IncrementPageViewCount(first.Id);
            await statistics.IncrementPageViewCount(first.Id);
            await statistics.IncrementPageViewCount(second.Id);

            Assert.Equal(viewsBefore + 3, await repository.GetViewsOfCreatedPagesByUserId(author));
            Assert.Null(await repository.GetViewsOfCreatedPagesByUserId(editor));
        }

        [Fact]
        public async Task UserWithoutContributionsHasNoNamespaces()
        {
            var userId = await CreateUser();

            var namespaces = await fixture.Artifacts.DatabaseManager.ContributionRepository.GetContributionsByNamespaceByUserId(userId);

            Assert.Empty(namespaces);
        }

        [Fact]
        public async Task ContributionsAreGroupedByNamespace()
        {
            var author = await CreateUser();
            var editor = await CreateUser();
            var namespaceName = $"Ns{Guid.NewGuid():N}";
            var repository = fixture.Artifacts.DatabaseManager.ContributionRepository;

            var namespacedPage = await SavePage(author, $"{namespaceName}::One");
            await SavePage(author, $"{namespaceName}::One", namespacedPage.Id, " (edited)");
            await SavePage(author, $"Plain {Guid.NewGuid():N}");
            var deletedPage = await SavePage(author, $"{namespaceName}::Gone");
            await fixture.Artifacts.DatabaseManager.PageRepository.MovePageToDeletedById(deletedPage.Id, author);
            await SavePage(editor, $"{namespaceName}::One", namespacedPage.Id, " (edited by editor)");

            var authorSummary = await repository.GetContributionSummaryByUserId(author);
            var authorNamespaces = await repository.GetContributionsByNamespaceByUserId(author);
            var editorNamespaces = await repository.GetContributionsByNamespaceByUserId(editor);

            Assert.NotNull(authorSummary);
            Assert.Equal(authorSummary.PagesCreated, authorNamespaces.Sum(o => o.PagesCreated));

            Assert.Equal(2, authorNamespaces.Count);
            var withNamespace = authorNamespaces.Single(o => o.Namespace == namespaceName);
            Assert.Equal(1, withNamespace.PagesCreated);
            Assert.Equal(1, withNamespace.PagesContributedTo);
            var withoutNamespace = authorNamespaces.Single(o => o.Namespace == string.Empty);
            Assert.Equal(1, withoutNamespace.PagesCreated);
            Assert.Equal(1, withoutNamespace.PagesContributedTo);

            var edited = Assert.Single(editorNamespaces);
            Assert.Equal(namespaceName, edited.Namespace);
            Assert.Equal(0, edited.PagesCreated);
            Assert.Equal(1, edited.PagesContributedTo);
        }

        private async Task<List<TwContributionLeaderboardEntry>> GetWholeLeaderboard(string? orderBy = null, string? orderByDirection = null)
        {
            return await fixture.Artifacts.DatabaseManager.ContributionRepository.GetContributionLeaderboardPaged(1, orderBy, orderByDirection, 100000);
        }

        [Fact]
        public async Task LeaderboardCountsContributionsAndSkipsUsersWithoutAny()
        {
            var author = await CreateUser();
            var editor = await CreateUser();
            var idleUser = await CreateUser();

            var page = await SavePage(author, $"Board {Guid.NewGuid():N}");
            var oldPage = await SavePage(author, $"Board {Guid.NewGuid():N}");
            await fixture.Artifacts.DatabaseManager.PageRepository.PagesFactory.ExecuteAsync(
                "UPDATE PageRevision SET ModifiedDate = @ModifiedDate WHERE PageId = @PageId",
                new { ModifiedDate = DateTime.UtcNow.AddDays(-60), PageId = oldPage.Id });
            await SavePage(editor, page.Navigation, page.Id, " (edited by editor)");
            var deletedPage = await SavePage(author, $"Board deleted {Guid.NewGuid():N}");
            await fixture.Artifacts.DatabaseManager.PageRepository.MovePageToDeletedById(deletedPage.Id, author);

            var entries = await GetWholeLeaderboard();

            var authorEntry = entries.Single(o => o.UserId == author);
            Assert.Equal(2, authorEntry.TotalRevisions);
            Assert.Equal(2, authorEntry.PagesCreated);
            Assert.Equal(1, authorEntry.RecentEdits);

            var editorEntry = entries.Single(o => o.UserId == editor);
            Assert.Equal(1, editorEntry.TotalRevisions);
            Assert.Equal(0, editorEntry.PagesCreated);
            Assert.Equal(1, editorEntry.RecentEdits);

            Assert.DoesNotContain(entries, o => o.UserId == idleUser);
        }

        [Fact]
        public async Task LeaderboardCanBeOrderedByEachColumnInBothDirections()
        {
            var manyRevisions = await CreateUser();
            var fewRevisions = await CreateUser();

            var page = await SavePage(manyRevisions, $"Board {Guid.NewGuid():N}");
            await SavePage(manyRevisions, page.Navigation, page.Id, " (edited)");
            await SavePage(manyRevisions, page.Navigation, page.Id, " (edited again)");
            await SavePage(fewRevisions, $"Board {Guid.NewGuid():N}");

            foreach (var column in new[] { "TotalRevisions", "PagesCreated", "RecentEdits" })
            {
                foreach (var direction in new[] { "asc", "desc" })
                {
                    var entries = await GetWholeLeaderboard(column, direction);
                    var values = new List<int>();
                    foreach (var entry in entries)
                    {
                        if (column == "TotalRevisions")
                        {
                            values.Add(entry.TotalRevisions);
                        }
                        else if (column == "PagesCreated")
                        {
                            values.Add(entry.PagesCreated);
                        }
                        else
                        {
                            values.Add(entry.RecentEdits);
                        }
                    }

                    var expected = direction == "asc" ? values.OrderBy(o => o).ToList() : values.OrderByDescending(o => o).ToList();
                    Assert.Equal(expected, values);
                }
            }

            var byRevisions = await GetWholeLeaderboard("TotalRevisions", "desc");
            Assert.True(byRevisions.FindIndex(o => o.UserId == manyRevisions) < byRevisions.FindIndex(o => o.UserId == fewRevisions));
        }

        [Fact]
        public async Task LeaderboardIsPaged()
        {
            var repository = fixture.Artifacts.DatabaseManager.ContributionRepository;
            for (int i = 0; i < 3; i++)
            {
                var userId = await CreateUser();
                await SavePage(userId, $"Board {Guid.NewGuid():N}");
            }

            var all = await GetWholeLeaderboard();
            Assert.True(all.Count >= 3);
            var pageSize = 2;
            var expectedPageCount = (all.Count + pageSize - 1) / pageSize;

            var secondPage = await repository.GetContributionLeaderboardPaged(2, null, null, pageSize);

            Assert.Equal(all.Skip(pageSize).Take(pageSize).Select(o => o.UserId), secondPage.Select(o => o.UserId));
            Assert.All(secondPage, o => Assert.Equal(expectedPageCount, o.PaginationPageCount));
            Assert.All(secondPage, o => Assert.Equal(pageSize, o.PaginationPageSize));
        }
    }
}
