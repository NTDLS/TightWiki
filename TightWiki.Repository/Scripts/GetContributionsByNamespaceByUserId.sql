SELECT
	Namespace,
	SUM(PagesCreated) as PagesCreated,
	SUM(PagesContributedTo) as PagesContributedTo
FROM
(
	SELECT
		COALESCE(P.Namespace, '') as Namespace,
		COUNT(*) as PagesCreated,
		0 as PagesContributedTo
	FROM
		[Page] as P
	WHERE
		P.CreatedByUserId = @UserId
	GROUP BY
		COALESCE(P.Namespace, '')

	UNION ALL

	SELECT
		COALESCE(P.Namespace, '') as Namespace,
		0 as PagesCreated,
		COUNT(DISTINCT PR.PageId) as PagesContributedTo
	FROM
		PageRevision as PR
	INNER JOIN [Page] as P
		ON P.Id = PR.PageId
	WHERE
		PR.ModifiedByUserId = @UserId
	GROUP BY
		COALESCE(P.Namespace, '')
)
GROUP BY
	Namespace
ORDER BY
	PagesContributedTo DESC,
	Namespace
