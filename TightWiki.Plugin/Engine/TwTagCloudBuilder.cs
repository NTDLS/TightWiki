using System.Text;
using TightWiki.Plugin.Interfaces.Repository;

namespace TightWiki.Plugin.Engine
{
    /// <summary>
    /// Provides functionality to generate an HTML tag cloud for tags associated with a specified seed tag.
    /// The font size of each tag is determined by its relevance score, allowing for a visual
    /// representation of the importance of each page in the search results.
    /// </summary>
    public static class TwTagCloudBuilder
    {
        /// <summary>
        /// Provides functionality to generate an HTML tag cloud for tags associated with a specified seed tag.
        /// The font size of each tag is determined by its relevance score, allowing for a visual
        /// representation of the importance of each page in the search results.
        /// </summary>
        public static async Task<string> Build(ITwPageRepository pageRepository, string basePath, string seedTag, int? maxCount)
            => await Build(pageRepository, basePath, seedTag, maxCount, null);

        /// <summary>
        /// Builds the cloud of the tags that appear together with <paramref name="seedTag"/>, or of all tags when it is
        /// empty. When <paramref name="namespaceName"/> is given, only the pages of that namespace are counted.
        /// </summary>
        public static async Task<string> Build(ITwPageRepository pageRepository, string basePath, string? seedTag, int? maxCount, string? namespaceName)
        {
            var tags = (await pageRepository.GetAssociatedTags(seedTag, namespaceName))
                .OrderByDescending(o => o.PageCount)
                .ToList();

            if (maxCount > 0)
            {
                tags = tags.Take(maxCount.Value).ToList();
            }

            if (tags.Count == 0)
            {
                return string.Empty;
            }

            int maxPageCount = tags.Max(o => o.PageCount);
            int minPageCount = tags.Min(o => o.PageCount);

            tags = tags.OrderBy(o => o.Tag).ToList();

            var html = new StringBuilder();

            html.Append(CloudStart);

            foreach (var tag in tags)
            {
                var encodedTag = System.Net.WebUtility.HtmlEncode(tag.Tag);
                var url = $"{basePath}/Tags/Browse/{TwNamespaceNavigation.CleanAndValidate(tag.Tag)}";

                string tierClass = GetTierClass(tag.PageCount, minPageCount, maxPageCount);

                html.Append(Pill(url, encodedTag, tierClass));
            }

            html.Append(CloudEnd);

            return html.ToString();
        }

        /// <summary>The markup shared by the tag cloud and the search cloud.</summary>
        internal const string CloudStart = "<div class=\"text-center lh-sm\">";
        internal const string CloudEnd = "</div>";

        internal static string Pill(string url, string encodedText, string tierClass)
            => $"<a href=\"{url}\" class=\"badge rounded-pill  border text-decoration-none text-reset me-1 mb-1 {tierClass}\">{encodedText}</a>";

        /// <summary>The size of an item by where its weight falls between the lowest and highest of the cloud.</summary>
        internal static string GetTierClass(double weight, double minWeight, double maxWeight)
        {
            if (maxWeight <= minWeight)
            {
                return "fs-6";
            }

            double normalized = (weight - minWeight) / (maxWeight - minWeight);

            return normalized switch
            {
                >= 0.85 => "fs-4 fw-semibold px-3 py-2",
                >= 0.65 => "fs-5 fw-semibold px-3 py-2",
                >= 0.45 => "fs-6 fw-semibold px-2 py-1",
                >= 0.25 => "fs-6 px-2 py-1",
                _ => "small px-2 py-1"
            };
        }
    }
}