SELECT
	PF.Id
FROM
	PageFile as PF
INNER JOIN Page as P
	ON P.Id = PF.PageId
WHERE
	P.Navigation = @PageNavigation
	AND PF.Navigation = @FileNavigation;
