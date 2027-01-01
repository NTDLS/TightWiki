using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using NTDLS.Helpers;
using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Security.Claims;
using TightWiki.Library;
using TightWiki.Pages;
using TightWiki.Plugin;
using TightWiki.Plugin.Interfaces;
using TightWiki.Plugin.Interfaces.Repository;
using TightWiki.Plugin.Library;
using static TightWiki.Plugin.TwConstants;

namespace TightWiki.Areas.Identity.Pages.Account
{
    public class ExternalLoginSupplementalInputModel
    {
        public List<TimeZoneItem> TimeZones { get; set; } = new();
        public List<CountryItem> Countries { get; set; } = new();
        public List<LanguageItem> Languages { get; set; } = new();


        [Display(Name = "Display Name")]
        [Required]
        public string AccountName { get; set; } = string.Empty;

        [Display(Name = "First Name")]
        public string? FirstName { get; set; }

        [Display(Name = "Last Name")]
        public string? LastName { get; set; } = string.Empty;

        [Display(Name = "Time-Zone")]
        [Required]
        public string TimeZone { get; set; } = string.Empty;

        [Display(Name = "Country")]
        [Required]
        public string Country { get; set; } = string.Empty;

        [Display(Name = "Language")]
        [Required]
        public string Language { get; set; } = string.Empty;

        public bool AcceptTerms { get; set; }
    }


    public class ExternalLoginSupplementalModel : TwPageModel
    {
        [BindProperty]
        public string? ReturnUrl { get; set; }

        /// <summary>Shown by the login page after a redirect.</summary>
        [TempData]
        public new string? ErrorMessage { get; set; }

        private UserManager<IdentityUser> _userManager;
        private readonly ILogger<ITwEngine> _logger;
        private readonly ITwSharedLocalizationText _localizer;
        private readonly ITwConfigurationRepository _configurationRepository;
        private readonly ITwUsersRepository _usersRepository;
        private readonly SignupNotificationService _signupNotificationService;

        public ExternalLoginSupplementalModel(
                ILogger<ITwEngine> logger,
                SignInManager<IdentityUser> signInManager,
                UserManager<IdentityUser> userManager,
                IUserStore<IdentityUser> userStore,
                ITwSharedLocalizationText localizer,
                TwConfiguration wikiConfiguration,
                ITwConfigurationRepository configurationRepository,
                ITwUsersRepository usersRepository,
                SignupNotificationService signupNotificationService,
                ITwDatabaseManager databaseManager
            )
            : base(logger, signInManager, localizer, wikiConfiguration, databaseManager)
        {
            _logger = logger;
            _userManager = userManager;
            _localizer = localizer;
            _configurationRepository = configurationRepository;
            _usersRepository = usersRepository;
            _signupNotificationService = signupNotificationService;
        }

        [BindProperty]
        public ExternalLoginSupplementalInputModel Input { get; set; } = new ExternalLoginSupplementalInputModel();

        public async Task<IActionResult> OnGet()
        {
            try
            {
                ReturnUrl = WebUtility.UrlDecode(ReturnUrl ?? $"{WikiConfiguration.BasePath}/");

                if (WikiConfiguration.AllowSignup != true)
                {
                    return Redirect($"{WikiConfiguration.BasePath}/Identity/Account/RegistrationIsNotAllowed");
                }

                await PopulateDefaults();
            }
            catch (Exception ex)
            {
                _logger.LogError("Exception: {Message}", ex.Message);
            }
            return Page();
        }

        private async Task PopulateDefaults()
        {
            Input.TimeZones = TimeZoneItem.GetAll();
            Input.Countries = CountryItem.GetAll();
            Input.Languages = LanguageItem.GetAll();

            var membershipConfig = await _configurationRepository.GetConfigurationEntryValuesByGroupName(TwConfigGroup.Membership);

            if (string.IsNullOrEmpty(Input.TimeZone))
                Input.TimeZone = membershipConfig.Value<string>("Default TimeZone").EnsureNotNull();

            if (string.IsNullOrEmpty(Input.Country))
                Input.Country = membershipConfig.Value<string>("Default Country").EnsureNotNull();

            if (string.IsNullOrEmpty(Input.Language))
                Input.Language = membershipConfig.Value<string>("Default Language").EnsureNotNull();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            try
            {
                ReturnUrl = WebUtility.UrlDecode(ReturnUrl ?? $"{WikiConfiguration.BasePath}/");

                if (WikiConfiguration.AllowSignup != true)
                {
                    return Redirect($"{WikiConfiguration.BasePath}/Identity/Account/RegistrationIsNotAllowed");
                }

                await PopulateDefaults();

                var info = await SignInManager.GetExternalLoginInfoAsync();

                //The user who already finished signing up (such as by submitting the form twice) only needs to be signed in.
                var user = info == null
                    ? await _userManager.GetUserAsync(User)
                    : await _userManager.FindByLoginAsync(info.LoginProvider, info.ProviderKey);

                if (user != null && await _usersRepository.GetBasicProfileByUserId(Guid.Parse(user.Id)) != null)
                {
                    await SignInManager.SignInAsync(user, isPersistent: false);
                    return Redirect(ReturnUrl);
                }

                if (info == null)
                {
                    await LogMissingExternalLogin();
                    ErrorMessage = Localize("Your sign-in with the external provider was lost. Please sign in again.");
                    return Redirect($"{WikiConfiguration.BasePath}/Identity/Account/Login?ReturnUrl={WebUtility.UrlEncode(ReturnUrl)}");
                }

                if (SignupTermsRequired && !Input.AcceptTerms)
                {
                    ModelState.AddModelError("Input.AcceptTerms", Localize("You must agree to the terms to sign up."));
                }

                if (!ModelState.IsValid)
                {
                    return Page();
                }

                if (string.IsNullOrWhiteSpace(Input.AccountName))
                {
                    ModelState.AddModelError("Input.AccountName", Localize("Display Name is required."));
                    return Page();
                }
                else if (await _usersRepository.DoesProfileAccountExist(TwNavigation.Clean(Input.AccountName)))
                {
                    ModelState.AddModelError("Input.AccountName", Localize("Display Name is already in use."));
                    return Page();
                }

                //A user without a profile is left over from a signup which did not finish, so it is completed rather than created again.
                if (user == null)
                {
                    var email = info.Principal.FindFirstValue(ClaimTypes.Email);
                    if (string.IsNullOrEmpty(email))
                    {
                        return NotifyOfError(Localize("The email address was not supplied by the external provider."));
                    }

                    user = new IdentityUser { UserName = email, Email = email };
                    var result = await _userManager.CreateAsync(user);
                    if (!result.Succeeded)
                    {
                        return NotifyOfError(Localize("An error occurred while creating the user."));
                    }

                    result = await _userManager.AddLoginAsync(user, info);
                    if (!result.Succeeded)
                    {
                        await _userManager.DeleteAsync(user);
                        return NotifyOfError(Localize("An error occurred while adding the login."));
                    }
                }

                var claimsToAdd = new List<Claim>
                {
                    new ("timezone", Input.TimeZone),
                    new (ClaimTypes.Country, Input.Country),
                    new ("language", Input.Language),
                    new ("firstname", Input.FirstName ?? ""),
                    new ("lastname", Input.LastName ?? ""),
                };

                if (SignupTermsRequired)
                {
                    claimsToAdd.Add(new Claim("termsaccepted", DateTime.UtcNow.ToString("o")));
                }

                await _usersRepository.UpsertUserClaims(_userManager, user, claimsToAdd);

                //The profile marks the signup as complete, so it is created after everything it does not depend on.
                var membershipConfig = await _configurationRepository.GetConfigurationEntryValuesByGroupName(TwConfigGroup.Membership);
                await _usersRepository.CreateProfile(Guid.Parse(user.Id), Input.AccountName);
                await _usersRepository.AddRoleMemberByname(Guid.Parse(user.Id), membershipConfig.Value<string>("Default Signup Role").EnsureNotNull());

                var userId = Guid.Parse(user.Id);
                _ = Task.Run(() => _signupNotificationService.NotifyAdministrators(userId));

                await SignInManager.SignInAsync(user, isPersistent: false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error completing an external signup: {Message}", ex.Message);
                return NotifyOfError(Localize("An error occurred while completing your signup."));
            }

            return Redirect(string.IsNullOrEmpty(ReturnUrl) ? $"{WikiConfiguration.BasePath}/" : ReturnUrl);
        }

        /// <summary>
        /// Records why the external sign in was not available, which is otherwise impossible to tell after the fact.
        /// </summary>
        private async Task LogMissingExternalLogin()
        {
            var cookieReceived = Request.Cookies.Keys.Any(o => o.StartsWith($".AspNetCore.{IdentityConstants.ExternalScheme}", StringComparison.Ordinal));
            var authentication = await HttpContext.AuthenticateAsync(IdentityConstants.ExternalScheme);

            _logger.LogError("External signup had no external login information. Cookie received: {CookieReceived}, failure: {Failure}",
                cookieReceived, authentication.Failure?.Message ?? "none");
        }
    }
}
