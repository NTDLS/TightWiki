namespace TightWiki.Library.Api
{
    /// <summary>
    /// The errors found when a page is rendered.
    /// </summary>
    public class ApiPageErrors
    {
        public string Name { get; set; } = string.Empty;
        public string Navigation { get; set; } = string.Empty;
        public int Revision { get; set; }

        /// <summary>Empty when the page renders without errors.</summary>
        public IReadOnlyList<string> Errors { get; set; } = [];
    }
}
