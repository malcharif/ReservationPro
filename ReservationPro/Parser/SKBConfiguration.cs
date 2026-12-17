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
        public static string AppSettingsFileName { get { return SKBConfiguration.isProduction ? "appsettings.production.json" : "appsettings.json"; } }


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