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

        [Fact]
        public async Task WikiTrendsCountNewActivityAndSkipDeletedPages()
        {
            var repository = fixture.Artifacts.DatabaseManager.ContributionRepository;
            var before = await repository.GetWikiTrends();

            var first = await CreateUser();
            var second = await CreateUser();
            var page = await SavePage(first, $"Trend {Guid.NewGuid():N}");
            await SavePage(first, page.Navigation, page.Id, " (edited)");
            await SavePage(second, page.Navigation, page.Id, " (edited by second)");
            var deletedPage = await SavePage(first, $"Trend deleted {Guid.NewGuid():N}");
            await fixture.Artifacts.DatabaseManager.PageRepository.MovePageToDeletedById(deletedPage.Id, first);

            var after = await repository.GetWikiTrends();

            //Summary: 3 revisions, 1 page, 2 new profiles and 2 contributors (the first one edited twice).
            Assert.Equal(before.TotalEdits + 3, after.TotalEdits);
            Assert.Equal(before.TotalPages + 1, after.TotalPages);
            Assert.Equal(before.RegisteredUsers + 2, after.RegisteredUsers);
            Assert.Equal(before.ActiveContributors + 2, after.ActiveContributors);

            //Monthly trends: 24 months, the last one is the current month. Contributors are distinct users, not edits.
            Assert.Equal(24, after.MonthlyEdits.Count);
            Assert.Equal(new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1), after.MonthlyEdits[23].Date);
            Assert.Equal(before.MonthlyEdits[23].Count + 3, after.MonthlyEdits[23].Count);
            Assert.Equal(before.MonthlyPages[23].Count + 1, after.MonthlyPages[23].Count);
            Assert.Equal(before.MonthlyRegistrations[23].Count + 2, after.MonthlyRegistrations[23].Count);
            Assert.Equal(before.MonthlyContributors[23].Count + 2, after.MonthlyContributors[23].Count);

            //Daily edits: one entry per day of the last 12 months, ending today.
            Assert.Equal(DateTime.UtcNow.Date, after.DailyEdits.Last().Date);
            Assert.Equal(DateTime.UtcNow.Date.AddYears(-1).AddDays(1), after.DailyEdits[0].Date);
            Assert.Equal(before.DailyEdits.Last().Count + 3, after.DailyEdits.Last().Count);
        }

        [Fact]
        public async Task WikiTrendsSkipEditsOfUsersWithoutProfile()
        {
            var repository = fixture.Artifacts.DatabaseManager.ContributionRepository;
            var namespaceName = $"Ns{Guid.NewGuid():N}";
            var before = await repository.GetWikiTrends(100000);

            //The user has no profile, so the page counts but its edits do not.
            await SavePage(Guid.NewGuid(), $"{namespaceName}::Orphan");

            var after = await repository.GetWikiTrends(100000);

            Assert.Equal(before.TotalEdits, after.TotalEdits);
            Assert.Equal(before.ActiveContributors, after.ActiveContributors);
            Assert.Equal(before.TotalPages + 1, after.TotalPages);
            Assert.Equal(before.MonthlyEdits.Last().Count, after.MonthlyEdits.Last().Count);
            Assert.Equal(before.MonthlyContributors.Last().Count, after.MonthlyContributors.Last().Count);
            Assert.Equal(before.DailyEdits.Last().Count, after.DailyEdits.Last().Count);
            Assert.DoesNotContain(after.TopNamespaces, o => o.Namespace == namespaceName);
        }

        [Fact]
        public async Task WikiTrendsPlaceOldEditsInTheirMonthAndDay()
        {
            var repository = fixture.Artifacts.DatabaseManager.ContributionRepository;
            var userId = await CreateUser();
            var oldDate = DateTime.UtcNow.Date.AddMonths(-5).AddHours(12);
            var before = await repository.GetWikiTrends();

            var page = await SavePage(userId, $"Trend old {Guid.NewGuid():N}");
            await fixture.Artifacts.DatabaseManager.PageRepository.PagesFactory.ExecuteAsync(
                "UPDATE PageRevision SET ModifiedDate = @OldDate WHERE PageId = @PageId",
                new { OldDate = oldDate, PageId = page.Id });

            var after = await repository.GetWikiTrends();

            var month = new DateTime(oldDate.Year, oldDate.Month, 1);
            Assert.Equal(before.MonthlyEdits.Single(o => o.Date == month).Count + 1, after.MonthlyEdits.Single(o => o.Date == month).Count);
            Assert.Equal(before.MonthlyContributors.Single(o => o.Date == month).Count + 1, after.MonthlyContributors.Single(o => o.Date == month).Count);
            Assert.Equal(before.DailyEdits.Single(o => o.Date == oldDate.Date).Count + 1, after.DailyEdits.Single(o => o.Date == oldDate.Date).Count);
        }

        [Fact]
        public async Task WikiTrendsListMostEditedNamespaces()
        {
            var userId = await CreateUser();
            var namespaceName = $"Ns{Guid.NewGuid():N}";
            var repository = fixture.Artifacts.DatabaseManager.ContributionRepository;

            var page = await SavePage(userId, $"{namespaceName}::One");
            await SavePage(userId, $"{namespaceName}::One", page.Id, " (edited)");
            await SavePage(userId, $"{namespaceName}::Two");
            var deletedPage = await SavePage(userId, $"{namespaceName}::Gone");
            await fixture.Artifacts.DatabaseManager.PageRepository.MovePageToDeletedById(deletedPage.Id, userId);

            var namespaces = (await repository.GetWikiTrends(100000)).TopNamespaces;

            Assert.Equal(3, namespaces.Single(o => o.Namespace == namespaceName).Edits);
            Assert.Equal(namespaces.OrderByDescending(o => o.Edits).Select(o => o.Edits), namespaces.Select(o => o.Edits));
            Assert.Single((await repository.GetWikiTrends(1)).TopNamespaces);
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

        private static TwContributionReportFilter ReportFilter(IEnumerable<Guid>? userIds = null, IEnumerable<int>? roleIds = null, string? ns = null)
        {
            return new TwContributionReportFilter()
            {
                UserIds = (userIds ?? new List<Guid>()).ToList(),
                RoleIds = (roleIds ?? new List<int>()).ToList(),
                From = DateTime.UtcNow.Date.AddDays(-30),
                To = DateTime.UtcNow.Date,
                Namespace = ns
            };
        }

        private async Task<int> CreateRole(params Guid[] memberIds)
        {
            var name = $"Role {Guid.NewGuid():N}";
            await fixture.Artifacts.DatabaseManager.UsersRepository.InsertRole(name, null);
            var role = await fixture.Artifacts.DatabaseManager.UsersRepository.GetRoleByName(name);
            foreach (var memberId in memberIds)
            {
                await fixture.Artifacts.DatabaseManager.UsersRepository.AddRoleMember(memberId, role.Id);
            }
            return role.Id;
        }

        private async Task<List<TwContributionReportUser>> GetWholeReportUsers(TwContributionReportFilter filter, string? orderBy = null, string? orderByDirection = null)
        {
            return await fixture.Artifacts.DatabaseManager.ContributionRepository.GetContributionReportUsersPaged(filter, 1, orderBy, orderByDirection, 100000);
        }

        [Fact]
        public async Task ReportSelectsUsersFromUsersAndRolesOnce()
        {
            var repository = fixture.Artifacts.DatabaseManager.ContributionRepository;
            var first = await CreateUser();
            var second = await CreateUser();
            var third = await CreateUser();
            var fourth = await CreateUser();
            var outsider = await CreateUser();
            var roleA = await CreateRole(first, second);
            var roleB = await CreateRole(second, third);

            //Only roles: the user in both roles is counted once.
            Assert.Equal(3, (await repository.GetContributionReport(ReportFilter(roleIds: new[] { roleA, roleB }))).UserCount);
            Assert.Equal(2, (await repository.GetContributionReport(ReportFilter(roleIds: new[] { roleA }))).UserCount);

            //Only users.
            Assert.Equal(2, (await repository.GetContributionReport(ReportFilter(userIds: new[] { first, fourth }))).UserCount);

            //Both: the second user is in two roles and selected by hand.
            var combined = ReportFilter(new[] { second, fourth }, new[] { roleA, roleB });
            Assert.Equal(4, (await repository.GetContributionReport(combined)).UserCount);
            Assert.Equal(new[] { first, second, third, fourth }.OrderBy(o => o), (await GetWholeReportUsers(combined)).Select(o => o.UserId).OrderBy(o => o));

            //Nothing selected: everyone with a profile.
            var all = await GetWholeReportUsers(ReportFilter());
            Assert.Contains(all, o => o.UserId == outsider);
            Assert.Equal(all.Count, (await repository.GetContributionReport(ReportFilter())).UserCount);
        }

        [Fact]
        public async Task ReportPartsAgreeAndFilterByPeriodAndNamespace()
        {
            var repository = fixture.Artifacts.DatabaseManager.ContributionRepository;
            var pagesFactory = fixture.Artifacts.DatabaseManager.PageRepository.PagesFactory;
            var namespaceName = $"Ns{Guid.NewGuid():N}";
            var active = await CreateUser();
            var other = await CreateUser();
            var idle = await CreateUser();

            var page = await SavePage(active, $"{namespaceName}::One");
            await SavePage(active, page.Name, page.Id, " (edited)");
            await SavePage(other, page.Name, page.Id, " (edited by other)");
            var plain = await SavePage(active, $"Plain {Guid.NewGuid():N}");
            var oldPage = await SavePage(other, $"{namespaceName}::Old");
            await pagesFactory.ExecuteAsync(
                "UPDATE PageRevision SET ModifiedDate = @OldDate WHERE PageId = @PageId; UPDATE Page SET CreatedDate = @OldDate WHERE Id = @PageId",
                new { OldDate = DateTime.UtcNow.Date.AddDays(-100), PageId = oldPage.Id });
            var deletedPage = await SavePage(active, $"{namespaceName}::Gone");
            await fixture.Artifacts.DatabaseManager.PageRepository.MovePageToDeletedById(deletedPage.Id, active);
            await SavePage(Guid.NewGuid(), $"{namespaceName}::Orphan");

            var selected = new[] { active, other, idle };

            //The whole period and all namespaces: the old page is out of the period, the deleted page and the orphan are not counted.
            var report = await repository.GetContributionReport(ReportFilter(selected));
            var users = await GetWholeReportUsers(ReportFilter(selected));
            Assert.Equal(3, report.UserCount);
            Assert.Equal(2, report.ActiveUsers);
            Assert.Equal(4, report.Edits);
            Assert.Equal(2, report.PagesCreated);
            Assert.Equal(2, report.PagesContributedTo);
            Assert.Equal(1, report.ActiveDays);
            Assert.Equal(report.Edits, users.Sum(o => o.Edits));
            Assert.Equal(report.PagesCreated, users.Sum(o => o.PagesCreated));
            Assert.Equal(report.Edits, report.DailyEdits.Sum(o => o.Count));
            Assert.Equal(31, report.DailyEdits.Count);

            //Inactive users are listed with zeros.
            var idleRow = users.Single(o => o.UserId == idle);
            Assert.Equal(0, idleRow.Edits);
            Assert.Equal(0, idleRow.PagesCreated);
            Assert.Equal(0, idleRow.ActiveDays);
            Assert.Null(idleRow.LastEditDate);
            var activeRow = users.Single(o => o.UserId == active);
            Assert.Equal(3, activeRow.Edits);
            Assert.Equal(2, activeRow.PagesCreated);
            Assert.Equal(1, activeRow.ActiveDays);
            Assert.NotNull(activeRow.LastEditDate);

            //A namespace limits every part.
            var nsFilter = ReportFilter(selected, ns: namespaceName);
            var nsReport = await repository.GetContributionReport(nsFilter);
            var nsUsers = await GetWholeReportUsers(nsFilter);
            Assert.Equal(3, nsReport.Edits);
            Assert.Equal(1, nsReport.PagesCreated);
            Assert.Equal(nsReport.Edits, nsUsers.Sum(o => o.Edits));
            Assert.Equal(nsReport.Edits, nsReport.DailyEdits.Sum(o => o.Count));
            var topNamespace = Assert.Single(nsReport.TopNamespaces);
            Assert.Equal(namespaceName, topNamespace.Namespace);
            Assert.Equal(3, topNamespace.Edits);

            //Everyone selected: the edit of the user without a profile is still not counted.
            Assert.Equal(3, (await repository.GetContributionReport(ReportFilter(ns: namespaceName))).Edits);

            //Pages without a namespace.
            Assert.Equal(1, (await repository.GetContributionReport(ReportFilter(selected, ns: string.Empty))).Edits);

            //A period containing only the old page.
            var oldFilter = ReportFilter(selected);
            oldFilter.From = DateTime.UtcNow.Date.AddDays(-101);
            oldFilter.To = DateTime.UtcNow.Date.AddDays(-100);
            var oldReport = await repository.GetContributionReport(oldFilter);
            Assert.Equal(1, oldReport.Edits);
            Assert.Equal(1, oldReport.PagesCreated);
            Assert.Equal(2, oldReport.DailyEdits.Count);
            Assert.Equal(1, oldReport.DailyEdits.Sum(o => o.Count));
        }

        [Fact]
        public async Task ReportComparesRolesAndCountsSharedMembersInEach()
        {
            var repository = fixture.Artifacts.DatabaseManager.ContributionRepository;
            var first = await CreateUser();
            var shared = await CreateUser();
            var third = await CreateUser();
            var roleA = await CreateRole(first, shared);
            var roleB = await CreateRole(shared, third);

            await SavePage(first, $"Role {Guid.NewGuid():N}");
            var page = await SavePage(shared, $"Role {Guid.NewGuid():N}");
            await SavePage(shared, page.Name, page.Id, " (edited)");

            var report = await repository.GetContributionReport(ReportFilter(roleIds: new[] { roleA, roleB }));

            Assert.Equal(3, report.UserCount);
            Assert.Equal(2, report.ActiveUsers);
            Assert.Equal(3, report.Edits);
            Assert.Equal(2, report.Roles.Count);

            var rowA = report.Roles.Single(o => o.RoleId == roleA);
            Assert.Equal(2, rowA.Members);
            Assert.Equal(2, rowA.ActiveMembers);
            Assert.Equal(3, rowA.Edits);
            Assert.Equal(2, rowA.PagesCreated);
            Assert.Equal(1.5, rowA.EditsPerActiveMember);

            var rowB = report.Roles.Single(o => o.RoleId == roleB);
            Assert.Equal(2, rowB.Members);
            Assert.Equal(1, rowB.ActiveMembers);
            Assert.Equal(2, rowB.Edits);
            Assert.Equal(1, rowB.PagesCreated);
            Assert.Equal(2, rowB.EditsPerActiveMember);

            Assert.Empty((await repository.GetContributionReport(ReportFilter(userIds: new[] { first }))).Roles);
        }

        [Fact]
        public async Task ReportUsersAreOrderedAndPaged()
        {
            var repository = fixture.Artifacts.DatabaseManager.ContributionRepository;
            var many = await CreateUser();
            var few = await CreateUser();
            var none = await CreateUser();
            var page = await SavePage(many, $"Report {Guid.NewGuid():N}");
            await SavePage(many, page.Name, page.Id, " (edited)");
            await SavePage(few, $"Report {Guid.NewGuid():N}");
            var filter = ReportFilter(new[] { many, few, none });

            foreach (var column in new[] { "Edits", "PagesCreated", "ActiveDays", "LastEditDate" })
            {
                foreach (var direction in new[] { "asc", "desc" })
                {
                    Assert.Equal(3, (await GetWholeReportUsers(filter, column, direction)).Count);
                }
            }

            var byEdits = await GetWholeReportUsers(filter, "Edits", "desc");
            Assert.Equal(new[] { many, few, none }, byEdits.Select(o => o.UserId));
            var ascending = await GetWholeReportUsers(filter, "Edits", "asc");
            Assert.Equal(new[] { none, few, many }, ascending.Select(o => o.UserId));

            var secondPage = await repository.GetContributionReportUsersPaged(filter, 2, "Edits", "desc", 2);
            Assert.Equal(none, Assert.Single(secondPage).UserId);
            Assert.Equal(2, secondPage[0].PaginationPageCount);
            Assert.Equal(2, secondPage[0].PaginationPageSize);
        }
    }
}
