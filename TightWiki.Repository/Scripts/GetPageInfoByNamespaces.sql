SELECT DISTINCT
	P.Id,
	P.[Name],
	P.[Description],
	P.Navigation,
	P.Revision,
	PR.SourceHash,
	P.CreatedByUserId,
	P.CreatedDate,
	P.ModifiedByUserId,
	P.ModifiedDate
FROM
	[Page] as P
INNER JOIN TempNamespaces as TN
	ON TN.[value] = P.[Namespace]
LEFT OUTER JOIN [PageRevision] as PR
	ON PR.PageId = P.Id
	AND PR.Revision = P.Revision
