using System.IO;

namespace ReservationPro.Configuration
{
    public static class SKBConfiguration
    {
        // - - - Configurables - - -
        ///  Used to perform platform-specific code: WINDOWS/MACOS
        public const bool isWindows = true;

        // JSON input file name
        public const string PartialJSONInputFileSearchPattern = "*.TXT";

        // Customers Parsing
        public const string CustomersParsingCSVDelimiter = ";";


        // - - - Environment (DO NOT MODIFY - AUTOMATICALLY SET) - - -
        /// Initialized in Startup.cs
        public static string ContentRootPath = "";

        /// Initialized in Startup.cs
        public static bool isProduction = false;
        /// The settings file that runtime values (last download date, current DB instance) are written to.
        /// Production servers usually only have appsettings.json: writing to a missing
        /// appsettings.production.json silently failed, so the last download date never moved forward.
        public static string AppSettingsFileName
        {
            get
            {
                if (isProduction)
                {
                    foreach (var name in new[] { "appsettings.Production.json", "appsettings.production.json" })
                    {
                        if (System.IO.File.Exists(System.IO.Path.Combine(ContentRootPath, name))) return name;
                    }
                }
                return "appsettings.json";
            }
        }


        /// The folder where every download was copied by the old version (hard-coded there).
        public const string LegacyDownloadBackupDirectory = @"C:\backup\cust-checker\ResDecBACKUP";

        /// SKBApp:DownloadBackupDirectory; empty = no backup copy. When the key is missing (an appsettings.json kept
        /// from the old version) the old hard-coded folder is used if it exists, so it is also cleaned after RetentionDays.
        public static string DownloadBackupDirectory(Microsoft.Extensions.Configuration.IConfiguration configuration)
        {
            var configured = configuration["SKBApp:DownloadBackupDirectory"];
            if (configured != null) return string.IsNullOrWhiteSpace(configured) ? null : configured;
            return System.OperatingSystem.IsWindows() && System.IO.Directory.Exists(LegacyDownloadBackupDirectory) ? LegacyDownloadBackupDirectory : null;
        }

        // - - - Directories (GETTERS) - - -
        // Partial JSON input files directory path -- This is where final JSON files are stored.
        public static string PartialJSONInputFilesDirectory { get { return Path.Combine(ContentRootPath, "SKB_IO", "input", @"downloaded"); } }

        // Used for temporarily storing downloaded files. CANNOT use Windows/Temp because of fear that others might meddle into its access permissions :)
        public static string TemporaryDownloadDirectory { get { return Path.Combine(ContentRootPath, "SKB_IO", "input", @"download_temp"); } }

        // Used for temporarily storing JSON files for parsing (to prevent replacing the file while parsing it!!)
        public static string TemporaryParsingDirectory { get { return Path.Combine(ContentRootPath, "SKB_IO", "input", @"parsing_temp"); } }

        // Used for temporarily storing JSON files for parsing (to prevent replacing the file while parsing it!!)
        public static string CsvWritingOutputDirectory { get { return Path.Combine(ContentRootPath, "SKB_IO", "output", @"bankcustomers_csv"); } }
    }
}