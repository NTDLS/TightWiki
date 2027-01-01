namespace TightWiki.Tests.Unit
{
    [Collection("Markup Tests")]
    public class FunctionArgumentTests(TwEngineFixture fixture)
        : IClassFixture<TwEngineFixture>
    {
        [Theory]
        [InlineData("##NamespaceGlossary(Wiki Help, :showNamespace=true)")]
        [InlineData("##NamespaceGlossary(A, B, C, D, E, F, Wiki Help, :showNamespace=true)")] //More arguments than the function has parameters.
        [InlineData("##NamespaceGlossary(Wiki Help, :top=1000, :showNamespace=true)")]
        public async Task NamedArgumentsEndAnInfiniteParameter(string markup)
        {
            var state = await fixture.WikiTransform("Function Argument Test", markup);

            Assert.Empty(state.Errors);
            Assert.Contains(">Wiki Help :: ", state.HtmlResult);
        }

        [Fact]
        public async Task UnnamedArgumentAfterNamedArgumentIsAnError()
        {
            var state = await fixture.WikiTransform("Function Argument Test", "##NamespaceGlossary(Wiki Help, :top=5, Other)");

            Assert.Contains(state.Errors, o => o.Contains("must be passed by name"));
        }

        [Theory]
        [InlineData("##NamespaceGlossary(Wiki Help, :showNamespace=true, :top=1)")]
        [InlineData("##NamespaceGlossary(:top=1, :showNamespace=true, :namespaces=Wiki Help)")]
        public async Task NamedArgumentsCanBeInAnyOrder(string markup)
        {
            var state = await fixture.WikiTransform("Function Argument Test", markup);

            Assert.Empty(state.Errors);
            //Both arguments were applied: only one page is listed, with its namespace.
            Assert.Single(state.HtmlResult.Split(">Wiki Help :: ").Skip(1));
        }

        [Theory]
        [InlineData("##RecentlyModified(5, :top=1)", "more than once")]
        [InlineData("##NamespaceGlossary(Wiki Help, :top=5, :TOP=1)", "more than once")]
        [InlineData("##NamespaceGlossary(Wiki Help, :bottom=1)", "does not have a parameter named")]
        [InlineData("##NamespaceGlossary(:top=1)", "was not supplied")]
        public async Task InvalidNamedArgumentsAreErrors(string markup, string expected)
        {
            var state = await fixture.WikiTransform("Function Argument Test", markup);

            Assert.Contains(state.Errors, o => o.Contains(expected));
        }
    }
}
