SELECT
	MAX(PT.Tag) as Tag,
	PT.Navigation,
	Count(DISTINCT PT.PageId) as [PageCount]
FROM
	PageTag as PT
INNER JOIN [Page] as P
	ON P.Id = PT.PageId
WHERE
	(@Tag IS NULL OR PT.PageId IN (SELECT PageId FROM PageTag WHERE Navigation = @Tag))
	AND (@Namespace IS NULL OR P.[Namespace] = @Namespace COLLATE NOCASE)
GROUP BY
	PT.Navigation
ORDER BY
	[PageCount] DESC,
	PT.Navigation;
