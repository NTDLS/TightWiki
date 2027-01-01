namespace TightWiki.Plugin.Models
{
    /// <summary>
    /// The outcome of renaming a page attachment.
    /// </summary>
    public enum TwRenameAttachmentResult
    {
        /// <summary>
        /// The attachment now has the new name.
        /// </summary>
        Renamed,

        /// <summary>
        /// The page does not have the attachment that was to be renamed.
        /// </summary>
        NotFound,

        /// <summary>
        /// Another attachment of the page already uses the new name.
        /// </summary>
        NameInUse
    }
}
