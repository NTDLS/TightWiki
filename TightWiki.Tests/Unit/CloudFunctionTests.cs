using TightWiki.Library;
using TightWiki.Library.Dummy;
using TightWiki.Plugin;
using TightWiki.Plugin.Models;
using TightWiki.Test.Library;

namespace TightWiki.Tests.Unit
{
    [Collection("Markup Tests")]
    public class CloudFunctionTests(TwEngineFixture fixture)
        : IClassFixture<TwEngineFixture>
    {
        private async Task CreatePage(string name, string tags)
        {
            var repository = fixture.Artifacts.DatabaseManager.PageRepository;
            var navigation = TwNamespaceNavigation.CleanAndValidate(name);
            if (await repository.GetPageInfoByNavigation(navigation) != null)
            {
                return;
            }

            var page = new TwPage()
            {
                Name = name,
                Navigation = navigation,
                Body = $"@@Tags({tags}) {name}",
                CreatedDate = DateTime.UtcNow,
                ModifiedDate = DateTime.UtcNow
            };
            await repository.UpsertPage(fixture.Artifacts.Engine, new TwVerbatimLocalizationText(), page);
        }

        private async Task<string> Render(string body)
        {
            //"Seed" is on a page in each namespace, each with a tag of its own.
            await CreatePage("CloudOne :: Page", "CloudSeed, CloudOnlyOne");
            await CreatePage("CloudTwo :: Page", "CloudSeed, CloudOnlyTwo");
            await CreatePage("CloudTwo :: Other", "CloudUnrelated");

            var result = await fixture.WikiTransform("Cloud Test", body);
            Assert.Empty(result.Errors);
            return result.HtmlResult;
        }

        [Theory]
        [InlineData("##TagCloud(\"CloudSeed\")", "CloudSeed,CloudOnlyOne,CloudOnlyTwo", "CloudUnrelated")]
        [InlineData("##TagCloud(\"CloudSeed\", 100, :namespace=CloudTwo)", "CloudSeed,CloudOnlyTwo", "CloudOnlyOne,CloudUnrelated")]
        [InlineData("##TagCloud(\"CloudSeed\", :namespace=cloudone)", "CloudSeed,CloudOnlyOne", "CloudOnlyTwo,CloudUnrelated")]
        [InlineData("##TagCloud(:namespace=CloudTwo)", "CloudSeed,CloudOnlyTwo,CloudUnrelated", "CloudOnlyOne")]
        [InlineData("##TagCloud()", "CloudSeed,CloudOnlyOne,CloudOnlyTwo,CloudUnrelated", "")]
        public async Task TagCloudIsLimitedByTagAndNamespace(string call, string present, string absent)
        {
            var html = await Render(call);

            foreach (var tag in present.Split(','))
            {
                Assert.Contains($">{tag}</a>", html);
            }
            foreach (var tag in absent.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                Assert.DoesNotContain($">{tag}</a>", html);
            }
        }

        [Fact]
        public async Task SearchCloudLooksLikeTagCloud()
        {
            var html = await Render("##SearchCloud(\"CloudUnrelated\")");

            Assert.Contains("<div class=\"text-center lh-sm\">", html);
            Assert.True(html.Contains("cloudtwo::other\" class=\"badge rounded-pill", StringComparison.OrdinalIgnoreCase), html);
            Assert.DoesNotContain("<font", html);
        }
    }
}
