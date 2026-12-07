namespace TightWiki.Repository.Models
{
    /// <summary>
    /// The contributions of the members of one role. A user in several roles is counted in each of them.
    /// </summary>
    public class TwRoleContribution
    {
        public int RoleId { get; set; }
        public string RoleName { get; set; } = string.Empty;
        public int Members { get; set; }
        public int ActiveMembers { get; set; }
        public int Edits { get; set; }
        public int PagesCreated { get; set; }

        public double EditsPerActiveMember => ActiveMembers == 0 ? 0 : (double)Edits / ActiveMembers;
    }
}
