using TightWiki.Library.Dummy;
using TightWiki.Plugin;
using TightWiki.Plugin.Models;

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
    }
}
