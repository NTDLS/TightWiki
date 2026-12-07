SELECT
	Namespace,
	COUNT(*) as Edits
FROM
	ReportEdit
GROUP BY
	Namespace
ORDER BY
	Edits DESC,
	Namespace
LIMIT @TopCount
