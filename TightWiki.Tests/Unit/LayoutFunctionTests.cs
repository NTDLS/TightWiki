using TightWiki.Test.Library;

namespace TightWiki.Tests.Unit
{
    public class LayoutFunctionTests(TwEngineFixture fixture)
        : IClassFixture<TwEngineFixture>
    {
        private async Task<string> Render(string body)
        {
            var result = await fixture.WikiTransform("Layout Test", body.Replace("\n", "\r\n"));
            Assert.Empty(result.Errors);
            return result.HtmlResult;
        }

        [Theory]
        [InlineData("Tabs", "Tab(Windows)", "class=\"tw-tabs\"><div class=\"tw-tab\" data-title=\"Windows\">")]
        [InlineData("Columns", "Column", "class=\"tw-columns\"><div class=\"tw-column\">")]
        [InlineData("Steps", "Step(Install)", "class=\"tw-steps\"><div class=\"tw-step\"><div class=\"tw-step-title\">Install</div>")]
        [InlineData("Timeline", "Event(2027-01-01)", "class=\"tw-timeline\"><div class=\"tw-event\"><div class=\"tw-event-date\">2027-01-01</div>")]
        public async Task ContainersWrapTheirBlocks(string container, string child, string expected)
        {
            var html = await Render($"{{{{{container}\n{{{{{child}\nfirst **line**\nsecond\n}}}}\n{{{{{child}\nother\n}}}}\n}}}}");

            Assert.Contains(expected, html);
            Assert.Contains("first <strong>line</strong><br />second</div><div class=", html);
            Assert.Contains("other</div></div>", html);
        }

        //Forcing dark text on a card makes it unreadable on the dark theme.
        [Theory]
        [InlineData("primary")]
        [InlineData("warning")]
        [InlineData("light")]
        public async Task CardTextFollowsTheTheme(string style)
        {
            var html = await Render($"{{{{Card({style}, Title)\ntext\n}}}}");

            Assert.DoesNotContain("text-dark", html.Substring(0, html.IndexOf("card-header")));
        }

        [Fact]
        public async Task WarningCardHeadersUseDarkTextOnYellow()
        {
            var html = await Render("{{Card(warning, Title)\ntext\n}}");

            Assert.Contains("card-header text-dark bg-warning", html);
        }

        [Fact]
        public async Task CardsCanBePlacedInColumns()
        {
            var html = await Render("{{Columns\n{{Card\none\n}}\n{{Card\ntwo\n}}\n}}");

            Assert.Contains("class=\"tw-columns\"><div class=\"card ", html);
        }

        [Fact]
        public async Task StatsShowAValueAndLabelForEachLine()
        {
            var html = await Render("{{Stats\n**99%** | Uptime\n\n42 | Pages\n}}");

            Assert.Equal(2, html.Split("class=\"tw-stat\"").Length - 1);
            Assert.Contains("<div class=\"tw-stat-value\"><strong>99%</strong></div><div class=\"tw-stat-label\">Uptime</div>", html);
        }

        [Fact]
        public async Task TilesLinkToPagesAndWebAddresses()
        {
            var html = await Render("{{Tiles\n | Linux | Behind a proxy | Install on Linux\n#{https://example.com/a.png}# | Site | | https://example.com/\n | Plain\n}}");

            Assert.Contains("<a class=\"tw-tile\" href=\"/install_on_linux\">", html);
            Assert.Contains("<a class=\"tw-tile\" href=\"https://example.com/\"><img src=\"https://example.com/a.png\"", html);
            Assert.Contains("<div class=\"tw-tile\"><span class=\"tw-tile-title\">Plain</span></div>", html);
        }

        [Fact]
        public async Task HeroShowsItsImageTitleAndButton()
        {
            var html = await Render("{{Hero(https://example.com/a.png, Welcome, Start here, Getting Started)\nAll about it.\n}}");

            Assert.Contains("<img src=\"https://example.com/a.png\"", html);
            Assert.Contains("<div class=\"tw-hero-title\">Welcome</div>", html);
            Assert.Contains("href=\"/getting_started\">Start here</a>", html);
        }

        [Theory]
        [InlineData("{{Compare\nmissing.png\nother.png\n}}", "Image not found")]
        [InlineData("{{Compare\n}}", "two images")]
        [InlineData("{{Hero(missing.png)\n}}", "Image not found")]
        public async Task MissingImagesAreReported(string body, string error)
        {
            var result = await fixture.WikiTransform("Layout Test", body.Replace("\n", "\r\n"));

            Assert.Contains(result.Errors, o => o.Contains(error));
        }
    }
}
