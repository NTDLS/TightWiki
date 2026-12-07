SELECT
	date(ModifiedDate) as [Date],
	COUNT(*) as [Count]
FROM
	PageRevision
WHERE
	ModifiedByUserId = @UserId
GROUP BY
	date(ModifiedDate)
ORDER BY
	date(ModifiedDate)
