INSERT INTO ConfigurationEntry (ConfigurationGroupId, Name, Value, DataTypeId, Description, IsEncrypted, IsRequired)
SELECT
	(SELECT Id FROM ConfigurationGroup WHERE Name = 'Search'),
	'Exclude Wiki Help from Search',
	'0',
	(SELECT Id FROM DataType WHERE Name = 'Boolean'),
	'Whether the pages of the Wiki Help namespace are left out of the results of the search page, so that they do not mix with your own content. The API and MCP searches always include them. Default: Disabled.',
	0,
	1
WHERE NOT EXISTS(
	SELECT 1 FROM ConfigurationEntry
	WHERE Name = 'Exclude Wiki Help from Search'
	AND ConfigurationGroupId = (SELECT Id FROM ConfigurationGroup WHERE Name = 'Search'));
