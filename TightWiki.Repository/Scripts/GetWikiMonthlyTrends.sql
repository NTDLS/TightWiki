SELECT 'Contributors' as Metric, strftime('%Y-%m-01', ModifiedDate) as [Date], COUNT(DISTINCT ModifiedByUserId) as [Count]
FROM PageRevision
WHERE ModifiedDate >= @MonthlySince
	AND ModifiedByUserId IN (SELECT UserId FROM users_db.Profile)
GROUP BY strftime('%Y-%m-01', ModifiedDate)

UNION ALL

SELECT 'Pages', strftime('%Y-%m-01', CreatedDate), COUNT(*)
FROM [Page]
WHERE CreatedDate >= @MonthlySince
GROUP BY strftime('%Y-%m-01', CreatedDate)

UNION ALL

SELECT 'Registrations', strftime('%Y-%m-01', CreatedDate), COUNT(*)
FROM users_db.Profile
WHERE CreatedDate >= @MonthlySince
GROUP BY strftime('%Y-%m-01', CreatedDate)
