using NTDLS.Helpers;
using TightWiki.Plugin;
using TightWiki.Plugin.Interfaces;
using TightWiki.Plugin.Interfaces.Repository;
using static TightWiki.Plugin.TwConstants;

namespace TightWiki.Library.Api
{
    /// <summary>
    /// Creates and edits pages for the API and MCP on top of <see cref="PageSaveService"/>, so the checks are the ones of the
    /// web UI. A change summary is always required, and it is prefixed with the source ("[API] ", "[MCP] ") so that the
    /// revisions made this way can be told apart in the page history. A page cannot be renamed.
    /// When a page is saved, <see cref="PageSaveResult.Page"/> is the saved page with its new revision.
    /// </summary>
    public class ApiWriteService(ITwSessionState session, ITwEngine engine, ITwSharedLocalizationText localizer, string source)
    {
        public const string ApiSource = "API";
        public const string McpSource = "MCP";
        public const int MaximumSourceHashLength = 128;

        /// <summary>The session that the pages are saved for.</summary>
        public ITwSessionState Session => session;

        private ITwPageRepository PageRepository => engine.DatabaseManager.PageRepository;

        /// <param name="sourceHash">Set on the saved revision. A new revision has none unless it is given, empty removes it.</param>
        public async Task<PageSaveResult> CreatePage(string name, string? body, string? description, string? changeSummary, string? sourceHash = null)
        {
            return await Save(0, 0, name, body, description, changeSummary, sourceHash);
        }

        /// <summary>
        /// Saves a new revision of the page, the body is replaced and the description is kept when it is null.
        /// Returns null when the page does not exist.
        /// When the result is <see cref="PageSaveError.RevisionConflict"/>, <see cref="PageSaveResult.Page"/> is the current revision.
        /// </summary>
        public async Task<PageSaveResult?> UpdatePage(string givenCanonical, int expectedRevision, string? body, string? description, string? changeSummary, string? sourceHash = null)
        {
            if (Utility.CountOccurrencesOf(givenCanonical, "::") > 1)
            {
                return new PageSaveResult() { Error = PageSaveError.NameContainsMultipleNamespaceSeparators };
            }

            var navigation = TwNamespaceNavigation.CleanAndValidate(givenCanonical);
            if (await session.HoldsPermission(navigation, TwPermission.Edit) == false)
            {
                return new PageSaveResult() { Error = PageSaveError.EditNotPermitted };
            }

            var existingPage = await PageRepository.GetPageRevisionByNavigation(navigation);
            if (existingPage == null)
            {
                return null;
            }

            var result = await Save(existingPage.Id, expectedRevision, existingPage.Name, body, description ?? existingPage.Description, changeSummary, sourceHash);
            if (result.Error == PageSaveError.RevisionConflict)
            {
                result.Page = await PageRepository.GetPageRevisionById(existingPage.Id);
            }

            return result;
        }

        /// <summary>
        /// Saves a new revision in which parts of the body are replaced. The edits are applied in order and each old text
        /// has to occur exactly once, if one of them does not then nothing is saved. Line endings do not have to match.
        /// Returns null when the page does not exist.
        /// </summary>
        public async Task<PageSaveResult?> EditPage(string givenCanonical, int expectedRevision,
            IReadOnlyList<ApiPageEdit>? edits, string? changeSummary, string? sourceHash = null)
        {
            if (Utility.CountOccurrencesOf(givenCanonical, "::") > 1)
            {
                return new PageSaveResult() { Error = PageSaveError.NameContainsMultipleNamespaceSeparators };
            }

            var navigation = TwNamespaceNavigation.CleanAndValidate(givenCanonical);
            if (await session.HoldsPermission(navigation, TwPermission.Edit) == false)
            {
                return new PageSaveResult() { Error = PageSaveError.EditNotPermitted };
            }

            var existingPage = await PageRepository.GetPageRevisionByNavigation(navigation);
            if (existingPage == null)
            {
                return null;
            }

            if (existingPage.Revision != expectedRevision)
            {
                return new PageSaveResult() { Error = PageSaveError.RevisionConflict, Page = existingPage };
            }

            if (edits == null || edits.Count == 0)
            {
                return new PageSaveResult() { Error = PageSaveError.NoEdits };
            }

            var usesCrLf = existingPage.Body.Contains("\r\n");
            var body = NormalizeLineEndings(existingPage.Body);

            for (int i = 0; i < edits.Count; i++)
            {
                var oldText = NormalizeLineEndings(edits[i]?.OldText ?? string.Empty);
                var newText = edits[i]?.NewText;
                var error = PageSaveError.None;
                var index = oldText.Length == 0 ? -1 : body.IndexOf(oldText, StringComparison.Ordinal);

                if (oldText.Length == 0 || newText == null)
                {
                    error = PageSaveError.EditIncomplete;
                }
                else if (index < 0)
                {
                    error = PageSaveError.EditTextNotFound;
                }
                else if (body.IndexOf(oldText, index + 1, StringComparison.Ordinal) >= 0)
                {
                    error = PageSaveError.EditTextNotUnique;
                }

                if (error != PageSaveError.None)
                {
                    return new PageSaveResult() { Error = error, FailedEdit = i + 1 };
                }

                body = string.Concat(body.AsSpan(0, index), NormalizeLineEndings(newText!), body.AsSpan(index + oldText.Length));
            }

            if (usesCrLf)
            {
                body = body.Replace("\n", "\r\n");
            }

            return await UpdatePage(givenCanonical, expectedRevision, body, null, changeSummary, sourceHash);
        }

        /// <summary>
        /// Sets the source hash of the current revision of a page without saving a revision, for a page that is already up to date.
        /// The revision has to be the current one, so that a page which changed since it was checked is not marked.
        /// Returns null when the page does not exist.
        /// </summary>
        public async Task<PageSaveResult?> SetSourceHash(string givenCanonical, int expectedRevision, string? sourceHash)
        {
            if (Utility.CountOccurrencesOf(givenCanonical, "::") > 1)
            {
                return new PageSaveResult() { Error = PageSaveError.NameContainsMultipleNamespaceSeparators };
            }

            var navigation = TwNamespaceNavigation.CleanAndValidate(givenCanonical);
            if (await session.HoldsPermission(navigation, TwPermission.Edit) == false)
            {
                return new PageSaveResult() { Error = PageSaveError.EditNotPermitted };
            }

            var page = await PageRepository.GetPageRevisionByNavigation(navigation);
            if (page == null)
            {
                return null;
            }

            var instructions = await PageRepository.GetPageProcessingInstructionsByPageId(page.Id);
            if (instructions.Contains(TwInstruction.Protect) && !await session.HoldsPermission(navigation, TwPermission.Moderate))
            {
                return new PageSaveResult() { Error = PageSaveError.PageProtected };
            }

            if (page.Revision != expectedRevision)
            {
                return new PageSaveResult() { Error = PageSaveError.RevisionConflict, Page = page };
            }

            if (sourceHash == null || sourceHash.Trim().Length > MaximumSourceHashLength)
            {
                return new PageSaveResult() { Error = PageSaveError.SourceHashInvalid };
            }

            await PageRepository.SetPageSourceHash(page.Id, page.Revision, sourceHash);

            return new PageSaveResult() { Page = page };
        }

        private static string NormalizeLineEndings(string text) => text.Replace("\r\n", "\n");

        private async Task<PageSaveResult> Save(int pageId, int expectedRevision, string name, string? body, string? description, string? changeSummary, string? sourceHash)
        {
            if (string.IsNullOrWhiteSpace(changeSummary))
            {
                return new PageSaveResult() { Error = PageSaveError.ChangeSummaryRequired };
            }

            //Checked before the page is saved, so that it is not saved without its hash.
            if (sourceHash != null && sourceHash.Trim().Length > MaximumSourceHashLength)
            {
                return new PageSaveResult() { Error = PageSaveError.SourceHashInvalid };
            }

            var saveService = new PageSaveService(session, engine, localizer);
            var result = await saveService.SavePage(pageId, expectedRevision, name, body, description, $"[{source}] {changeSummary.Trim()}");
            if (result.Error == PageSaveError.None)
            {
                result.Page = (await PageRepository.GetPageRevisionById(result.Page.EnsureNotNull().Id)).EnsureNotNull();

                if (sourceHash != null)
                {
                    await PageRepository.SetPageSourceHash(result.Page.Id, result.Page.Revision, sourceHash);
                }
            }

            return result;
        }
    }
}
