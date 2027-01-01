using System.Text;
using TightWiki.Plugin.Interfaces.Repository;
using TightWiki.Plugin.Models;

namespace TightWiki.Plugin.Engine
{
    /// <summary>
    /// Builds a tag cloud HTML representation based on search results from the page repository.
    /// The font size of each tag is determined by its relevance score, allowing for a visual
    /// representation of the importance of each page in the search results.
    /// </summary>
    public class TwSearchCloudBuilder
    {
        /// <summary>
        /// Builds a tag cloud HTML representation based on search results from the page repository.
        /// The font size of each tag is determined by its relevance score, allowing for a visual
        /// representation of the importance of each page in the search results.
        /// </summary>
        /// <remarks>This does not check permissions, use the overload that takes the matching pages to show only readable pages.</remarks>
        public static async Task<string> Build(ITwPageRepository pageRepository, string basePath, List<string> searchTokens, int? maxCount = null)
            => Build(await pageRepository.PageSearch(searchTokens), basePath, maxCount);

        /// <summary>
        /// Builds a tag cloud HTML representation from the given matching pages.
        /// </summary>
        public static string Build(List<TwPage> matchingPages, string basePath, int? maxCount = null)
        {
            var pages = matchingPages
                .OrderByDescending(o => o.Score)
                .ToList();

            if (maxCount > 0)
            {
                pages = pages.Take((int)maxCount).ToList();
            }

            if (pages.Count == 0)
            {
                return string.Empty;
            }

            var minScore = (double)pages.Min(o => o.Score);
            var maxScore = (double)pages.Max(o => o.Score);

            var cloudHtml = new StringBuilder();

            cloudHtml.Append(TwTagCloudBuilder.CloudStart);

            foreach (var page in pages.OrderBy(o => o.Name))
            {
                cloudHtml.Append(TwTagCloudBuilder.Pill($"{basePath}/{page.Navigation}", System.Net.WebUtility.HtmlEncode(page.Name),
                    TwTagCloudBuilder.GetTierClass((double)page.Score, minScore, maxScore)));
            }

            cloudHtml.Append(TwTagCloudBuilder.CloudEnd);

            return cloudHtml.ToString();
        }
    }
}
