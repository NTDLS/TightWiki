namespace TightWiki.Repository.Models
{
    /// <summary>
    /// A page and how many revisions of it were made by a user.
    /// </summary>
    public class TwMostEditedPage
    {
        public string Name { get; set; } = string.Empty;
        public string Navigation { get; set; } = string.Empty;
        public int Revisions { get; set; }
    }
}
