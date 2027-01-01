using TightWiki.Library.Caching;
using TightWiki.Plugin;
using TightWiki.Repository.Helpers;
using static TightWiki.Plugin.TwConstants;

namespace TightWiki.Tests.Unit
{
    [Collection("Markup Tests")]
    public class BrandImageTests(TwEngineFixture fixture)
        : IClassFixture<TwEngineFixture>
    {
        [Theory]
        [InlineData("light.png", "dark.png", "light.png", "dark.png")]
        [InlineData("light.png", "", "light.png", "light.png")]
        [InlineData("", "dark.png", "dark.png", "dark.png")]
        [InlineData("", "", "", "")]
        public void TheOnlyFilledInImageIsUsedForBothModes(string light, string dark, string expectedLight, string expectedDark)
        {
            var configuration = new TwConfiguration() { BrandImageLight = light, BrandImageDark = dark };

            Assert.Equal(expectedLight, configuration.BrandImageForLightMode);
            Assert.Equal(expectedDark, configuration.BrandImageForDarkMode);
        }

        [Fact]
        public async Task TheUpgradeScriptLeavesALightAndADarkEntryAndCanBeRunAgain()
        {
            var assembly = typeof(DatabaseManager).Assembly;

            //The resource names have an underscore in front of each number in the folder name.
            var resourceName = Assert.Single(assembly.GetManifestResourceNames(),
                o => o.Replace("_", "").EndsWith("Versions.2.45.0.^000^Config^BrandImageConfigurationEntries.sql"));

            var configurationRepository = fixture.Artifacts.DatabaseManager.ConfigurationRepository;
            for (int run = 0; run < 2; run++)
            {
                using var reader = new StreamReader(assembly.GetManifestResourceStream(resourceName)!);
                await configurationRepository.ConfigFactory.ExecuteAsync(reader.ReadToEnd());
            }
            MemCache.ClearCategory(MemCache.Category.Configuration);

            var entries = (await configurationRepository.GetFlatConfiguration())
                .Where(o => o.GroupName == TwConfigGroup.Customization && o.EntryName.StartsWith("Brand Image"))
                .OrderBy(o => o.EntryName).ToList();
            Assert.Equal(["Brand Image (Dark)", "Brand Image (Light)"], entries.Select(o => o.EntryName));
        }
    }
}
