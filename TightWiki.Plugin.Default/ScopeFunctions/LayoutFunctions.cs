using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using TightWiki.Plugin.Attributes;
using TightWiki.Plugin.Attributes.Functions;
using TightWiki.Plugin.Engine;
using TightWiki.Plugin.Interfaces;
using TightWiki.Plugin.Styler;

namespace TightWiki.Plugin.Default.ScopeFunctions
{
    [TwPlugin("Layout & Containers", "Built-in scope functions.")]
    public class LayoutFunctions
    {
        [TwScopeFunctionPlugin("Card", "Renders a card with optional style and title.")]
        public async Task<TwPluginResult> Card(ITwEngineState state, string scopeBody,
            TwBootstrapStyle styleName = TwBootstrapStyle.Default, string? titleText = null)
        {
            var html = new StringBuilder();

            var borderStyle = TwBorderStyler.GetBorderStyle(styleName);
            var fillStyle = TwFillStyler.GetBackgroundStyle(styleName);

            html.Append($"<div class=\"card {borderStyle.ForegroundStyle} {borderStyle.BorderStyle} shadow-lg mb-3\">");
            if (string.IsNullOrEmpty(titleText) == false)
            {
                html.Append($"<div class=\"card-header {fillStyle.ForegroundStyle} {fillStyle.BackgroundStyle}\">{titleText}</div>");
            }
            html.Append("<div class=\"card-body\">");
            html.Append($"<p class=\"card-text\">{scopeBody}</p>");
            html.Append("</div>");
            html.Append("</div>");
            return new TwPluginResult(html.ToString());
        }

        //Tabs, Columns, Steps and Timeline are containers for the blocks written inside of them. Those inner blocks
        //  are processed first, so a container only has to wrap what it is given.

        [TwScopeFunctionPlugin("Tabs", "Shows the {{Tab}} blocks inside of it one at a time, behind tabs.")]
        public Task<TwPluginResult> Tabs(ITwEngineState state, string scopeBody)
            => Container("tw-tabs", scopeBody);

        [TwScopeFunctionPlugin("Tab", "One tab of a {{Tabs}} block.")]
        public Task<TwPluginResult> Tab(ITwEngineState state, string scopeBody, string titleText)
            => Task.FromResult(new TwPluginResult(
                $"<div class=\"tw-tab\" data-title=\"{WebUtility.HtmlEncode(titleText)}\">{WithLineBreaks(scopeBody)}</div>"));

        [TwScopeFunctionPlugin("Columns", "Places the blocks inside of it side by side.")]
        public Task<TwPluginResult> Columns(ITwEngineState state, string scopeBody)
            => Container("tw-columns", scopeBody);

        [TwScopeFunctionPlugin("Column", "One column of a {{Columns}} block.")]
        public Task<TwPluginResult> Column(ITwEngineState state, string scopeBody)
            => Task.FromResult(new TwPluginResult($"<div class=\"tw-column\">{WithLineBreaks(scopeBody)}</div>"));

        [TwScopeFunctionPlugin("Steps", "Numbers the {{Step}} blocks inside of it and joins them with a line.")]
        public Task<TwPluginResult> Steps(ITwEngineState state, string scopeBody)
            => Container("tw-steps", scopeBody);

        [TwScopeFunctionPlugin("Step", "One step of a {{Steps}} block.")]
        public Task<TwPluginResult> Step(ITwEngineState state, string scopeBody, string? titleText = null)
            => Task.FromResult(new TwPluginResult("<div class=\"tw-step\">"
                + (string.IsNullOrEmpty(titleText) ? string.Empty : $"<div class=\"tw-step-title\">{titleText}</div>")
                + $"{WithLineBreaks(scopeBody)}</div>"));

        [TwScopeFunctionPlugin("Timeline", "Arranges the {{Event}} blocks inside of it down a line.")]
        public Task<TwPluginResult> Timeline(ITwEngineState state, string scopeBody)
            => Container("tw-timeline", scopeBody);

        [TwScopeFunctionPlugin("Event", "One dated entry of a {{Timeline}} block.")]
        public Task<TwPluginResult> Event(ITwEngineState state, string scopeBody, string date, string? titleText = null)
            => Task.FromResult(new TwPluginResult($"<div class=\"tw-event\"><div class=\"tw-event-date\">{date}</div>"
                + (string.IsNullOrEmpty(titleText) ? string.Empty : $"<div class=\"tw-event-title\">{titleText}</div>")
                + $"{WithLineBreaks(scopeBody)}</div>"));

        [TwScopeFunctionPlugin("Stats", "Shows large figures side by side, one \"value | label\" per line.")]
        public Task<TwPluginResult> Stats(ITwEngineState state, string scopeBody)
        {
            var html = new StringBuilder("<div class=\"tw-stats\">");

            foreach (var line in scopeBody.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var fields = SplitFields(line);
                html.Append($"<div class=\"tw-stat\"><div class=\"tw-stat-value\">{fields[0]}</div>"
                    + $"<div class=\"tw-stat-label\">{string.Join(" | ", fields.Skip(1))}</div></div>");
            }

            html.Append("</div>");
            return Task.FromResult(new TwPluginResult(html.ToString()));
        }

        /// <summary>
        /// The fields of a "one | two | three" line. By now, formatted text has been replaced by placeholders which
        ///  themselves contain a bar ("Tw|...|wT"), those bars do not separate fields.
        /// </summary>
        internal static string[] SplitFields(string line)
            => Regex.Split(line, @"(?<!Tw)\|(?!wT)").Select(o => o.Trim()).ToArray();

        /// <summary>
        /// The line breaks between the blocks of a container are only for the author, so they are removed.
        /// </summary>
        private static Task<TwPluginResult> Container(string cssClass, string scopeBody)
            => Task.FromResult(new TwPluginResult($"<div class=\"{cssClass}\">{scopeBody.Replace("\n", string.Empty)}</div>"));

        /// <summary>
        /// Keeps the lines of a block's text as lines, treating a blank line the same way the rest of the page does.
        /// </summary>
        private static string WithLineBreaks(string scopeBody)
            => scopeBody.Replace("\n\n", "\n").Replace("\n", "<br />");

        [TwScopeFunctionPlugin("Jumbotron", "Renders a jumbotron with optional style and title.")]
        public async Task<TwPluginResult> Jumbotron(ITwEngineState state, string scopeBody,
            TwBootstrapStyle styleName = TwBootstrapStyle.Secondary, string? titleText = null)
        {
            var html = new StringBuilder();

            var fillStyle = TwFillStyler.GetBackgroundStyle(styleName);

            html.Append($"<div class=\"mt-4 p-5 {fillStyle.ForegroundStyle} {fillStyle.BackgroundStyle} rounded\">");
            if (!string.IsNullOrEmpty(titleText)) html.Append($"<h1>{titleText}</h1>");
            html.Append($"<p>{scopeBody}</p>");
            html.Append($"</div>");
            return new TwPluginResult(html.ToString());
        }
    }
}
