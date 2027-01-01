namespace TightWiki.Library
{
    /// <summary>
    /// The reason that a page was not saved.
    /// </summary>
    public enum PageSaveError
    {
        /// <summary>The page was saved.</summary>
        None,
        ChangeSummaryRequired,
        NameContainsUnsafeCharacters,
        NameContainsMultipleNamespaceSeparators,
        /// <summary>The session does not hold the Create permission for a new page.</summary>
        CreateNotPermitted,
        /// <summary>The session does not hold the Edit permission for an existing page.</summary>
        EditNotPermitted,
        /// <summary>The page is protected and the session does not hold the Moderate permission.</summary>
        PageProtected,
        /// <summary>A page with the (new) name already exists.</summary>
        NameAlreadyExists,
        /// <summary>The page was modified by someone else after the given revision.</summary>
        RevisionConflict,
        /// <summary>A partial edit was asked for without any edits.</summary>
        NoEdits,
        /// <summary>An edit does not have both the old text and the new text.</summary>
        EditIncomplete,
        /// <summary>The old text of an edit is not in the body.</summary>
        EditTextNotFound,
        /// <summary>The old text of an edit is in the body more than once.</summary>
        EditTextNotUnique,
        /// <summary>The source hash is missing or too long.</summary>
        SourceHashInvalid
    }
}
