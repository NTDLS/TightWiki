UPDATE PageRevision
SET
	SourceHash = @SourceHash
WHERE
	PageId = @PageId
	AND Revision = @Revision;
