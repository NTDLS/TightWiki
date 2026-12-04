using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using NTDLS.Helpers;
using TightWiki.Plugin;
using TightWiki.Plugin.Interfaces;

namespace TightWiki.Controllers
{
    public class TwController<T>(
            ILogger<ITwEngine> logger,
            SignInManager<IdentityUser> signInManager,
            UserManager<IdentityUser> userManager,
            ITwSharedLocalizationText localizer,
            TwConfiguration wikiConfiguration,
            ITwDatabaseManager databaseManager
        )
        : Controller
    {
        public TwConfiguration WikiConfiguration { get; private set; } = wikiConfiguration;
        public ILogger<ITwEngine> Logger { get; private set; } = logger;
        public ITwSharedLocalizationText Localizer { get; private set; } = localizer;
        public ITwDatabaseManager DatabaseManager { get; private set; } = databaseManager;
        public TwSessionState SessionState { get; private set; } = new();

        public readonly SignInManager<IdentityUser> SignInManager = signInManager;
        public readonly UserManager<IdentityUser> UserManager = userManager;

        [NonAction]
        public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var sessionState = await SessionState.Hydrate(Logger, SignInManager, this, WikiConfiguration, DatabaseManager);
            ViewData["SessionState"] = sessionState;
            await next();
        }

        [NonAction]
        public override RedirectResult Redirect(string? url)
        {
            try
            {
                return base.Redirect(url.EnsureNotNull());
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error in Redirect to {Url}", url);
                throw;
            }
        }

        /// <summary>
        /// The largest image that is read into memory to be resized. Larger images are sent as they are.
        /// </summary>
        protected const long MaxImageProcessingSize = 64L * 1024 * 1024;

        /// <summary>
        /// Returns the content of an attachment. Content in the attachment storage is streamed from disk with range support,
        ///  so video can be seeked and downloads can be resumed without the file being read into memory. Attachments not
        ///  yet moved to the storage are sent from the content that was read from the database.
        /// </summary>
        [NonAction]
        protected ActionResult AttachmentContent(Plugin.Models.TwPageFileAttachment file)
        {
            var contentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType;

            //The browser must use the type we send rather than guess one from the content.
            Response.Headers["X-Content-Type-Options"] = "nosniff";

            //An uploaded HTML or SVG file opened directly would otherwise run its scripts as the wiki. The sandbox does not
            //  affect files shown in a page (img, video, audio), but it does stop the browser's PDF viewer and keeps the
            //  built-in player from loading a video or audio file opened on its own in a tab, so those are left out. They
            //  cannot run script, and nosniff stops the browser from treating them as anything else.
            if (!contentType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase)
                && !contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase)
                && !contentType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase))
            {
                Response.Headers["Content-Security-Policy"] = "sandbox";
            }

            var disposition = new Microsoft.Net.Http.Headers.ContentDispositionHeaderValue(IsShownInline(contentType) ? "inline" : "attachment");
            disposition.SetHttpFileName(string.IsNullOrWhiteSpace(file.Name) ? "attachment" : file.Name);
            Response.Headers.ContentDisposition = disposition.ToString();

            var path = DatabaseManager.AttachmentStorage.FindPath(file.Id, file.Revision);
            if (path != null)
            {
                return PhysicalFile(path, contentType, enableRangeProcessing: true);
            }
            return File(file.Data, contentType, enableRangeProcessing: true);
        }

        /// <summary>
        /// Returns the content of an attachment as bytes, from the attachment storage or, for attachments not yet moved there,
        ///  the content that was read from the database. Only for content that has to be in memory, such as an image to resize.
        /// </summary>
        [NonAction]
        protected async Task<byte[]> ReadAttachmentContent(Plugin.Models.TwPageFileAttachment file)
            => await DatabaseManager.AttachmentStorage.ReadAllBytesAsync(file.Id, file.Revision) ?? file.Data;

        /// <summary>
        /// Returns true if an image can be resized in memory: a raster image type that is not too large.
        /// </summary>
        [NonAction]
        protected static bool CanResizeImage(Plugin.Models.TwPageFileAttachment file)
            => file.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
            && !file.ContentType.Equals("image/x-icon", StringComparison.OrdinalIgnoreCase)
            && !file.ContentType.Equals("image/svg+xml", StringComparison.OrdinalIgnoreCase)
            && file.Size <= MaxImageProcessingSize;

        /// <summary>
        /// Files the browser shows itself. Everything else is downloaded.
        /// </summary>
        private static bool IsShownInline(string contentType)
            => (contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase) && !contentType.Equals("image/svg+xml", StringComparison.OrdinalIgnoreCase))
            || contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase)
            || contentType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase)
            || contentType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase)
            || contentType.Equals("text/plain", StringComparison.OrdinalIgnoreCase);

        [NonAction]
        protected V? GetQueryValue<V>(string key)
        {
            try
            {
                if (Request.Query.TryGetValue(key, out var value) && !string.IsNullOrEmpty(value))
                {
                    return Converters.ConvertToNullable<V>(value);
                }
                return default;
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error getting query value for key {Key}", key);
                throw;
            }
        }

        [NonAction]
        protected V GetQueryValue<V>(string key, V defaultValue)
        {
            try
            {
                if (Request.Query.TryGetValue(key, out var value) && !string.IsNullOrEmpty(value))
                {
                    return Converters.ConvertToNullable<V>(value) ?? defaultValue;
                }
                return defaultValue;
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error getting query value for key {Key} with default value {DefaultValue}", key, defaultValue);
                throw;
            }
        }

        [NonAction]
        protected string? GetFormValue(string key)
        {
            try
            {
                return Request.Form[key];
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error getting form value for key {Key}", key);
                throw;
            }
        }

        [NonAction]
        protected string GetFormValue(string key, string defaultValue)
        {
            try
            {
                return (string?)Request.Form[key] ?? defaultValue;
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error getting form value for key {Key} with default value {DefaultValue}", key, defaultValue);
                throw;
            }
        }

        [NonAction]
        protected int GetFormValue(string key, int defaultValue)
        {
            try
            {
                return int.Parse(GetFormValue(key, defaultValue.ToString()));
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error getting form value for key {Key} with default int value {DefaultValue}", key, defaultValue);
                throw;
            }
        }

        [NonAction]
        protected string Localize(string key)
        {
            try
            {
                return Localizer[key].Value;
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error localizing key {Key}", key);
                throw;
            }
        }

        [NonAction]
        protected string Localize(string key, params object?[] objs)
        {
            try
            {
                return string.Format(Localizer[key].Value, objs);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error localizing key {Key} with parameters {Parameters}", key, objs);
                throw;
            }
        }

        /// <summary>
        /// Displays the successMessage unless the errorMessage is present.
        /// </summary>
        protected RedirectResult NotifyOf(string successMessage, string errorMessage, string redirectUrl)
        {
            try
            {
                return Redirect(TwNotifyUrl.Build(WikiConfiguration.BasePath, success: successMessage, error: errorMessage, redirectUrl: $"{WikiConfiguration.BasePath}{redirectUrl}", redirectTimeout: 5));
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error notifying of success message {SuccessMessage} and error message {ErrorMessage} with redirect URL {RedirectUrl}", successMessage, errorMessage, redirectUrl);
                throw;
            }
        }

        protected RedirectResult NotifyOfSuccess(string message, string redirectUrl)
        {
            try
            {
                return Redirect(TwNotifyUrl.Build(WikiConfiguration.BasePath, success: message, redirectUrl: $"{WikiConfiguration.BasePath}{redirectUrl}", redirectTimeout: 5));
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error notifying of success message {Message} with redirect URL {RedirectUrl}", message, redirectUrl);
                throw;
            }
        }

        protected RedirectResult NotifyOfWarning(string message, string redirectUrl)
        {
            try
            {
                return Redirect(TwNotifyUrl.Build(WikiConfiguration.BasePath, warning: message, redirectUrl: $"{WikiConfiguration.BasePath}{redirectUrl}",
                    loginReturnUrl: TwNotifyUrl.LoginReturnUrlFor(HttpContext, WikiConfiguration.BasePath)));
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error notifying of warning message {Message} with redirect URL {RedirectUrl}", message, redirectUrl);
                throw;
            }
        }

        protected RedirectResult NotifyOfError(string message, string redirectUrl)
        {
            try
            {
                return Redirect(TwNotifyUrl.Build(WikiConfiguration.BasePath, error: message, redirectUrl: $"{WikiConfiguration.BasePath}{redirectUrl}",
                    loginReturnUrl: TwNotifyUrl.LoginReturnUrlFor(HttpContext, WikiConfiguration.BasePath)));
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error notifying of error message {Message} with redirect URL {RedirectUrl}", message, redirectUrl);
                throw;
            }
        }

        protected RedirectResult NotifyOfSuccess(string message)
        {
            try
            {
                return Redirect(TwNotifyUrl.Build(WikiConfiguration.BasePath, success: message));
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error notifying of success message {Message}", message);
                throw;
            }
        }

        protected RedirectResult NotifyOfWarning(string message)
        {
            try
            {
                return Redirect(TwNotifyUrl.Build(WikiConfiguration.BasePath, warning: message,
                    loginReturnUrl: TwNotifyUrl.LoginReturnUrlFor(HttpContext, WikiConfiguration.BasePath)));
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error notifying of warning message {Message}", message);
                throw;
            }
        }

        protected RedirectResult NotifyOfError(string message)
        {
            try
            {
                return Redirect(TwNotifyUrl.Build(WikiConfiguration.BasePath, error: message,
                    loginReturnUrl: TwNotifyUrl.LoginReturnUrlFor(HttpContext, WikiConfiguration.BasePath)));
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error notifying of error message {Message}", message);
                throw;
            }
        }
    }
}
