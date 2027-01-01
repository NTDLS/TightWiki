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
    }
}
