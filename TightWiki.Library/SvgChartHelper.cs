using Microsoft.AspNetCore.Html;
using System.Globalization;
using System.Net;
using System.Text;

namespace TightWiki.Library
{
    /// <summary>
    /// Renders small charts as inline SVG on the server. Colors come from Bootstrap CSS variables so the charts
    /// follow the light and dark theme. Every column and cell has a title (the tooltip) with its exact value.
    /// </summary>
    public static class SvgChartHelper
    {
        private const int ChartWidth = 240;
        private const int BarAreaHeight = 100;
        private const int LabelHeight = 14;

        private const int CellSize = 10;
        private const int CellStep = 12;

        //The opacity for the heatmap levels 0 to 4. Level 0 (no edits) is drawn in the background color, the others in the primary color.
        private static readonly string[] LevelOpacity = ["1", "0.4", "0.6", "0.8", "1"];

        /// <summary>
        /// A column chart with one column per item. The label is the text of its tooltip, for example "Jan 2026",
        /// the exact value is appended to it. The aria label is the localized summary of the chart.
        /// </summary>
        public static HtmlString BarChart<T>(IList<T> items, Func<T, string> getLabel, Func<T, int> getValue, string ariaLabel)
        {
            int max = 0;
            foreach (var item in items)
            {
                max = Math.Max(max, getValue(item));
            }

            //The width is fixed, so the chart has the same proportions for any number of columns. The gap between the columns is a fifth of a step.
            var width = ChartWidth;
            var step = items.Count == 0 ? width : (double)width / items.Count;
            var barWidth = step * 0.8;
            var html = new StringBuilder();
            html.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {width} {BarAreaHeight + LabelHeight}\" width=\"100%\" role=\"img\" aria-label=\"{Encode(ariaLabel)}\">");

            for (int i = 0; i < items.Count; i++)
            {
                var label = getLabel(items[i]);
                var value = getValue(items[i]);
                var x = (i * step).ToString("0.##", CultureInfo.InvariantCulture);
                var w = barWidth.ToString("0.##", CultureInfo.InvariantCulture);

                //Zero values get a one unit high bar so that they are visible and can be hovered.
                var height = 1;
                if (max > 0 && value > 0)
                {
                    height = Math.Max(1, value * BarAreaHeight / max);
                }

                var fill = value > 0 ? "var(--bs-primary)" : "var(--bs-secondary-bg)";
                html.Append("<g>");
                html.Append($"<title>{Encode(label + ": " + value.ToString(CultureInfo.InvariantCulture))}</title>");
                html.Append($"<rect x=\"{x}\" y=\"0\" width=\"{w}\" height=\"{BarAreaHeight}\" fill=\"transparent\" />");
                html.Append($"<rect x=\"{x}\" y=\"{BarAreaHeight - height}\" width=\"{w}\" height=\"{height}\" style=\"fill:{fill}\" />");
                html.Append("</g>");
            }

            if (items.Count > 0)
            {
                var first = getLabel(items[0]);
                var last = getLabel(items[items.Count - 1]);
                var textY = BarAreaHeight + LabelHeight - 3;
                html.Append($"<text x=\"0\" y=\"{textY}\" font-size=\"8\" style=\"fill:var(--bs-body-color)\">{Encode(first)}</text>");
                html.Append($"<text x=\"{width}\" y=\"{textY}\" font-size=\"8\" text-anchor=\"end\" style=\"fill:var(--bs-body-color)\">{Encode(last)}</text>");
            }

            html.Append("</svg>");
            return new HtmlString(html.ToString());
        }

        /// <summary>
        /// A calendar heatmap: one column per week (starting on Monday), one row per day of the week.
        /// The values are the counts of consecutive days starting with the first day.
        /// The intensity of a cell is its level from GetHeatmapLevels. The cells before the index "firstSelectedIndex" are
        /// outside of the selected period: they are drawn only as an outline and their tooltip is the date and the "outsideLabel".
        /// </summary>
        public static HtmlString Heatmap(IList<int> values, DateTime firstDay, string ariaLabel, int firstSelectedIndex = 0, string outsideLabel = "")
        {
            var levels = GetHeatmapLevels(values);

            int rowOfFirst = ((int)firstDay.DayOfWeek + 6) % 7;
            int columns = (rowOfFirst + values.Count + 6) / 7;
            var width = columns * CellStep;
            var height = 7 * CellStep;

            var html = new StringBuilder();
            html.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {width} {height}\" width=\"100%\" role=\"img\" aria-label=\"{Encode(ariaLabel)}\">");

            for (int i = 0; i < values.Count; i++)
            {
                var column = (rowOfFirst + i) / 7;
                var row = (rowOfFirst + i) % 7;
                var level = levels[i];

                var date = firstDay.AddDays(i).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var position = $"x=\"{column * CellStep}\" y=\"{row * CellStep}\" width=\"{CellSize}\" height=\"{CellSize}\" rx=\"2\"";
                if (i < firstSelectedIndex)
                {
                    //Days before the selected period are only an outline.
                    html.Append($"<rect {position} style=\"fill:none;stroke:var(--bs-secondary-color)\"><title>{Encode(date + " " + outsideLabel)}</title></rect>");
                    continue;
                }

                var fill = level > 0 ? "var(--bs-primary)" : "var(--bs-secondary-bg)";
                var text = date + ": " + values[i].ToString(CultureInfo.InvariantCulture);
                html.Append($"<rect {position} style=\"fill:{fill}\" fill-opacity=\"{LevelOpacity[level]}\"><title>{Encode(text)}</title></rect>");
            }

            html.Append("</svg>");
            return new HtmlString(html.ToString());
        }

        /// <summary>
        /// Returns the intensity level 0 to 4 of each value. Zero is level 0. The other values are split into levels 1 to 4
        /// by the quartiles of the non-zero values, so the highest values get the highest level.
        /// </summary>
        public static List<int> GetHeatmapLevels(IList<int> values)
        {
            var nonZero = new List<int>();
            foreach (var value in values)
            {
                if (value > 0)
                {
                    nonZero.Add(value);
                }
            }
            nonZero.Sort();

            //Nearest rank quartiles of the non-zero values.
            int lastIndex = nonZero.Count - 1;
            int firstQuartile = lastIndex < 0 ? 0 : nonZero[lastIndex / 4];
            int median = lastIndex < 0 ? 0 : nonZero[lastIndex / 2];
            int thirdQuartile = lastIndex < 0 ? 0 : nonZero[lastIndex * 3 / 4];

            var levels = new List<int>();
            foreach (var value in values)
            {
                int level = 0;
                if (value > 0)
                {
                    level = 1;
                    if (value > firstQuartile)
                    {
                        level++;
                    }
                    if (value > median)
                    {
                        level++;
                    }
                    if (value > thirdQuartile)
                    {
                        level++;
                    }
                }
                levels.Add(level);
            }
            return levels;
        }

        private static string Encode(string text)
            => WebUtility.HtmlEncode(text);
    }
}
