SELECT
	COALESCE(P.Namespace, '') as Namespace,
	COUNT(*) as Edits
FROM
	PageRevision as PR
INNER JOIN [Page] as P
	ON P.Id = PR.PageId
WHERE
	PR.ModifiedDate >= @DailySince
	AND PR.ModifiedByUserId IN (SELECT UserId FROM users_db.Profile)
GROUP BY
	COALESCE(P.Namespace, '')
ORDER BY
	Edits DESC,
	Namespace
LIMIT @TopCount
