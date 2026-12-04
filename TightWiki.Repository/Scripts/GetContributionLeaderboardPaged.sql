WITH Leaderboard AS
(
	SELECT
		U.UserId,
		U.AccountName,
		U.Navigation,
		(SELECT COUNT(*) FROM PageRevision WHERE ModifiedByUserId = U.UserId) as TotalRevisions,
		(SELECT COUNT(*) FROM [Page] WHERE CreatedByUserId = U.UserId) as PagesCreated,
		(SELECT COUNT(*) FROM PageRevision WHERE ModifiedByUserId = U.UserId AND ModifiedDate >= @RecentSince) as RecentEdits
	FROM
		users_db.Profile as U
)
SELECT
	L.UserId,
	L.AccountName,
	L.Navigation,
	L.TotalRevisions,
	L.PagesCreated,
	L.RecentEdits,
	@PageSize as PaginationPageSize,
	(
		SELECT
			(Count(0) + (@PageSize - 1)) / @PageSize
		FROM
			Leaderboard as C
		WHERE
			C.TotalRevisions > 0
			OR C.PagesCreated > 0
	) as PaginationPageCount
FROM
	Leaderboard as L
WHERE
	L.TotalRevisions > 0
	OR L.PagesCreated > 0
--CUSTOM_ORDER_BEGIN::
--CONFIG::
/*
TotalRevisions=L.TotalRevisions
PagesCreated=L.PagesCreated
RecentEdits=L.RecentEdits
*/
--::CONFIG
ORDER BY
	L.TotalRevisions DESC,
	L.AccountName
--::CUSTOM_ORDER_BEGIN
LIMIT @PageSize
OFFSET (@PageNumber - 1) * @PageSize
