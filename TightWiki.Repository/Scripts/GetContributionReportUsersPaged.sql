WITH UserReport AS
(
	SELECT
		U.UserId,
		U.AccountName,
		U.Navigation,
		(SELECT COUNT(*) FROM ReportEdit WHERE UserId = U.UserId) as Edits,
		(SELECT COUNT(*) FROM ReportPage WHERE UserId = U.UserId) as PagesCreated,
		(SELECT COUNT(DISTINCT date(ModifiedDate)) FROM ReportEdit WHERE UserId = U.UserId) as ActiveDays,
		(SELECT MAX(ModifiedDate) FROM ReportEdit WHERE UserId = U.UserId) as LastEditDate
	FROM
		ReportUser as U
)
SELECT
	L.UserId,
	L.AccountName,
	L.Navigation,
	L.Edits,
	L.PagesCreated,
	L.ActiveDays,
	L.LastEditDate,
	@PageSize as PaginationPageSize,
	(SELECT (Count(0) + (@PageSize - 1)) / @PageSize FROM UserReport) as PaginationPageCount
FROM
	UserReport as L
--CUSTOM_ORDER_BEGIN::
--CONFIG::
/*
Edits=L.Edits
PagesCreated=L.PagesCreated
ActiveDays=L.ActiveDays
LastEditDate=L.LastEditDate
*/
--::CONFIG
ORDER BY
	L.Edits DESC,
	L.AccountName
--::CUSTOM_ORDER_BEGIN
LIMIT @PageSize
OFFSET (@PageNumber - 1) * @PageSize
