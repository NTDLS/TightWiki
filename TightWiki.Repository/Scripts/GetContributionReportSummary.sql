SELECT
	(SELECT COUNT(*) FROM ReportUser) as UserCount,
	(SELECT COUNT(DISTINCT UserId) FROM ReportEdit) as ActiveUsers,
	(SELECT COUNT(*) FROM ReportEdit) as Edits,
	(SELECT COUNT(*) FROM ReportPage) as PagesCreated,
	(SELECT COUNT(DISTINCT PageId) FROM ReportEdit) as PagesContributedTo,
	(SELECT COUNT(DISTINCT date(ModifiedDate)) FROM ReportEdit) as ActiveDays
