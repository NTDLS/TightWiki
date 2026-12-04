SELECT
	(SELECT COUNT(*) FROM PageRevision WHERE ModifiedByUserId = U.UserId) as TotalRevisions,
	(SELECT COUNT(*) FROM [Page] WHERE CreatedByUserId = U.UserId) as PagesCreated,
	(SELECT MAX(ModifiedDate) FROM PageRevision WHERE ModifiedByUserId = U.UserId) as LastEditDate
FROM
	users_db.Profile as U
WHERE
	U.UserId = @UserId
