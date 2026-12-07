using TightWiki.Library;

namespace TightWiki.Tests.Unit
{
    public class SvgChartHelperTests
    {
        private static int Occurrences(string html, string text)
            => Utility.CountOccurrencesOf(html, text);

        private static string BarChart(List<KeyValuePair<string, int>> items, string ariaLabel = "Edits per month, total 10")
            => SvgChartHelper.BarChart(items, o => o.Key, o => o.Value, ariaLabel).Value ?? string.Empty;

        private static string Heatmap(DateTime firstDay, int[] values, string ariaLabel = "Edits per day, total 4")
            => SvgChartHelper.Heatmap(values, firstDay, ariaLabel).Value ?? string.Empty;

        [Fact]
        public void BarChartHasAColumnForEveryItemIncludingZeros()
        {
            var html = BarChart([new("Jan 2026", 3), new("Feb 2026", 0), new("Mar 2026", 7)]);

            Assert.Equal(3, Occurrences(html, "<title>"));
            Assert.Contains("<title>Jan 2026: 3</title>", html);
            Assert.Contains("<title>Feb 2026: 0</title>", html);
            Assert.Contains("<title>Mar 2026: 7</title>", html);
            Assert.Contains("role=\"img\"", html);
            Assert.Contains("aria-label=\"Edits per month, total 10\"", html);
            Assert.Contains("viewBox=", html);
        }

        [Fact]
        public void BarChartHasTheSameWidthForAnyNumberOfItems()
        {
            var few = BarChart([new("Jan 2026", 3), new("Feb 2026", 1), new("Mar 2026", 7)]);
            var items = new List<KeyValuePair<string, int>>();
            for (int i = 0; i < 24; i++)
            {
                items.Add(new("Month " + i, i));
            }
            var many = BarChart(items);

            Assert.Contains("viewBox=\"0 0 240 114\"", few);
            Assert.Contains("viewBox=\"0 0 240 114\"", many);
            Assert.Contains("<rect x=\"10\" y=\"0\" width=\"8\"", many);
        }

        [Fact]
        public void BarChartWithoutDataDoesNotFail()
        {
            var html = BarChart([]);

            Assert.Equal(0, Occurrences(html, "<title>"));
            Assert.Contains("aria-label=\"Edits per month, total 10\"", html);
        }

        [Fact]
        public void BarChartEncodesLabelsAndTitle()
        {
            var html = BarChart([new("<script>", 1)], "Edits & \"more\"");

            Assert.DoesNotContain("<script>", html);
            Assert.Contains("&lt;script&gt;: 1", html);
            Assert.Contains("aria-label=\"Edits &amp; &quot;more&quot;\"", html);
        }

        [Fact]
        public void HeatmapHasACellForEveryDayIncludingZeros()
        {
            //2026-12-05 is a Saturday, so the grid starts in the sixth row and 10 days need three week columns.
            var html = Heatmap(new DateTime(2026, 12, 5), [0, 0, 0, 4, 0, 0, 0, 0, 0, 0]);

            Assert.Equal(10, Occurrences(html, "<title>"));
            Assert.Equal(10, Occurrences(html, "<rect"));
            Assert.Contains("<title>2026-12-05: 0</title>", html);
            Assert.Contains("<title>2026-12-08: 4</title>", html);
            Assert.Contains("role=\"img\"", html);
            Assert.Contains("aria-label=\"Edits per day, total 4\"", html);
            Assert.Contains("viewBox=\"0 0 36 84\"", html);
        }

        [Fact]
        public void HeatmapFadesTheCellsBeforeTheSelectedPeriod()
        {
            var firstDay = new DateTime(2026, 12, 1);
            int[] values = [0, 3, 3];

            var html = SvgChartHelper.Heatmap(values, firstDay, "label", 1, "(outside)").Value ?? string.Empty;

            Assert.Contains("<title>2026-12-01 (outside)</title>", html);
            Assert.Contains("<title>2026-12-02: 3</title>", html);
            Assert.Equal(1, Occurrences(html, "style=\"fill:none;stroke:var(--bs-secondary-color)\""));
            Assert.Equal(2, Occurrences(html, "fill-opacity=\"0.4\""));

            //Without the period the output is the same as before.
            var plain = SvgChartHelper.Heatmap(values, firstDay, "label").Value ?? string.Empty;
            Assert.Equal(0, Occurrences(plain, "style=\"fill:none;stroke:var(--bs-secondary-color)\""));
            Assert.Contains("<title>2026-12-01: 0</title>", plain);
        }

        [Fact]
        public void HeatmapUsesOnlyThemeColors()
        {
            var html = Heatmap(new DateTime(2026, 12, 1), [1, 0]);

            Assert.Contains("style=\"fill:var(--bs-primary)\"", html);
            Assert.Contains("style=\"fill:var(--bs-secondary-bg)\"", html);
            Assert.DoesNotContain("#", html);
        }

        [Fact]
        public void HighestValueHasTheHighestLevelAndZeroHasLevelZero()
        {
            var levels = SvgChartHelper.GetHeatmapLevels([0, 1, 2, 3, 4, 5, 6, 7, 8, 0, 100]);

            Assert.Equal(0, levels[0]);
            Assert.Equal(0, levels[9]);
            Assert.Equal(1, levels[1]);
            Assert.Equal(4, levels[10]);
            Assert.Equal(4, levels.Max());
            Assert.Equal(5, levels.Distinct().Count());
        }

        [Fact]
        public void LevelsOfSingleValueAndNoValues()
        {
            Assert.Equal([0, 1], SvgChartHelper.GetHeatmapLevels([0, 5]));
            Assert.Equal([0, 0], SvgChartHelper.GetHeatmapLevels([0, 0]));
            Assert.Empty(SvgChartHelper.GetHeatmapLevels([]));
        }
    }
}
