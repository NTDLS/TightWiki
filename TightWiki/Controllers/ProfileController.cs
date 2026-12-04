using ImageMagick;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using NTDLS.Helpers;
using System.Security.Claims;
using TightWiki.Library;
using TightWiki.Library.Caching;
using TightWiki.Library.Security;
using TightWiki.Plugin;
using TightWiki.Plugin.Interfaces;
using TightWiki.Plugin.Interfaces.Repository;
using TightWiki.Plugin.Library;
using TightWiki.Plugin.Models;
using TightWiki.Repository;
using TightWiki.Repository.Helpers;
using TightWiki.Repository.Models;
using TightWiki.ViewModels.Profile;
using TightWiki.ViewModels.Utility;
using static TightWiki.Library.ImagesUtility;
using static TightWiki.Plugin.TwConstants;

namespace TightWiki.Controllers
{
    [Route("[controller]")]
    public class ProfileController(
            ILogger<ITwEngine> logger,
            ITwConfigurationRepository configurationRepository,
            ITwPageRepository pageRepository,
            ITwEngine tightEngine,
            ITwSharedLocalizationText localizer,
            ITwUsersRepository usersRepository,
            IWebHostEnvironment environment,
            SignInManager<IdentityUser> signInManager,
            TwConfiguration wikiConfiguration,
            UserManager<IdentityUser> userManager,
            ITwDatabaseManager databaseManager,
            ApiTokenRepository apiTokenRepository,
            ContributionRepository contributionRepository
        )
        : TwController<ProfileController>(logger, signInManager, userManager, localizer, wikiConfiguration, databaseManager)
    {
        #region User Profile.

        /// <summary>
        /// //Gets a users avatar.
        /// </summary>
        [AllowAnonymous]
        [HttpGet]
        [HttpGet("{userAccountName}/Avatar")]
        public async Task<ActionResult> Avatar(string userAccountName)
        {
            try
            {
                //TODO: Do we need to check permissions here?
                //SessionState.RequireViewPermission();
                SessionState.Page.Name = Localize("Avatar");

                string givenScale = Request.Query["Scale"].ToString().ToString().DefaultWhenNullOrEmpty("100");
                string givenMax = Request.Query["max"].ToString().DefaultWhenNullOrEmpty("512");
                string? givenExact = Request.Query["exact"];

                TwProfileAvatar? avatar;
                if (WikiConfiguration.EnablePublicProfiles)
                {
                    avatar = await usersRepository.GetProfileAvatarByNavigation(TwNamespaceNavigation.CleanAndValidate(userAccountName)) ?? new TwProfileAvatar();
                }
                else
                {
                    avatar = new TwProfileAvatar();
                }

                if (avatar.Bytes == null || avatar.Bytes.Length == 0)
                {
                    //Load the default avatar.
                    var filePath = Path.Combine(environment.WebRootPath, "Avatar.png");
                    var image = new MagickImage(filePath);
                    using var ms = new MemoryStream();
                    image.Write(ms, MagickFormat.Png);
                    avatar.ContentType = "image/png";
                    avatar.Bytes = ms.ToArray();
                }

                if (avatar.Bytes != null && avatar.Bytes.Length > 0)
                {
                    if (avatar.ContentType == "image/x-icon")
                    {
                        //We do not handle the resizing of icon file. Maybe later....
                        return File(avatar.Bytes, avatar.ContentType);
                    }

                    var img = new MagickImage(new MemoryStream(avatar.Bytes));

                    int width = (int)img.Width;
                    int height = (int)img.Height;

                    int parsedScale = int.Parse(givenScale);
                    int parsedMax = int.Parse(givenMax);

                    if (string.IsNullOrEmpty(givenExact) == false)
                    {
                        int parsedExact = int.Parse(givenExact);
                        if (parsedExact > 1024)
                        {
                            parsedExact = 1024;
                        }
                        else if (parsedExact < 16)
                        {
                            parsedExact = 16;
                        }

                        int diff = (int)img.Width - parsedExact;
                        width = (int)(img.Width - diff);
                        height = (int)(img.Height - diff);

                        //Adjusting by a ratio (and especially after applying additional scaling) may have caused one
                        //  dimension to become very small (or even negative). So here we will check the height and width
                        //  to ensure they are both at least n pixels and adjust both dimensions.
                        if (height < 16)
                        {
                            int difference = 16 - height;
                            height += difference;
                            width += difference;
                        }
                        if (width < 16)
                        {
                            int difference = 16 - width;
                            height += difference;
                            width += difference;
                        }
                    }
                    else if (parsedMax != 0 && ((int)img.Width > parsedMax || (int)img.Height > parsedMax))
                    {
                        int diff = (int)img.Width - parsedMax;
                        width = (int)(img.Width - diff);
                        height = (int)(img.Height - diff);

                        //Adjusting by a ratio (and especially after applying additional scaling) may have caused one
                        //  dimension to become very small (or even negative). So here we will check the height and width
                        //  to ensure they are both at least n pixels and adjust both dimensions.
                        if (height < 16)
                        {
                            int difference = 16 - height;
                            height += difference;
                            width += difference;
                        }
                        if (width < 16)
                        {
                            int difference = 16 - width;
                            height += difference;
                            width += difference;
                        }
                    }
                    else if (parsedScale != 100)
                    {
                        width = (int)(img.Width * (parsedScale / 100.0));
                        height = (int)(img.Height * (parsedScale / 100.0));

                        //Adjusting by a ratio (and especially after applying additional scaling) may have caused one
                        //  dimension to become very small (or even negative). So here we will check the height and width
                        //  to ensure they are both at least n pixels and adjust both dimensions.
                        if (height < 16)
                        {
                            int difference = 16 - height;
                            height += difference;
                            width += difference;
                        }
                        if (width < 16)
                        {
                            int difference = 16 - width;
                            height += difference;
                            width += difference;
                        }
                    }
                    else
                    {
                        return File(avatar.Bytes, avatar.ContentType);
                    }

                    if (avatar.ContentType.Equals("image/gif", StringComparison.InvariantCultureIgnoreCase))
                    {
                        var resized = ResizeGifImage(avatar.Bytes, width, height);
                        return File(resized, "image/gif");
                    }
                    else
                    {
                        using var image = ResizeImage(img, (uint)width, (uint)height);
                        using var ms = new MemoryStream();
                        string contentType = BestEffortConvertImage(image, ms, avatar.ContentType);
                        return File(ms.ToArray(), contentType);
                    }
                }
                else
                {
                    return NotFound();
                }
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error retrieving avatar for user {UserAccountName}", userAccountName);
                throw;
            }
        }

        /// <summary>
        /// Get user profile.
        /// </summary>
        [AllowAnonymous]
        [HttpGet("{userAccountName}/Public")]
        public async Task<ActionResult> Public(string userAccountName)
        {
            try
            {
                SessionState.Page.Name = Localize("Public Profile");

                userAccountName = TwNamespaceNavigation.CleanAndValidate(userAccountName);

                if (!WikiConfiguration.EnablePublicProfiles)
                {
                    return View(new PublicViewModel
                    {
                        ErrorMessage = Localize("Public profiles are disabled.")
                    });
                }

                var accountProfile = await usersRepository.GetAccountProfileByNavigation(userAccountName);
                if (accountProfile == null)
                {
                    return View(new PublicViewModel
                    {
                        ErrorMessage = Localize("The specified user was not found.")
                    });
                }

                var model = new PublicViewModel()
                {
                    AccountName = accountProfile.AccountName,
                    Navigation = accountProfile.Navigation,
                    Id = accountProfile.UserId,
                    TimeZone = accountProfile.TimeZone,
                    Language = accountProfile.Language,
                    Country = accountProfile.Country,
                    Biography = (await tightEngine.TransformLite(Localizer, SessionState, accountProfile.Biography ?? string.Empty)).HtmlResult,
                    Avatar = accountProfile.Avatar
                };

                var now = DateTime.UtcNow;
                var contributions = await contributionRepository.GetContributionSummaryByUserId(accountProfile.UserId);

                model.JoinedDate = SessionState.LocalizeDateTime(accountProfile.CreatedDate);
                model.JoinedAge = Utility.GetRelativeAge(accountProfile.CreatedDate, now, Localizer);
                model.TotalRevisions = contributions?.TotalRevisions ?? 0;
                model.PagesCreated = contributions?.PagesCreated ?? 0;
                if (contributions?.LastEditDate != null)
                {
                    model.LastEditDate = SessionState.LocalizeDateTime(contributions.LastEditDate.Value);
                    model.LastEditAge = Utility.GetRelativeAge(contributions.LastEditDate.Value, now, Localizer);
                }

                var editDays = await contributionRepository.GetEditsPerDayByUserId(accountProfile.UserId);
                var dayList = new List<DateTime>();
                foreach (var day in editDays)
                {
                    dayList.Add(day.Date);
                }
                var streaks = ContributionCalculator.GetStreaks(dayList, now.Date);
                model.ActiveDays = editDays.Count;
                model.LongestStreak = streaks.Longest;
                model.CurrentStreak = streaks.Current;
                if (editDays.Count > 0)
                {
                    model.FirstEditDate = editDays[0].Date;
                    model.FirstEditAge = Utility.GetRelativeAge(editDays[0].Date, now, Localizer);
                }

                model.HeatmapFirstDay = now.Date.AddYears(-1).AddDays(1);
                foreach (var day in ContributionCalculator.FillMissingDays(editDays, model.HeatmapFirstDay, now.Date))
                {
                    model.HeatmapValues.Add(day.Count);
                    model.HeatmapTotal += day.Count;
                }
                model.MonthlyEdits = ContributionCalculator.FillMissingMonths(editDays, now.Date, 24);
                foreach (var month in model.MonthlyEdits)
                {
                    model.MonthlyTotal += month.Count;
                }

                model.MostEditedPages = await contributionRepository.GetMostEditedPagesByUserId(accountProfile.UserId);
                model.ViewsOfCreatedPages = await contributionRepository.GetViewsOfCreatedPagesByUserId(accountProfile.UserId);
                model.NamespaceContributions = await contributionRepository.GetContributionsByNamespaceByUserId(accountProfile.UserId);
                foreach (var item in model.NamespaceContributions)
                {
                    model.NamespaceMaxPagesContributedTo = Math.Max(model.NamespaceMaxPagesContributedTo, item.PagesContributedTo);
                }
                model.CanViewLeaderboard = await CanViewLeaderboard();

                model.RecentlyModified = (await pageRepository.GetTopRecentlyModifiedPagesInfoByUserId(accountProfile.UserId, WikiConfiguration.DefaultProfileRecentlyModifiedCount))
                    .OrderByDescending(o => o.ModifiedDate).ThenBy(o => o.Name).ToList();

                foreach (var item in model.RecentlyModified)
                {
                    var thisRev = await pageRepository.GetPageRevisionByNavigation(item.Navigation, item.Revision);
                    var prevRev = await pageRepository.GetPageRevisionByNavigation(item.Navigation, item.Revision - 1);
                    item.ChangeAnalysis = TwDifferentiator.GetComparisonSummary(thisRev?.Body ?? "", prevRev?.Body ?? "");
                }

                return View(model);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error retrieving public profile for user {UserAccountName}", userAccountName);
                throw;
            }
        }

        /// <summary>
        /// Gets the contribution leaderboard. Who may see it is set by the "Leaderboard Visibility" configuration entry.
        /// </summary>
        [AllowAnonymous]
        [HttpGet("Leaderboard")]
        public async Task<ActionResult> Leaderboard()
        {
            try
            {
                if (!await CanViewLeaderboard())
                {
                    //For an anonymous visitor the notification also offers to log in and return here.
                    return NotifyOfError(Localize("You are not authorized"), "/");
                }
                SessionState.Page.Name = Localize("Leaderboard");

                var pageNumber = Math.Max(GetQueryValue("page", 1), 1);
                var orderBy = GetQueryValue<string>("OrderBy");
                var orderByDirection = GetQueryValue<string>("OrderByDirection");

                var model = new LeaderboardViewModel()
                {
                    Entries = await contributionRepository.GetContributionLeaderboardPaged(pageNumber, orderBy, orderByDirection),
                    LinkToProfiles = WikiConfiguration.EnablePublicProfiles,
                    Trends = await contributionRepository.GetWikiTrends()
                };

                foreach (var day in model.Trends.DailyEdits)
                {
                    model.HeatmapValues.Add(day.Count);
                    model.HeatmapTotal += day.Count;
                }
                if (model.Trends.TopNamespaces.Count > 0)
                {
                    //The namespaces are ordered by the edits, so the first one has the most.
                    model.MaxNamespaceEdits = model.Trends.TopNamespaces[0].Edits;
                }

                var firstEntry = model.Entries.FirstOrDefault();
                if (firstEntry != null)
                {
                    model.PaginationPageCount = firstEntry.PaginationPageCount;
                    model.FirstRank = ((pageNumber - 1) * firstEntry.PaginationPageSize) + 1;
                }

                return View(model);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error retrieving the contribution leaderboard.");
                throw;
            }
        }

        /// <summary>
        /// Returns true if the current visitor may see the leaderboard, according to the "Leaderboard Visibility" configuration entry.
        /// </summary>
        [NonAction]
        private async Task<bool> CanViewLeaderboard()
        {
            var configuredValue = await configurationRepository.Get<string>(TwConfigGroup.Functionality, "Leaderboard Visibility", nameof(TwRoles.Administrator));

            //The roles only matter when the configured level is one of the built-in roles below Administrator.
            var requiredLevel = LeaderboardVisibility.Normalize(configuredValue);
            bool needsRoles = requiredLevel == nameof(TwRoles.Member) || requiredLevel == nameof(TwRoles.Contributor) || requiredLevel == nameof(TwRoles.Moderator);

            var builtInRoleNames = new List<string>();
            if (needsRoles && SessionState.IsAuthenticated && !SessionState.IsAdministrator)
            {
                var userId = SessionState.Profile.EnsureNotNull().UserId;
                string[] roleNames = [nameof(TwRoles.Member), nameof(TwRoles.Contributor), nameof(TwRoles.Moderator)];
                foreach (var roleName in roleNames)
                {
                    var role = await usersRepository.GetRoleByName(roleName);
                    if (await usersRepository.IsAccountAMemberOfRole(userId, role.Id))
                    {
                        builtInRoleNames.Add(roleName);
                    }
                }
            }

            return LeaderboardVisibility.IsVisibleTo(configuredValue, SessionState.IsAuthenticated, SessionState.IsAdministrator, builtInRoleNames);
        }

        /// <summary>
        /// Get user profile.
        /// </summary>
        [Authorize]
        [HttpGet]
        [HttpGet("My")]
        public async Task<ActionResult> My()
        {
            try
            {
                try
                {
                    await SessionState.RequireAuthorizedPermission();
                }
                catch (Exception ex)
                {
                    return NotifyOfError(ex.GetBaseException().Message, "/");
                }
                SessionState.Page.Name = Localize("My Profile");

                var model = new AccountProfileViewModel()
                {
                    AccountProfile = AccountProfileAccountViewModel.FromDataModel(
                         await usersRepository.GetAccountProfileByUserId(SessionState.Profile.EnsureNotNull().UserId)),

                    TimeZones = TimeZoneItem.GetAll(),
                    Countries = CountryItem.GetAll(),
                    Languages = LanguageItem.GetAll()
                };

                model.AccountProfile.CreatedDate = SessionState.LocalizeDateTime(model.AccountProfile.CreatedDate);
                model.AccountProfile.ModifiedDate = SessionState.LocalizeDateTime(model.AccountProfile.ModifiedDate);

                return View(model);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error retrieving profile for user {UserId}", SessionState.Profile?.UserId);
                throw;
            }
        }

        /// <summary>
        /// Save user profile.
        /// </summary>
        [Authorize]
        [HttpPost("My")]
        public async Task<ActionResult> My(AccountProfileViewModel model)
        {
            try
            {
                try
                {
                    await SessionState.RequireAuthorizedPermission();
                }
                catch (Exception ex)
                {
                    return NotifyOfError(ex.GetBaseException().Message, "/");
                }
                SessionState.Page.Name = Localize("My Profile");

                model.TimeZones = TimeZoneItem.GetAll();
                model.Countries = CountryItem.GetAll();
                model.Languages = LanguageItem.GetAll();

                //Get the UserId from the logged in context because we do not trust anything from the model.
                var userId = SessionState.Profile.EnsureNotNull().UserId;

                if (!ModelState.IsValid)
                {
                    return View(model);
                }

                var user = (await UserManager.FindByIdAsync(userId.ToString())).EnsureNotNull();

                var profile = await usersRepository.GetAccountProfileByUserId(userId);
                if (!profile.Navigation.Equals(model.AccountProfile.Navigation, StringComparison.InvariantCultureIgnoreCase))
                {
                    if (await usersRepository.DoesProfileAccountExist(model.AccountProfile.AccountName))
                    {
                        ModelState.AddModelError("Account.AccountName", Localize("Account name is already in use."));
                        return View(model);
                    }
                }

                model.AccountProfile.Navigation = TwNamespaceNavigation.CleanAndValidate(model.AccountProfile.AccountName.ToLowerInvariant());

                var file = Request.Form.Files["Avatar"];
                if (file != null && file.Length > 0)
                {
                    if (WikiConfiguration.AllowableImageTypes.Contains(file.ContentType.ToLowerInvariant()) == false)
                    {
                        model.ErrorMessage += Localize("Could not save the attached image, type not allowed.") + "\r\n";
                    }
                    else if (file.Length > WikiConfiguration.MaxAvatarFileSize)
                    {
                        model.ErrorMessage += Localize("Could not save the attached image, too large.") + "\r\n";
                    }
                    else
                    {
                        try
                        {
                            var imageBytes = Utility.ConvertHttpFileToBytes(file);
                            var image = ImagesUtility.CropImageToCenteredSquare(new MemoryStream(imageBytes));
                            await usersRepository.UpdateProfileAvatar(profile.UserId, image, "image/webp");
                        }
                        catch
                        {
                            ModelState.AddModelError("Account.Avatar", Localize("Could not save the attached image."));
                        }
                    }
                }

                profile.AccountName = model.AccountProfile.AccountName;
                profile.Navigation = TwNamespaceNavigation.CleanAndValidate(model.AccountProfile.AccountName);
                profile.Biography = model.AccountProfile.Biography;
                profile.ModifiedDate = DateTime.UtcNow;
                await usersRepository.UpdateProfile(profile);

                var claims = new List<Claim>
                    {
                        new ("timezone", model.AccountProfile.TimeZone),
                        new (ClaimTypes.Country, model.AccountProfile.Country),
                        new ("language", model.AccountProfile.Language),
                        new ("firstname", model.AccountProfile.FirstName ?? ""),
                        new ("lastname", model.AccountProfile.LastName ?? ""),
                    };
                await usersRepository.UpsertUserClaims(UserManager, user, claims);

                await SignInManager.RefreshSignInAsync(user);
                MemCache.ClearCategory(MemCacheKey.Build(MemCache.Category.User, [profile.Navigation]));
                MemCache.ClearCategory(MemCacheKey.Build(MemCache.Category.User, [profile.UserId]));

                await UpdateUserCultureCookie(userId);

                //Redirect so that the language is applied immediately.
                TempData["SuccessMessage"] = Localize("Your profile has been saved.");
                return LocalRedirect($"{WikiConfiguration.BasePath}/Profile/My");
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error saving profile for user {UserId}", SessionState.Profile?.UserId);
                throw;
            }
        }

        #endregion

        #region API Tokens.

        /// <summary>
        /// Lists the personal API tokens of the current user.
        /// </summary>
        [Authorize]
        [HttpGet("ApiTokens")]
        public async Task<ActionResult> ApiTokens()
        {
            try
            {
                if (!WikiConfiguration.EnableApi)
                {
                    return NotFound();
                }

                try
                {
                    await SessionState.RequireAuthorizedPermission();
                }
                catch (Exception ex)
                {
                    return NotifyOfError(ex.GetBaseException().Message, "/");
                }
                SessionState.Page.Name = Localize("API Tokens");

                return View(new ApiTokensViewModel
                {
                    Tokens = await GetLocalizedApiTokens(SessionState.Profile.EnsureNotNull().UserId)
                });
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error retrieving API tokens for user {UserId}", SessionState.Profile?.UserId);
                throw;
            }
        }

        /// <summary>
        /// Creates a personal API token. The token is returned only in the response to this request, never in a
        /// redirect, URL or TempData, and only its hash is stored.
        /// </summary>
        [Authorize]
        [ValidateAntiForgeryToken]
        //The page contains a token that must not be kept by the browser or any proxy.
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        [HttpPost("ApiTokens")]
        public async Task<ActionResult> ApiTokens(ApiTokensViewModel model)
        {
            try
            {
                if (!WikiConfiguration.EnableApi)
                {
                    return NotFound();
                }

                try
                {
                    await SessionState.RequireAuthorizedPermission();
                }
                catch (Exception ex)
                {
                    return NotifyOfError(ex.GetBaseException().Message, "/");
                }
                SessionState.Page.Name = Localize("API Tokens");

                //Get the UserId from the logged in context because we do not trust anything from the model.
                var userId = SessionState.Profile.EnsureNotNull().UserId;

                model.NewToken = null;
                if (ModelState.IsValid)
                {
                    var token = ApiTokenUtility.GenerateToken();
                    await apiTokenRepository.InsertApiToken(userId, model.Name.Trim(), ApiTokenUtility.HashToken(token));

                    model.NewToken = token;
                    model.Name = string.Empty;
                    ModelState.Clear();
                }

                model.Tokens = await GetLocalizedApiTokens(userId);

                return View(model);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error creating API token for user {UserId}", SessionState.Profile?.UserId);
                throw;
            }
        }

        /// <summary>
        /// Revokes one of the personal API tokens of the current user.
        /// </summary>
        [Authorize]
        [ValidateAntiForgeryToken]
        [HttpPost("ApiTokens/Revoke")]
        public async Task<ActionResult> RevokeApiToken(int tokenId)
        {
            try
            {
                if (!WikiConfiguration.EnableApi)
                {
                    return NotFound();
                }

                try
                {
                    await SessionState.RequireAuthorizedPermission();
                }
                catch (Exception ex)
                {
                    return NotifyOfError(ex.GetBaseException().Message, "/");
                }

                //Get the UserId from the logged in context because we do not trust anything from the form.
                var userId = SessionState.Profile.EnsureNotNull().UserId;

                await apiTokenRepository.DeleteApiTokenByIdAndUserId(tokenId, userId);

                return NotifyOfSuccess(Localize("The API token has been revoked."), "/Profile/ApiTokens");
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error revoking API token {TokenId} for user {UserId}", tokenId, SessionState.Profile?.UserId);
                throw;
            }
        }

        [NonAction]
        private async Task<List<TwApiToken>> GetLocalizedApiTokens(Guid userId)
        {
            var tokens = await apiTokenRepository.GetApiTokensByUserId(userId);
            foreach (var token in tokens)
            {
                token.CreatedDate = SessionState.LocalizeDateTime(token.CreatedDate);
            }
            return tokens;
        }

        #endregion

        #region Delete.

        /// <summary>
        /// User is deleting their own profile.
        /// </summary>
        [Authorize]
        [HttpPost("Delete")]
        public async Task<ActionResult> DeleteAccount(ConfirmActionViewModel model)
        {
            try
            {
                await SessionState.RequireAuthorizedPermission();
            }
            catch (Exception ex)
            {
                return NotifyOfError(ex.GetBaseException().Message, "/");
            }
            var profile = await usersRepository.GetBasicProfileByUserId(SessionState.Profile.EnsureNotNull().UserId);

            if (model.UserSelection == true && profile != null)
            {
                var user = await UserManager.FindByIdAsync(profile.UserId.ToString());
                if (user == null)
                {
                    return NotFound("User not found.");
                }

                var result = await UserManager.DeleteAsync(user);
                if (!result.Succeeded)
                {
                    throw new Exception(string.Join("<br />\r\n", result.Errors.Select(o => o.Description)));
                }

                await SignInManager.SignOutAsync();

                await apiTokenRepository.DeleteApiTokensByUserId(profile.UserId);
                await usersRepository.AnonymizeProfile(profile.UserId);
                MemCache.ClearCategory(MemCacheKey.Build(MemCache.Category.User, [profile.Navigation]));

                await HttpContext.SignOutAsync(); //Do we still need this??
                return NotifyOfSuccess(Localize("Your account has been deleted."), $"/Profile/Deleted");
            }

            return Redirect($"{WikiConfiguration.BasePath}{model.NoRedirectURL}");
        }

        /// <summary>
        /// User is deleting their own profile.
        /// </summary>
        [Authorize]
        [HttpGet("Deleted")]
        public async Task<ActionResult> Deleted()
        {
            var model = new DeletedAccountViewModel()
            {
            };
            return View(model);
        }

        #endregion

        [NonAction]
        private async Task UpdateUserCultureCookie(Guid userId)
        {

            try
            {
                var profile = await usersRepository.GetBasicProfileByUserId(userId);
                if (profile != null)
                {
                    Response.Cookies.Append(CookieRequestCultureProvider.DefaultCookieName,
                            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(profile.Language)),
                        new CookieOptions
                        {
                            Expires = DateTimeOffset.UtcNow.AddYears(1),
                            IsEssential = true,
                            SameSite = SameSiteMode.Lax,
                            Secure = true,
                            HttpOnly = false
                        }
                    );
                }
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error updating user culture cookie");
            }
        }
    }
}
