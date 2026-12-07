SELECT
	date(ModifiedDate) as [Date],
	COUNT(*) as [Count]
FROM
	PageRevision
WHERE
	ModifiedDate >= @MonthlySince
	AND ModifiedByUserId IN (SELECT UserId FROM users_db.Profile)
GROUP BY
	date(ModifiedDate)
