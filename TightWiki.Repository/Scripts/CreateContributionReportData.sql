DROP TABLE IF EXISTS temp.ReportUser;
DROP TABLE IF EXISTS temp.ReportEdit;
DROP TABLE IF EXISTS temp.ReportPage;

--The selected users and the members of the selected roles. Everything is empty = all users.
CREATE TEMP TABLE ReportUser AS
SELECT
	U.UserId,
	U.AccountName,
	U.Navigation
FROM
	users_db.Profile as U
WHERE
	@AllUsers = 1
	OR UPPER(U.UserId) IN (SELECT UPPER(Value) FROM TempReportUserIds)
	OR U.UserId IN (SELECT AR.UserId FROM users_db.AccountRole as AR WHERE AR.RoleId IN (SELECT Value FROM TempReportRoleIds));

--The revisions of those users within the period and namespace.
CREATE TEMP TABLE ReportEdit AS
SELECT
	PR.ModifiedByUserId as UserId,
	PR.PageId,
	PR.ModifiedDate,
	COALESCE(P.Namespace, '') as Namespace
FROM
	PageRevision as PR
INNER JOIN [Page] as P
	ON P.Id = PR.PageId
INNER JOIN ReportUser as U
	ON U.UserId = PR.ModifiedByUserId
WHERE
	PR.ModifiedDate >= @From
	AND PR.ModifiedDate < @ToExclusive
	AND (@Namespace IS NULL OR COALESCE(P.Namespace, '') = @Namespace);

--The pages those users created within the period and namespace.
CREATE TEMP TABLE ReportPage AS
SELECT
	P.CreatedByUserId as UserId,
	P.Id
FROM
	[Page] as P
INNER JOIN ReportUser as U
	ON U.UserId = P.CreatedByUserId
WHERE
	P.CreatedDate >= @From
	AND P.CreatedDate < @ToExclusive
	AND (@Namespace IS NULL OR COALESCE(P.Namespace, '') = @Namespace);
