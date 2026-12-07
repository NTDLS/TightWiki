SELECT
	(SELECT COUNT(*) FROM PageRevision WHERE ModifiedByUserId IN (SELECT UserId FROM users_db.Profile)) as TotalEdits,
	(SELECT COUNT(*) FROM [Page]) as TotalPages,
	(SELECT COUNT(*) FROM users_db.Profile) as RegisteredUsers,
	(SELECT COUNT(DISTINCT ModifiedByUserId) FROM PageRevision WHERE ModifiedDate >= @RecentSince AND ModifiedByUserId IN (SELECT UserId FROM users_db.Profile)) as ActiveContributors
