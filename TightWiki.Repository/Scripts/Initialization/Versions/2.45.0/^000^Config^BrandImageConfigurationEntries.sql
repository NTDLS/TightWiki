--The existing image becomes the light mode one, keeping its value. Either image can be left empty, so it is no longer required.
UPDATE ConfigurationEntry
SET Name = 'Brand Image (Light)', IsRequired = 0, Description = 'The brand image of the wiki for light mode, this is displayed on the top of all wiki pages. When only one of the light and dark mode images is filled in, it is used for both.'
WHERE Name = 'Brand Image (Small)'
AND ConfigurationGroupId = (SELECT Id FROM ConfigurationGroup WHERE Name = 'Customization');

INSERT INTO ConfigurationEntry (ConfigurationGroupId, Name, Value, DataTypeId, Description, IsEncrypted, IsRequired)
SELECT
	(SELECT Id FROM ConfigurationGroup WHERE Name = 'Customization'),
	'Brand Image (Dark)',
	'',
	(SELECT Id FROM DataType WHERE Name = 'String'),
	'The brand image of the wiki for dark mode, this is displayed on the top of all wiki pages. When only one of the light and dark mode images is filled in, it is used for both.',
	0,
	0
WHERE NOT EXISTS(
	SELECT 1 FROM ConfigurationEntry
	WHERE Name = 'Brand Image (Dark)'
	AND ConfigurationGroupId = (SELECT Id FROM ConfigurationGroup WHERE Name = 'Customization'));
