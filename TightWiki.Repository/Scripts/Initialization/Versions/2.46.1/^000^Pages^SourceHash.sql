--##IF COLUMN NOT EXISTS(PageRevision, SourceHash)
ALTER TABLE PageRevision ADD COLUMN SourceHash TEXT NULL;
