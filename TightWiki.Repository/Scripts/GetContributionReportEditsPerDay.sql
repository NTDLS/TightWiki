SELECT
	date(ModifiedDate) as [Date],
	COUNT(*) as [Count]
FROM
	ReportEdit
GROUP BY
	date(ModifiedDate)
