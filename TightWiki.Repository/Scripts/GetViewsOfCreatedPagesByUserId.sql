SELECT
	SUM(Stats.TotalViewCount)
FROM
	statistics_db.PageStatistics as Stats
INNER JOIN [Page] as P
	ON P.Id = Stats.PageId
WHERE
	P.CreatedByUserId = @UserId
