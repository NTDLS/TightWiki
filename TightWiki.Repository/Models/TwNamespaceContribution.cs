namespace TightWiki.Repository.Models
{
    /// <summary>
    /// The contributions of a single user within one namespace. An empty namespace means pages without a namespace.
    /// </summary>
    public class TwNamespaceContribution
    {
        public string Namespace { get; set; } = string.Empty;
        public int PagesCreated { get; set; }
        public int PagesContributedTo { get; set; }
    }
}
