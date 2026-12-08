INSERT INTO ConfigurationEntry (ConfigurationGroupId, Name, Value, DataTypeId, Description, IsEncrypted, IsRequired)
SELECT
	(SELECT Id FROM ConfigurationGroup WHERE Name = 'Functionality'),
	'Leaderboard Visibility',
	'Administrator',
	(SELECT Id FROM DataType WHERE Name = 'String'),
	'Who can see the contribution leaderboard: members of the selected built-in role or a higher one (Everyone < Authenticated < Member < Contributor < Moderator < Administrator). Administrators can always see it. Default: Administrator.',
	0,
	1
WHERE NOT EXISTS(
	SELECT 1 FROM ConfigurationEntry
	WHERE Name = 'Leaderboard Visibility'
	AND ConfigurationGroupId = (SELECT Id FROM ConfigurationGroup WHERE Name = 'Functionality'));
