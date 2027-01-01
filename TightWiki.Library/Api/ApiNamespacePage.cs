namespace TightWiki.Library.Api
{
    /// <summary>
    /// A page in the list of a namespace, with what is needed to tell whether it is out of date with its source.
    /// </summary>
    public class ApiNamespacePage : ApiPageSummary
    {
        public int Revision { get; set; }

        /// <summary>The source hash of the current revision, null when it has none.</summary>
        public string? SourceHash { get; set; }
    }
}
