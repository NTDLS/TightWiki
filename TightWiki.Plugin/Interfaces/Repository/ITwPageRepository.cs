using NTDLS.SqliteDapperWrapper;
using TightWiki.Plugin.Models;

namespace TightWiki.Plugin.Interfaces.Repository
{
    /// <summary>
    /// Data access for pages, page revisions, page comments, page processing instructions, page tags, page references, and related data.
    /// </summary>
    public interface ITwPageRepository
    {
        /// <summary>
        /// SQLite factory used to access the pages database.
        /// </summary>
        SqliteManagedFactory PagesFactory { get; }

        /// <summary>
        /// SQLite factory used to access the deleted pages database.
        /// </summary>
        SqliteManagedFactory DeletedPagesFactory { get; }

        /// <summary>
        /// SQLite factory used to access the deleted page revisions database.
        /// </summary>
        SqliteManagedFactory DeletedPageRevisionsFactory { get; }

        /// <summary>
        /// Returns pages whose titles or navigation match the given search text, for use in autocomplete suggestions.
        /// </summary>
        Task<List<TwPage>> AutoCompletePage(string? searchText);

        /// <summary>
        /// Returns namespaces that match the given search text, for use in autocomplete suggestions.
        /// </summary>
        Task<List<string>> AutoCompleteNamespace(string? searchText);

        /// <summary>
        /// Returns basic page revision info for the specified page and optional revision number.
        /// </summary>
        Task<TwPage?> GetPageRevisionInfoById(int pageId, int? revision = null);

        /// <summary>
        /// Returns all processing instructions associated with the specified page.
        /// </summary>
        Task<TwProcessingInstructionCollection> GetPageProcessingInstructionsByPageId(int pageId);

        /// <summary>
        /// Returns all tags associated with the specified page.
        /// </summary>
        Task<List<TwPageTag>> GetPageTagsById(int pageId);

        /// <summary>
        /// Returns a paged list of revision history entries for the page with the specified navigation path.
        /// </summary>
        Task<List<TwPageRevision>> GetPageRevisionsInfoByNavigationPaged(string navigation, int pageNumber, string? orderBy = null, string? orderByDirection = null, int? pageSize = null);

        /// <summary>
        /// Returns the most recently modified pages for the specified user, up to the given count.
        /// </summary>
        Task<List<TwPageRevision>> GetTopRecentlyModifiedPagesInfoByUserId(Guid userId, int topCount);

        /// <summary>
        /// Returns the navigation path for the specified page ID.
        /// </summary>
        Task<string?> GetPageNavigationByPageId(int pageId);

        /// <summary>
        /// Returns the most recently modified pages, up to the given count.
        /// </summary>
        Task<List<TwPage>> GetTopRecentlyModifiedPagesInfo(int topCount);

        /// <summary>
        /// Returns the most recently created pages, up to the given count.
        /// </summary>
        Task<List<TwPage>> GetTopRecentlyCreatedPagesInfo(int topCount);

        /// <summary>
        /// Returns the most frequently viewed pages, up to the given count.
        /// </summary>
        Task<List<TwPage>> GetTopViewedPagesInfo(int topCount);

        /// <summary>
        /// Returns the most frequently edited pages, up to the given count.
        /// </summary>
        Task<List<TwPage>> GetTopEditedPagesInfo(int topCount);

        /// <summary>
        /// Returns pages that match all of the specified search terms.
        /// </summary>
        Task<List<TwPage>> PageSearch(List<string> searchTerms);

        /// <summary>
        /// Returns pages that match the specified search terms, with optional fuzzy matching (null uses the configured setting).
        /// </summary>
        Task<List<TwPage>> PageSearch(List<string> searchTerms, bool? allowFuzzyMatching);

        /// <summary>
        /// Returns a paged list of pages that match the specified search terms, with optional fuzzy matching.
        /// </summary>
        Task<List<TwPage>> PageSearchPaged(List<string> searchTerms, int pageNumber, int? pageSize = null, bool? allowFuzzyMatching = null);

        /// <summary>
        /// Returns a paged list of pages similar to the specified page, filtered by a minimum similarity score.
        /// </summary>
        Task<List<TwRelatedPage>> GetSimilarPagesPaged(int pageId, int similarity, int pageNumber, int? pageSize = null);

        /// <summary>
        /// Returns a paged list of pages that are related to the specified page via tags or references.
        /// </summary>
        Task<List<TwRelatedPage>> GetRelatedPagesPaged(int pageId, int pageNumber, int? pageSize = null);

        /// <summary>
        /// Returns a paged list of pages that link to the specified page.
        /// </summary>
        Task<List<TwRelatedPage>> GetBacklinkPagesPaged(int pageId, int pageNumber, int? pageSize = null);

        /// <summary>
        /// Clears the cached rendered content for the specified page.
        /// </summary>
        Task FlushPageCache(int pageId);

        /// <summary>
        /// Inserts a new comment on the specified page by the specified user.
        /// </summary>
        Task InsertPageComment(int pageId, Guid userId, string body);

        /// <summary>
        /// Deletes a comment by its ID from the specified page.
        /// </summary>
        Task DeletePageCommentById(int pageId, int commentId);

        /// <summary>
        /// Deletes a comment by its ID from the specified page, only if it was authored by the specified user.
        /// </summary>
        Task DeletePageCommentByUserAndId(int pageId, Guid userId, int commentId);

        /// <summary>
        /// Returns the total number of comments on the specified page.
        /// </summary>
        Task<int> GetTotalPageCommentCount(int pageId);

        /// <summary>
        /// Returns a paged list of comments for the page with the specified navigation path.
        /// </summary>
        Task<List<TwPageComment>> GetPageCommentsPaged(string navigation, int pageNumber);

        /// <summary>
        /// Returns a paged list of pages that are referenced but do not yet exist in the wiki.
        /// </summary>
        Task<List<TwNonexistentPage>> GetMissingPagesPaged(int pageNumber, string? orderBy = null, string? orderByDirection = null);

        /// <summary>
        /// Updates the reference record for a single page by its navigation path and ID.
        /// </summary>
        Task UpdateSinglePageReference(string pageNavigation, int pageId);

        /// <summary>
        /// Replaces all outbound page references for the specified page.
        /// </summary>
        Task UpdatePageReferences(int pageId, List<TwPageReference> referencesPageNavigations);

        /// <summary>
        /// Returns a paged list of all pages that have the specified processing instruction applied.
        /// </summary>
        Task<List<TwPage>> GetAllPagesByInstructionPaged(int pageNumber, string? instruction = null);

        /// <summary>
        /// Returns the IDs of deleted pages whose search tokens match any of the specified tokens.
        /// </summary>
        Task<List<int>> GetDeletedPageIdsByTokens(List<string>? tokens);

        /// <summary>
        /// Returns the IDs of active pages whose search tokens match any of the specified tokens.
        /// </summary>
        Task<List<int>> GetPageIdsByTokens(List<string>? tokens);

        /// <summary>
        /// Returns a paged list of all pages within the specified namespace, with optional sorting.
        /// </summary>
        Task<List<TwPage>> GetAllNamespacePagesPaged(int pageNumber, string namespaceName, string? orderBy = null, string? orderByDirection = null);

        /// <summary>
        /// Returns a paged list of all active pages, with optional sorting and exact-match search term filtering.
        /// Unlike the search methods, this returns all pages and does not require a search term. Matching is exact with no score-based ranking.
        /// </summary>
        Task<List<TwPage>> GetAllPagesPaged(int pageNumber, string? orderBy = null, string? orderByDirection = null, List<string>? searchTerms = null);

        /// <summary>
        /// Returns a paged list of all deleted pages, with optional sorting and exact-match search term filtering.
        /// Unlike the search methods, this returns all pages and does not require a search term. Matching is exact with no score-based ranking.
        /// </summary>
        Task<List<TwPage>> GetAllDeletedPagesPaged(int pageNumber, string? orderBy = null, string? orderByDirection = null, List<string>? searchTerms = null);

        /// <summary>
        /// Returns a paged list of all namespaces with aggregate statistics, with optional sorting.
        /// </summary>
        Task<List<TwNamespaceStat>> GetAllNamespacesPaged(int pageNumber, string? orderBy = null, string? orderByDirection = null);

        /// <summary>
        /// Returns the names of all namespaces in the wiki.
        /// </summary>
        Task<List<string>> GetAllNamespaces();

        /// <summary>
        /// Returns all active pages in the wiki.
        /// </summary>
        Task<List<TwPage>> GetAllPages();

        /// <summary>
        /// Returns all pages that have the Template processing instruction applied.
        /// </summary>
        Task<List<TwPage>> GetAllTemplatePages();

        /// <summary>
        /// Returns all available feature templates.
        /// </summary>
        Task<List<TwFeatureTemplate>> GetAllFeatureTemplates();

        /// <summary>
        /// Replaces all processing instructions for the specified page.
        /// </summary>
        Task UpdatePageProcessingInstructions(int pageId, List<string> instructions);

        /// <summary>
        /// Returns the full page content for the specified page and optional revision number.
        /// </summary>
        Task<TwPage?> GetPageRevisionById(int pageId, int? revision = null);

        /// <summary>
        /// Gets all search tokens by pageId.
        /// </summary>
        Task<List<TwPageToken>> GetSearchTokensByPageId(int pageId);

        /// <summary>
        /// Saves the search tokens for a batch of pages.
        /// </summary>
        Task SavePageSearchTokens(List<TwPageToken> items);

        /// <summary>
        /// Permanently removes all page revisions. Requires a confirmation string to proceed.
        /// </summary>
        Task TruncateAllPageRevisions(string confirm);

        /// <summary>
        /// Returns the current revision number for the specified page.
        /// </summary>
        Task<int> GetCurrentPageRevision(int pageId);

        /// <summary>
        /// Returns the current revision number for the specified page using an existing database connection.
        /// </summary>
        Task<int> GetCurrentPageRevision(SqliteManagedInstance connection, int pageId);

        /// <summary>
        /// Returns limited page info (excluding full content) for the specified page and optional revision number.
        /// </summary>
        Task<TwPage?> GetLimitedPageInfoByIdAndRevision(int pageId, int? revision = null);

        /// <summary>
        /// Returns page metadata without content for the page with the specified navigation path.
        /// </summary>
        Task<TwPage?> GetPageInfoByNavigation(string navigation);

        /// <summary>
        /// Returns the total number of revisions for the specified page.
        /// </summary>
        Task<int> GetPageRevisionCountByPageId(int pageId);

        /// <summary>
        /// Restores a previously deleted page by its ID.
        /// </summary>
        Task RestoreDeletedPageByPageId(int pageId);

        /// <summary>
        /// Moves a specific page revision to the deleted revisions store.
        /// </summary>
        Task MovePageRevisionToDeletedById(int pageId, int revision, Guid userId);

        /// <summary>
        /// Moves a page and all its revisions to the deleted pages store.
        /// </summary>
        Task MovePageToDeletedById(int pageId, Guid userId);

        /// <summary>
        /// Permanently removes a deleted page by its ID.
        /// </summary>
        Task PurgeDeletedPageByPageId(int pageId);

        /// <summary>
        /// Permanently removes all deleted pages.
        /// </summary>
        Task PurgeDeletedPages();

        /// <summary>
        /// Returns the number of file attachments associated with the specified page.
        /// </summary>
        Task<int> GetCountOfPageAttachmentsById(int pageId);

        /// <summary>
        /// Returns a deleted page by its ID, or null if not found.
        /// </summary>
        Task<TwPage?> GetDeletedPageById(int pageId);

        /// <summary>
        /// Returns the most recent revision of the specified page, or null if not found.
        /// </summary>
        Task<TwPage?> GetLatestPageRevisionById(int pageId);

        /// <summary>
        /// Returns the revision number that follows the specified revision for the given page.
        /// </summary>
        Task<int> GetPageNextRevision(int pageId, int revision);

        /// <summary>
        /// Returns the revision number that precedes the specified revision for the given page.
        /// </summary>
        Task<int> GetPagePreviousRevision(int pageId, int revision);

        /// <summary>
        /// Returns a paged list of deleted revisions for the specified page.
        /// </summary>
        Task<List<TwDeletedPageRevision>> GetDeletedPageRevisionsByIdPaged(int pageId, int pageNumber, string? orderBy = null, string? orderByDirection = null);

        /// <summary>
        /// Permanently removes all deleted page revisions across all pages.
        /// </summary>
        Task PurgeDeletedPageRevisions();

        /// <summary>
        /// Permanently removes all deleted page revisions for the specified page.
        /// </summary>
        Task PurgeDeletedPageRevisionsByPageId(int pageId);

        /// <summary>
        /// Permanently removes a specific deleted page revision by page ID and revision number.
        /// </summary>
        Task PurgeDeletedPageRevisionByPageIdAndRevision(int pageId, int revision);

        /// <summary>
        /// Restores a specific deleted page revision by page ID and revision number.
        /// </summary>
        Task RestoreDeletedPageRevisionByPageIdAndRevision(int pageId, int revision);

        /// <summary>
        /// Returns a specific deleted page revision by page ID and revision number, or null if not found.
        /// </summary>
        Task<TwDeletedPageRevision?> GetDeletedPageRevisionById(int pageId, int revision);

        /// <summary>
        /// Returns the page revision matching the specified namespace navigation and optional revision number.
        /// </summary>
        Task<TwPage?> GetPageRevisionByNavigation(TwNamespaceNavigation navigation, int? revision = null);

        /// <summary>
        /// Returns the page revision matching the specified navigation path and optional revision number, with optional cache refresh.
        /// </summary>
        Task<TwPage?> GetPageRevisionByNavigation(string givenNavigation, int? revision = null, bool refreshCache = false);

        /// <summary>
        /// Returns all pages that share the specified tag.
        /// </summary>
        Task<List<TwTagAssociation>> GetAssociatedTags(string tag);

        /// <summary>
        /// Returns the tags that appear together with the given tag, or all tags when it is empty, most used first.
        /// When a namespace is given, only its pages are counted.
        /// </summary>
        Task<List<TwTagAssociation>> GetAssociatedTags(string? tag, string? namespaceName);

        /// <summary>
        /// Returns page metadata for all pages belonging to any of the specified namespaces.
        /// </summary>
        Task<List<TwPage>> GetPageInfoByNamespaces(List<string> namespaces);

        /// <summary>
        /// Returns page metadata for all pages that have any of the specified tags.
        /// </summary>
        Task<List<TwPage>> GetPageInfoByTags(IEnumerable<string> tags);

        /// <summary>
        /// Returns page metadata for all pages that have the specified tag.
        /// </summary>
        Task<List<TwPage>> GetPageInfoByTag(string tag);

        /// <summary>
        /// Replaces all tags associated with the specified page.
        /// </summary>
        Task UpdatePageTags(int pageId, List<string> tags);

        /// <summary>
        /// Inserts a new page if Page.Id == 0, otherwise updates the existing page. All metadata is written to the database.
        /// </summary>
        Task<int> UpsertPage(ITwEngine wikifier, ITwSharedLocalizationText localizer, TwPage page, ITwSessionState? sessionState = null);

        /// <summary>
        /// Rebuilds the page and writes all aspects to the database.
        /// </summary>
        Task RefreshPageMetadata(ITwEngine wikifier, ITwSharedLocalizationText localizer, TwPage page, ITwSessionState? sessionState = null);

        /// <summary>
        /// Parses and returns aggregated search tokens for all pages in the current engine state.
        /// </summary>
        Task<List<TwAggregatedSearchToken>> ParsePageTokens(ITwEngineState state);

        #region Page File.

        /// <summary>
        /// Detaches a file attachment from a specific page revision.
        /// </summary>
        Task DetachPageRevisionAttachment(string pageNavigation, string fileNavigation, int pageRevision);

        /// <summary>
        /// Returns a paged list of all page file attachment revisions, optionally filtered by a search string
        /// and by status (0 = all, 1 = orphaned only, 2 = in use only). Defaults to largest first.
        /// </summary>
        Task<List<TwPageAttachmentSummary>> GetAllPageAttachmentsPaged(int pageNumber, string? orderBy = null,
            string? orderByDirection = null, string? searchString = null, int status = 0);

        /// <summary>
        /// Returns aggregate counts and sizes for all page file attachments.
        /// </summary>
        Task<TwPageAttachmentTotals> GetPageAttachmentTotals();

        /// <summary>
        /// Permanently deletes a page file attachment revision, detaching it from any page revisions that reference it.
        /// </summary>
        Task DeletePageAttachmentRevision(int pageFileId, int revision);

        /// <summary>
        /// Returns a paged list of file attachments that are no longer associated with any active page revision.
        /// </summary>
        Task<List<TwOrphanedPageAttachment>> GetOrphanedPageAttachmentsPaged(int pageNumber, string? orderBy = null, string? orderByDirection = null);

        /// <summary>
        /// Permanently removes all orphaned page file attachments.
        /// </summary>
        Task PurgeOrphanedPageAttachments();

        /// <summary>
        /// Permanently removes a specific orphaned page file attachment by its ID and revision.
        /// </summary>
        Task PurgeOrphanedPageAttachment(int pageFileId, int revision);

        /// <summary>
        /// Renames a page attachment, including all of its revisions. Tags that use the old name are not changed.
        /// </summary>
        Task<TwRenameAttachmentResult> RenamePageAttachment(string pageNavigation, string fileNavigation, string newName);

        /// <summary>
        /// Sets the caption of a page attachment, or removes it when the caption is empty.
        /// </summary>
        /// <returns>False if the page does not have the attachment.</returns>
        Task<bool> SetPageAttachmentCaption(string pageNavigation, string fileNavigation, string? caption);

        /// <summary>
        /// Sets the source hash of a page revision, or removes it when the value is empty. No revision is created.
        /// </summary>
        Task SetPageSourceHash(int pageId, int revision, string? sourceHash);

        /// <summary>
        /// Returns a paged list of file attachment info records for the specified page navigation path and revision.
        /// </summary>
        Task<List<TwPageFileAttachmentInfo>> GetPageFilesInfoByPageNavigationAndPageRevisionPaged(string pageNavigation, int pageNumber, int? pageSize = null, int? pageRevision = null);

        /// <summary>
        /// Returns the file attachment info for a specific file on a specific page revision, or null if not found.
        /// </summary>
        Task<TwPageFileAttachmentInfo?> GetPageFileAttachmentInfoByPageNavigationPageRevisionAndFileNavigation(string pageNavigation, string fileNavigation, int? pageRevision = null);

        /// <summary>
        /// Returns the full file attachment including content, located by page navigation, file navigation, and optional file revision.
        /// </summary>
        /// <param name="pageNavigation">The navigation of the page the file is attached to.</param>
        /// <param name="fileNavigation">The navigation of the file.</param>
        /// <param name="fileRevision">The file revision, or null for the current one.</param>
        /// <param name="loadContent">False to skip reading content from the attachment storage, so a large file is not read into
        /// memory. Data then only holds content still stored in the database (attachments not yet moved to the storage).</param>
        Task<TwPageFileAttachment?> GetPageFileAttachmentByPageNavigationFileRevisionAndFileNavigation(string pageNavigation, string fileNavigation, int? fileRevision = null, bool loadContent = true);

        /// <summary>
        /// Returns the full file attachment including content, located by page navigation, page revision, and file navigation.
        /// </summary>
        /// <param name="pageNavigation">The navigation of the page the file is attached to.</param>
        /// <param name="fileNavigation">The navigation of the file.</param>
        /// <param name="pageRevision">The page revision, or null for the current one.</param>
        /// <param name="loadContent">False to skip reading content from the attachment storage, so a large file is not read into
        /// memory. Data then only holds content still stored in the database (attachments not yet moved to the storage).</param>
        Task<TwPageFileAttachment?> GetPageFileAttachmentByPageNavigationPageRevisionAndFileNavigation(string pageNavigation, string fileNavigation, int? pageRevision = null, bool loadContent = true);

        /// <summary>
        /// Returns a paged list of revision history entries for a specific file attachment on a page.
        /// </summary>
        Task<List<TwPageFileAttachmentInfo>> GetPageFileAttachmentRevisionsByPageAndFileNavigationPaged(string pageNavigation, string fileNavigation, int pageNumber);

        /// <summary>
        /// Returns all file attachment info records associated with the specified page ID.
        /// </summary>
        Task<List<TwPageFileAttachmentInfo>> GetPageFilesInfoByPageId(int pageId);

        /// <summary>
        /// Returns file revision info for a specific file on a page using an existing database connection.
        /// </summary>
        Task<TwPageFileRevisionAttachmentInfo?> GetPageFileInfoByFileNavigation(SqliteManagedInstance connection, int pageId, string fileNavigation);

        /// <summary>
        /// Returns the current revision attachment info for a specific file on a page using an existing database connection.
        /// </summary>
        Task<TwPageFileRevisionAttachmentInfo?> GetPageCurrentRevisionAttachmentByFileNavigation(SqliteManagedInstance connection, int pageId, string fileNavigation);

        /// <summary>
        /// Inserts or updates a page file attachment record. Associates the upload with the specified user.
        /// </summary>
        Task UpsertPageFile(TwPageFileAttachment item, Guid userId);

        /// <summary>
        /// Attaches a completely received upload to the current revision of a page. If the content is new, the file is moved
        /// from the attachment storage's staging directory into place; if it matches the attached revision nothing changes and
        /// the file is left where it is for the caller to delete. The item's Data is not used.
        /// </summary>
        /// <param name="item">The file's metadata and the page it is attached to.</param>
        /// <param name="incomingPath">The received file, in the attachment storage's staging directory.</param>
        /// <param name="dataHash">The CRC-32 of the file's content.</param>
        /// <param name="userId">The user who uploaded the file.</param>
        /// <returns>True if a new file revision was created, false if the content was unchanged.</returns>
        Task<bool> UpsertPageFileFromIncoming(TwPageFileAttachment item, string incomingPath, int dataHash, Guid userId);

        /// <summary>
        /// Moves the content of attachments that are still stored in the pages and deleted pages databases into the
        /// attachment storage, one revision at a time. A revision's database copy is only cleared once its file has been
        /// read back and matches. Safe to stop at any point and run again: it continues with what is left.
        /// </summary>
        /// <returns>How many revisions were moved, how many could not be moved (each one is logged), and how many remain
        /// because the operation was cancelled.</returns>
        Task<(int Moved, int Failed, int Remaining)> MoveAttachmentContentToStorage(CancellationToken cancellationToken = default);

        #endregion

        #region Current page editors.

        /// <summary>
        /// Records or refreshes the presence of a user actively editing a page.
        /// </summary>
        Task UpsertCurrentPageEditor(int pageId, Guid userId, string accountName);

        /// <summary>
        /// Removes the current-editor record for a user on a page (e.g. after saving).
        /// </summary>
        Task DeleteCurrentPageEditor(int pageId, Guid userId);

        /// <summary>
        /// Returns the account names of users who have been active on the page within the last <paramref name="windowMinutes"/> minutes.
        /// </summary>
        Task<List<string>> GetCurrentPageEditors(int pageId, int windowMinutes = 5);

        #endregion
    }
}
