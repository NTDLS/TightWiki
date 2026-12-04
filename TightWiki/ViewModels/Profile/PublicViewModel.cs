using Microsoft.AspNetCore.Mvc.ModelBinding;
using System.ComponentModel.DataAnnotations;
using TightWiki.Plugin.Models;
using TightWiki.Repository.Models;

namespace TightWiki.ViewModels.Profile
{
    public class PublicViewModel
        : TwViewModel
    {
        public string Navigation { get; set; } = string.Empty;
        public Guid Id { get; set; }

        [Display(Name = "Name")]
        public string AccountName { get; set; } = string.Empty;

        [Display(Name = "Personal Bio")]
        public string Biography { get; set; } = string.Empty;

        [Display(Name = "Avatar")]
        [BindNever]
        public byte[]? Avatar { get; set; }

        [Required]
        [Display(Name = "Country")]
        public string Country { get; set; } = string.Empty;

        [Required]
        [Display(Name = "Language")]
        public string Language { get; set; } = string.Empty;

        [Required]
        [Display(Name = "Time Zone")]
        public string TimeZone { get; set; } = string.Empty;

        public DateTime JoinedDate { get; set; }
        public string JoinedAge { get; set; } = string.Empty;
        public int TotalRevisions { get; set; }
        public int PagesCreated { get; set; }
        public DateTime? LastEditDate { get; set; }
        public string LastEditAge { get; set; } = string.Empty;
        public List<TwNamespaceContribution> NamespaceContributions { get; set; } = new();
        public bool CanViewLeaderboard { get; set; }

        public List<TwPageRevision> RecentlyModified { get; set; } = new();
    }
}
