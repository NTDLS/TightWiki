using TightWiki.Test.Library;

namespace TightWiki.Tests.Unit
{
    public class SectionLinkTests(TwEngineFixture fixture)
        : IClassFixture<TwEngineFixture>
    {
        private async Task<string> Render(string body)
        {
            var result = await fixture.WikiTransform("Section Link Test", body.Replace("\n", "\r\n"));
            Assert.Empty(result.Errors);
            return result.HtmlResult;
        }

        [Theory]
        [InlineData("== Wi-Fi", "h-wi-fi")]
        [InlineData("=== Wi-Fi ===", "h-wi-fi")]
        [InlineData("== **Wi-Fi** Setup", "h-wi-fi_setup")]
        [InlineData("== Guide :: Install", "h-guide_install")]
        public async Task HeadingsAreIdentifiedByTheirText(string heading, string anchor)
        {
            var html = await Render(heading);

            Assert.Contains($"id=\"{anchor}\"><a href=\"#{anchor}\">", html);
        }

        [Theory]
        [InlineData("[[#Wi-Fi, Wi-Fi]]", "<a href=\"#h-wi-fi\">Wi-Fi</a>")]
        [InlineData("[[#wi-fi, Wireless]]", "<a href=\"#h-wi-fi\">Wireless</a>")]
        [InlineData("[[#Wi-Fi]]", "<a href=\"#h-wi-fi\">Wi-Fi</a>")]
        public async Task LinksPointToASectionOfThePage(string link, string expected)
        {
            var html = await Render($"{link}\n\n== Wi-Fi\ntext");

            Assert.Contains(expected, html);
        }

        [Fact]
        public async Task LinksCanPointToASectionOfAnotherPage()
        {
            var html = await Render("[[Wiki Help :: Title#Related, See also]]");

            Assert.Contains("href=\"/wiki_help::title#h-related\">See also</a>", html);
        }

        [Fact]
        public async Task RepeatedHeadingsAreNumberedFromTheTop()
        {
            var html = await Render("##TOC\n== Setup\none\n=== Setup\ntwo");

            Assert.Contains("tw-heading-1\" id=\"h-setup\"", html);
            Assert.Contains("tw-heading-2\" id=\"h-setup_2\"", html);
            Assert.Contains("<li><a href=\"#h-setup\">Setup</a></li><ul><li><a href=\"#h-setup_2\">Setup</a></li>", html);
        }
    }
}
