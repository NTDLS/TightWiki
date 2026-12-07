using TightWiki.Library;
using TightWiki.Plugin;
using TightWiki.Library.Caching;
using TightWiki.Repository.Helpers;
using static TightWiki.Plugin.TwConstants;

namespace TightWiki.Tests.Unit
{
    [Collection("Markup Tests")]
    public class LeaderboardVisibilityTests(TwEngineFixture fixture)
        : IClassFixture<TwEngineFixture>
    {
        private const string EntryName = "Leaderboard Visibility";
        private const string ScriptFileName = "^000^Config^LeaderboardVisibilityConfigurationEntry.sql";

        private static readonly string[] ConfiguredValues =
            ["Everyone", "Authenticated", "Member", "Contributor", "Moderator", "Administrator"];

        private static bool Visible(string? configuredValue, bool isAuthenticated, bool isAdministrator, params string[] roleNames)
            => LeaderboardVisibility.IsVisibleTo(configuredValue, isAuthenticated, isAdministrator, roleNames);

        [Fact]
        public void ConfiguredValuesAreInTheDocumentedOrder()
        {
            Assert.Equal(ConfiguredValues, LeaderboardVisibility.Values);
        }

        /// <summary>
        /// Rows are the six configured values, columns are anonymous, signed in without a built-in role,
        /// Member, Contributor, Moderator and Administrator.
        /// </summary>
        public static TheoryData<string, bool, bool, bool, bool, bool, bool> Matrix => new()
        {
            //                 anonymous signedIn member contributor moderator administrator
            { "Everyone",      true,     true,    true,  true,       true,     true },
            { "Authenticated", false,    true,    true,  true,       true,     true },
            { "Member",        false,    false,   true,  true,       true,     true },
            { "Contributor",   false,    false,   false, true,       true,     true },
            { "Moderator",     false,    false,   false, false,      true,     true },
            { "Administrator", false,    false,   false, false,      false,    true }
        };

        [Theory]
        [MemberData(nameof(Matrix))]
        public void VisibilityMatrix(string configuredValue, bool anonymous, bool signedIn, bool member, bool contributor, bool moderator, bool administrator)
        {
            Assert.Equal(anonymous, Visible(configuredValue, false, false));
            Assert.Equal(signedIn, Visible(configuredValue, true, false));
            Assert.Equal(member, Visible(configuredValue, true, false, nameof(TwRoles.Member)));
            Assert.Equal(contributor, Visible(configuredValue, true, false, nameof(TwRoles.Contributor)));
            Assert.Equal(moderator, Visible(configuredValue, true, false, nameof(TwRoles.Moderator)));
            Assert.Equal(administrator, Visible(configuredValue, true, true, nameof(TwRoles.Administrator)));
        }

        [Theory]
        [InlineData("Everyone", true)]
        [InlineData("Authenticated", true)]
        [InlineData("Member", false)]
        [InlineData("Contributor", false)]
        [InlineData("Moderator", false)]
        [InlineData("Administrator", false)]
        public void CustomRoleOnlySatisfiesAuthenticated(string configuredValue, bool expected)
        {
            Assert.Equal(expected, Visible(configuredValue, true, false, "Editors", "Member Helpers"));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("Nobody")]
        [InlineData("everyone")]
        public void UnknownOrEmptyValueIsAdministratorsOnly(string? configuredValue)
        {
            Assert.False(Visible(configuredValue, false, false));
            Assert.False(Visible(configuredValue, true, false));
            Assert.False(Visible(configuredValue, true, false, nameof(TwRoles.Member), nameof(TwRoles.Contributor), nameof(TwRoles.Moderator)));
            Assert.True(Visible(configuredValue, true, true, nameof(TwRoles.Administrator)));
        }

        [Theory]
        [InlineData("Everyone", "Everyone")]
        [InlineData("Moderator", "Moderator")]
        [InlineData("everyone", "Administrator")]
        [InlineData("Nobody", "Administrator")]
        [InlineData("", "Administrator")]
        [InlineData(null, "Administrator")]
        public void NormalizeFallsBackToAdministrator(string? value, string expected)
        {
            Assert.Equal(expected, LeaderboardVisibility.Normalize(value));
        }

        [Fact]
        public async Task TheUpgradeScriptAddsOneEntryDefaultingToAdministratorAndCanBeRunAgain()
        {
            var assembly = typeof(DatabaseManager).Assembly;

            //The resource names have an underscore in front of each number in the folder name.
            var matchingNames = assembly.GetManifestResourceNames()
                .Where(o => o.Replace("_", "").EndsWith($"Versions.2.43.3.{ScriptFileName}")).ToList();
            Assert.Single(matchingNames);

            var configurationRepository = fixture.Artifacts.DatabaseManager.ConfigurationRepository;
            for (int run = 0; run < 2; run++)
            {
                using var reader = new StreamReader(assembly.GetManifestResourceStream(matchingNames[0])!);
                await configurationRepository.ConfigFactory.ExecuteAsync(reader.ReadToEnd());
            }
            MemCache.ClearCategory(MemCache.Category.Configuration);

            var entries = (await configurationRepository.GetFlatConfiguration())
                .Where(o => o.GroupName == TwConfigGroup.Functionality && o.EntryName == EntryName).ToList();
            Assert.Single(entries);
            Assert.Equal("Administrator", entries[0].EntryValue);
            Assert.Equal("String", entries[0].DataType);
        }
    }
}
