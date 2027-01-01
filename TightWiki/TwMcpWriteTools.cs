using Microsoft.AspNetCore.Identity;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using NTDLS.Helpers;
using System.ComponentModel;
using TightWiki.Library;
using TightWiki.Library.Api;
using TightWiki.Plugin;
using TightWiki.Plugin.Interfaces;

namespace TightWiki
{
    /// <summary>
    /// The MCP tools that write. They are thin wrappers over <see cref="ApiWriteService"/>, so they follow the same rules as
    /// the writes of the /v1/ API: "Allow API Writes" must be enabled, an API token is required, a change summary is required
    /// and the revisions are marked with "[MCP] ". The tools are always listed, when writing is not enabled they return an error.
    /// </summary>
    [McpServerToolType]
    public class TwMcpWriteTools(
            IHttpContextAccessor httpContextAccessor,
            ILogger<ITwEngine> logger,
            ITwEngine tightEngine,
            ITwSharedLocalizationText localizer,
            SignInManager<IdentityUser> signInManager,
            TwConfiguration wikiConfiguration,
            ITwDatabaseManager databaseManager)
    {
        [McpServerTool(Name = "create_page"), Description("Creates a wiki page and returns it with the errors found when rendering it, fix those with update_page. A change summary is required. Use get_wiki_syntax_help for the markup syntax.")]
        public async Task<object> CreatePage(
            [Description("The name of the new page, for example \"Page\" or \"Namespace :: Page\".")] string name,
            [Description("The body of the page, as wiki markup.")] string body,
            [Description("A short summary of what has been changed. Required.")] string changeSummary,
            [Description("The description of the page.")] string? description = null,
            [Description("The source hash of the file the page was written from, stored with the saved revision and not shown in the page. A later save without it, also one made in the web UI, leaves the page without a hash, so give it with every save made from the file.")] string? sourceHash = null)
        {
            return await Save(async service =>
            {
                if (string.IsNullOrWhiteSpace(name))
                {
                    throw new McpException(Localize("The page name is required."));
                }

                return await service.CreatePage(name, body, description, changeSummary, sourceHash);
            });
        }

        [McpServerTool(Name = "update_page"), Description("Saves a new revision of a wiki page, the body is replaced, and returns it with the errors found when rendering it, fix those with another update. A change summary is required. The revision is the one from get_page that the edit is based on, if the page has been changed since, the tool fails. Use get_wiki_syntax_help for the markup syntax.")]
        public async Task<object> UpdatePage(
            [Description("The navigation of the page.")] string navigation,
            [Description("The revision of the page, from get_page, that the new body is based on.")] int revision,
            [Description("The new body of the page, as wiki markup.")] string body,
            [Description("A short summary of what has been changed. Required.")] string changeSummary,
            [Description("The new description of the page, kept when omitted.")] string? description = null,
            [Description("The source hash of the file the page was written from, stored with the saved revision and not shown in the page. A later save without it, also one made in the web UI, leaves the page without a hash, so give it with every save made from the file.")] string? sourceHash = null)
        {
            return await Save(service => service.UpdatePage(navigation, revision, body, description, changeSummary, sourceHash));
        }

        [McpServerTool(Name = "edit_page"), Description("Saves a new revision of a wiki page by replacing parts of its body, the rest is not touched. Prefer it to update_page for changes to an existing page. The edits are applied in order, if one cannot be applied then nothing is saved. Returns the page with the errors found when rendering it. The revision is the one from get_page that the edits are based on.")]
        public async Task<object> EditPage(
            [Description("The navigation of the page.")] string navigation,
            [Description("The revision of the page, from get_page, that the edits are based on.")] int revision,
            [Description("The replacements to make. Each oldText must occur exactly once in the body.")] List<ApiPageEdit> edits,
            [Description("A short summary of what has been changed. Required.")] string changeSummary,
            [Description("The source hash of the file the page was written from, stored with the saved revision and not shown in the page. A later save without it, also one made in the web UI, leaves the page without a hash, so give it with every save made from the file.")] string? sourceHash = null)
        {
            return await Save(service => service.EditPage(navigation, revision, edits, changeSummary, sourceHash));
        }

        [McpServerTool(Name = "set_source_hashes"), Description("Sets the source hash of pages that are already up to date with their source, without changing them or saving revisions. Each page is set on its own, the result tells which ones failed.")]
        public async Task<object> SetSourceHashes(
            [Description("The pages and their source hashes.")] List<ApiSourceHash> pages)
        {
            var service = await CreateWriteService();

            try
            {
                var results = new List<object>();

                foreach (var item in pages)
                {
                    var result = await service.SetSourceHash(item.Navigation, item.Revision, item.SourceHash);
                    var error = result == null ? Localize("Not found.")
                        : result.Error == PageSaveError.None ? null : SaveErrorMessage(result);

                    results.Add(new { navigation = item.Navigation, saved = error == null, error });
                }

                return results;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in TwMcpWriteTools while writing");
                throw;
            }
        }

        /// <summary>
        /// The write service for the user of the request, fails when writing is not enabled or there is no API token.
        /// </summary>
        private async Task<ApiWriteService> CreateWriteService()
        {
            if (!wikiConfiguration.AllowApiWrites)
            {
                throw new McpException(Localize("Writing through the API is not enabled."));
            }

            var httpContext = httpContextAccessor.HttpContext ?? throw new InvalidOperationException("There is no HTTP request.");
            var sessionState = await new TwSessionState().Hydrate(logger, signInManager, httpContext, wikiConfiguration, databaseManager);
            if (!sessionState.IsAuthenticated)
            {
                throw new McpException(Localize("An API token is required to write."));
            }

            return new ApiWriteService(sessionState, tightEngine, localizer, ApiWriteService.McpSource);
        }

        /// <summary>
        /// Runs the save for the user of the request and maps the outcome: the saved page is returned, null is "not found"
        /// and a failed save is thrown as the error of the tool. The SDK reports the thrown exception as a tool error.
        /// </summary>
        private async Task<object> Save(Func<ApiWriteService, Task<PageSaveResult?>> save)
        {
            var service = await CreateWriteService();
            var sessionState = service.Session;

            try
            {
                var result = await save(service)
                    ?? throw new McpException(Localize("Not found."));

                if (result.Error != PageSaveError.None)
                {
                    throw new McpException(SaveErrorMessage(result));
                }

                var page = result.Page.EnsureNotNull();
                //The page is saved even when it has errors, they are returned so that they can be fixed.
                var errors = (await tightEngine.Transform(localizer, sessionState, page)).Errors;
                return new { name = page.Name, navigation = page.Navigation, revision = page.Revision, errors };
            }
            catch (Exception ex) when (ex is not McpException)
            {
                logger.LogError(ex, "Error in TwMcpWriteTools while writing");
                throw;
            }
        }

        /// <summary>
        /// The same texts as the /v1/ API, a revision conflict also tells the current revision.
        /// </summary>
        private static string SaveErrorMessage(PageSaveResult result)
        {
            switch (result.Error)
            {
                case PageSaveError.ChangeSummaryRequired:
                    return Localize("A change summary is required for page edits.");
                case PageSaveError.NameContainsUnsafeCharacters:
                    return Localize("The page name contains characters which are disallowed: {0}.", string.Join(' ', Utility.UnsafePageNameCharacters));
                case PageSaveError.NameContainsMultipleNamespaceSeparators:
                    return Localize("The characters '::' are used to denote a namespace name. A page name cannot contain more than one set of these characters.");
                case PageSaveError.CreateNotPermitted:
                    return Localize("You do not have permission to perform the action: {0}", Localize(TwPermission.Create.ToString()));
                case PageSaveError.EditNotPermitted:
                    return Localize("You do not have permission to perform the action: {0}", Localize(TwPermission.Edit.ToString()));
                case PageSaveError.PageProtected:
                    return Localize("The page is protected and cannot be modified except by a moderator or an administrator unless the protection is removed.");
                case PageSaveError.NameAlreadyExists:
                    return Localize("The page name you entered already exists.");
                case PageSaveError.RevisionConflict:
                    return Localize("The page was changed since the revision you based the edit on. The current revision is {0}.", result.Page.EnsureNotNull().Revision);
                case PageSaveError.NoEdits:
                    return Localize("At least one edit is required.");
                case PageSaveError.EditIncomplete:
                    return Localize("Edit {0}: both oldText and newText are required, and oldText cannot be empty.", result.FailedEdit);
                case PageSaveError.EditTextNotFound:
                    return Localize("Edit {0}: oldText was not found in the page. Nothing was saved.", result.FailedEdit);
                case PageSaveError.EditTextNotUnique:
                    return Localize("Edit {0}: oldText occurs more than once in the page, include more of the text around it. Nothing was saved.", result.FailedEdit);
                case PageSaveError.SourceHashInvalid:
                    return Localize("The source hash is required and cannot be longer than {0} characters.", ApiWriteService.MaximumSourceHashLength);
                default:
                    return Localize("The request failed.");
            }
        }
    }
}
