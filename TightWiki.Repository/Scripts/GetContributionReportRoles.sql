SELECT
	R.Id as RoleId,
	R.Name as RoleName,
	(
		SELECT COUNT(*)
		FROM users_db.AccountRole as AR
		INNER JOIN ReportUser as U ON U.UserId = AR.UserId
		WHERE AR.RoleId = R.Id
	) as Members,
	(
		SELECT COUNT(DISTINCT E.UserId)
		FROM ReportEdit as E
		INNER JOIN users_db.AccountRole as AR ON AR.UserId = E.UserId
		WHERE AR.RoleId = R.Id
	) as ActiveMembers,
	(
		SELECT COUNT(*)
		FROM ReportEdit as E
		INNER JOIN users_db.AccountRole as AR ON AR.UserId = E.UserId
		WHERE AR.RoleId = R.Id
	) as Edits,
	(
		SELECT COUNT(*)
		FROM ReportPage as G
		INNER JOIN users_db.AccountRole as AR ON AR.UserId = G.UserId
		WHERE AR.RoleId = R.Id
	) as PagesCreated
FROM
	users_db.Role as R
WHERE
	R.Id IN (SELECT Value FROM TempReportRoleIds)
ORDER BY
	R.Name
