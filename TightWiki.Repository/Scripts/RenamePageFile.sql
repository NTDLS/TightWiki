--Renames an attachment unless another attachment of the same page (attached or not) already uses the name.
UPDATE PageFile
SET
	[Name] = @Name,
	[Navigation] = @NewNavigation
WHERE
	Id = @PageFileId
	AND NOT EXISTS (
		SELECT
			1
		FROM
			PageFile as O
		WHERE
			O.PageId = PageFile.PageId
			AND O.Id <> PageFile.Id
			AND (O.[Name] = @Name OR O.[Navigation] = @NewNavigation)
	);

SELECT changes();
