using System.ComponentModel;
using System.Text.Json.Serialization;

namespace TightWiki.Library.Api
{
    /// <summary>
    /// The source hash to set on one page.
    /// </summary>
    public class ApiSourceHash
    {
        [JsonRequired, Description("The navigation of the page.")]
        public string Navigation { get; set; } = string.Empty;

        [JsonRequired, Description("The current revision of the page, that was compared with the source.")]
        public int Revision { get; set; }

        [JsonRequired, Description("The source hash, empty to remove it.")]
        public string? SourceHash { get; set; }
    }
}
