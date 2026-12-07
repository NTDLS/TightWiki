namespace TightWiki.Repository.Models
{
    /// <summary>
    /// The number of edits made within one namespace. An empty namespace means pages without a namespace.
    /// </summary>
    public class TwNamespaceEdits
    {
        public string Namespace { get; set; } = string.Empty;
        public int Edits { get; set; }
    }
}
