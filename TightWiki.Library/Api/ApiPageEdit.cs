using System.ComponentModel;
using System.Text.Json.Serialization;

namespace TightWiki.Library.Api
{
    /// <summary>
    /// Replaces one piece of the body of a page.
    /// </summary>
    public class ApiPageEdit
    {
        [JsonRequired, Description("The text to replace. It must occur exactly once in the body, include enough around it to make it unique.")]
        public string? OldText { get; set; }

        [JsonRequired, Description("The text to put in its place, empty to remove the old text.")]
        public string? NewText { get; set; }
    }
}
