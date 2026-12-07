--Speeds up the per-user contribution counts (profile, leaderboard and contribution report), which otherwise scan these tables once per user.
CREATE INDEX IF NOT EXISTS IX_PageRevision_ModifiedByUserId_ModifiedDate ON PageRevision (ModifiedByUserId, ModifiedDate);

CREATE INDEX IF NOT EXISTS IX_Page_CreatedByUserId ON [Page] (CreatedByUserId);
