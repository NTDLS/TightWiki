INSERT INTO ConfigurationEntry (ConfigurationGroupId, Name, Value, DataTypeId, Description, IsEncrypted, IsRequired)
SELECT
	(SELECT Id FROM ConfigurationGroup WHERE Name = 'Functionality'),
	'Leaderboard Visibility',
	'Administrator',
	(SELECT Id FROM DataType WHERE Name = 'String'),
	'Who can see the contribution leaderboard. From least to most restrictive: Everyone (including anonymous visitors), Authenticated (any signed-in user), Member, Contributor, Moderator, Administrator. A user can see it when they belong to the selected built-in role or a higher one; custom roles are not part of the hierarchy. Administrators always can. Default: Administrator.',
	0,
	1
WHERE NOT EXISTS(
	SELECT 1 FROM ConfigurationEntry
	WHERE Name = 'Leaderboard Visibility'
	AND ConfigurationGroupId = (SELECT Id FROM ConfigurationGroup WHERE Name = 'Functionality'));
