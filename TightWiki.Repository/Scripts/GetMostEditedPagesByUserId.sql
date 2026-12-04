SELECT
	P.[Name],
	P.Navigation,
	COUNT(*) as Revisions
FROM
	PageRevision as PR
INNER JOIN [Page] as P
	ON P.Id = PR.PageId
WHERE
	PR.ModifiedByUserId = @UserId
GROUP BY
	P.Id,
	P.[Name],
	P.Navigation
ORDER BY
	Revisions DESC,
	P.[Name]
LIMIT @TopCount
