using TightWiki.Library.Caching;
using TightWiki.Repository.Helpers;
using static TightWiki.Plugin.TwConstants;

namespace TightWiki.Tests.Unit
{
    [Collection("Markup Tests")]
    public class SearchHelpExclusionTests(TwEngineFixture fixture)
        : IClassFixture<TwEngineFixture>
    {
        [Fact]
        public async Task TheUpgradeScriptAddsOneDisabledEntryAndCanBeRunAgain()
        {
            var assembly = typeof(DatabaseManager).Assembly;

            //The resource names have an underscore in front of each number in the folder name.
            var resourceName = Assert.Single(assembly.GetManifestResourceNames(),
                o => o.Replace("_", "").EndsWith("Versions.2.45.0.^001^Config^SearchHelpExclusionConfigurationEntry.sql"));

            var configurationRepository = fixture.Artifacts.DatabaseManager.ConfigurationRepository;
            for (int run = 0; run < 2; run++)
            {
                using var reader = new StreamReader(assembly.GetManifestResourceStream(resourceName)!);
                await configurationRepository.ConfigFactory.ExecuteAsync(reader.ReadToEnd());
            }
            MemCache.ClearCategory(MemCache.Category.Configuration);

            var entry = Assert.Single(await configurationRepository.GetFlatConfiguration(),
                o => o.GroupName == TwConfigGroup.Search && o.EntryName == "Exclude Wiki Help from Search");
            Assert.Equal("0", entry.EntryValue);
            Assert.Equal("Boolean", entry.DataType);
        }
    }
}
