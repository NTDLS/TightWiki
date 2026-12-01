using Dapper;
using Microsoft.Data.Sqlite;
using TightWiki.Library;

namespace TranslationAdditions
{
    internal class Program
    {
        private static int Main(string[] args)
        {
            if (args.Length < 1)
            {
                Console.WriteLine("Usage: LocalizerScan <rootPath>");
                return 1;
            }

            string rootPath = args[0];

            //C:\NTDLS\TightWiki\TightWiki\Translations\Translations.db

            try
            {
                var keysToTranslate = new HashSet<string>(StringComparer.InvariantCultureIgnoreCase);

                //TightWiki

                using var translateDb = new SqliteConnection(@$"Data Source={rootPath}\TightWiki\Translations\Translations.db");
                translateDb.Open();

                using var configDb = new SqliteConnection(@$"Data Source={rootPath}\data\config.db");
                configDb.Open();

                var query = @"SELECT Name FROM ConfigurationEntry WHERE Name != ''
                                UNION SELECT Description FROM ConfigurationEntry WHERE Description != ''
                                UNION SELECT Name FROM ConfigurationGroup WHERE Name != ''
                                UNION SELECT Description FROM ConfigurationGroup WHERE Description != ''";

                //Add configuration groups and entries to the list of keys to translate since these are also user-facing strings that need to be localized.
                var configKeys = configDb.Query<string>(query);
                foreach (var configKey in configKeys)
                {
                    keysToTranslate.Add(configKey);
                }

                var insertQuery = "INSERT OR IGNORE INTO Translation (Phrase) VALUES (@Phrase);";
                foreach (var key in keysToTranslate)
                {
                    translateDb.Execute(insertQuery, new { Phrase = key });
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
            }

            return 0;
        }
    }
}
