using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ReservationPro.Configuration;
using ReservationPro.Models;
using ReservationPro.Parser.Customer;

namespace ReservationPro.Parser
{
    public class ParserTimedHostedService : IHostedService, IDisposable
    {
        /// Should read partial JSON file with existing UTF8 without re-encoding (default TRUE)
        private const bool _shouldReadInputFileWithUTF8Encoding = true;
        /// Is Debug Mode (default FALSE)
        private const bool _isDebug = false;
        /// Execute only once -- requires _isDebug (default FALSE)
        /// (AUTOMATICALLY MODIFIED, DO NOT SET -- EXCEPT when you want to prevent parsing/matching then -> temporarily set to true)
        private static bool _isDebugInitialized = false; 
        /// Should download? (default TRUE)
        private static bool _debugIsDownloadEnabled = true;
        /// TODO REWORK _debugIsParsingTimeoutEnabled and the related 'parsing timeout' feature
        /// Should timeout long-lived parsing sessions? (default TRUE)
        private static bool _debugIsParsingTimeoutEnabled = true;

        private int executionCount = 0;
        /// 1 while a parse/match cycle is running; prevents overlapping cycles (timer fires every N minutes regardless)
        private static int _isCycleRunning = 0;
        private Timer _timer;

        /// Temp Directory
        //public const string tempDirectoryName = "skb_customerchecker_temp1";

        private readonly ILogger<ParserTimedHostedService> _logger;
        private readonly IConfiguration _configuration;

        public ParserTimedHostedService(ILogger<ParserTimedHostedService> logger, IConfiguration configuration)
        {
            _logger = logger;
            _configuration = configuration;

        }

        public Task StartAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Timed Hosted Service running.");

#pragma warning disable
            if (_isDebug)
            {
                // DEBUG ONLY -- 15 seconds
                // Create a timer that signals the delegate to invoke `DoWork` after {seconds}, and every {seconds} thereafter.
                var seconds = 15;
                _timer = new Timer(DoWork, null, TimeSpan.FromSeconds(seconds), TimeSpan.FromSeconds(seconds));
            }
            else
            {
                // RELEASE -- 20 minutes or whatever is set by "ParserTimedHostedServiceTimeIntervalMinutes"
                // Create a timer that signals the delegate to invoke `DoWork` after {minutes}, and every {minutes} thereafter.
                var minutes = 20;
                int.TryParse(_configuration["SKBApp:ParserTimedHostedServiceTimeIntervalMinutes"], out minutes);
                _timer = new Timer(DoWork, null, TimeSpan.FromMinutes(minutes), TimeSpan.FromMinutes(minutes));
            }
#pragma warning restore


            return Task.CompletedTask;
        }

        private void DoWork(object state)
        {
#pragma warning disable
            // debug only
            if (_isDebug)
            {
                if (_isDebugInitialized)
                    return;
                _isDebugInitialized = true;
            }
#pragma warning restore

            var count = Interlocked.Increment(ref executionCount);

            _logger.LogInformation("Timed Hosted Service is working. Count: {Count}", count);

            // DISK/CPU: skip this tick if the previous cycle is still running.
            // Before this guard, slow parses/fuzzy-matches overlapped and left
            // orphan copies in SKB_IO/input/parsing_temp.
            if (Interlocked.CompareExchange(ref _isCycleRunning, 1, 0) != 0)
            {
                _logger.LogWarning("Previous parsing cycle still running, skipping this tick.");
                return;
            }

            _ = RunCycleAsync();
        }

        private async Task RunCycleAsync()
        {
            try
            {
                // #PARSER perform parsing
                await ParsePartialJSONAsync(_logger, _configuration);
            }
            catch (Exception ex)
            {
                _logger.LogError("ERROR: Could not parse JSON file/s! " + ex.ToString());
            }
            finally
            {
                try
                {
                    ParserTimedHostedServiceHelper.CleanupOldFiles(_logger, _configuration);
                }
                catch (Exception ex)
                {
                    _logger.LogError("ERROR: Cleanup of old files failed! " + ex.ToString());
                }
                Interlocked.Exchange(ref _isCycleRunning, 0);
            }
        }

        public Task StopAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Timed Hosted Service is stopping.");

            _timer?.Change(Timeout.Infinite, 0);

            // #PARSER perform CLEANUP of parser if needed

            return Task.CompletedTask;
        }

        public void Dispose()
        {
            _timer?.Dispose();
        }

        // -------------------------------------------------
        // -------------- PARSER WORKER LOGIC -------------- 
        // -------------------------------------------------

        /// <summary>
        /// Parse Partial JSON files (small JSON files, generally exported on a daily basis)
        /// </summary>
        public async Task<bool> ParsePartialJSONAsync(ILogger<ParserTimedHostedService> logger, IConfiguration configuration)
        {
            var parsedAllFilesSuccessfully = true;
            var currentRedundantDatabaseInstanceType = SKBAppConfiguration.GetCurrentRedundantDatabaseInstanceType(configuration);

            if (_debugIsDownloadEnabled)
            {
                await ParserTimedHostedServiceHelper.DownloadInputFile(logger, configuration);
            }
            else
            {
                _logger.LogWarning("[WARNING] ParserTimedHostedServiceHelper.DownloadInputFile IS NOT BEING CALLED because of _debugIsDownloadEnabled");
            }

            // Timeout long-lived parsing sessions
            // max waiting minutes to re-parse file from the time it was first parsed
            var maxWaitingMinutes = 30;
            int.TryParse(_configuration["SKBApp:ParserTimedHostedServiceTimeIntervalMinutes"], out maxWaitingMinutes);
            // wait 3 times the duration between each parse operation
            maxWaitingMinutes *= 3;
            if (!_debugIsParsingTimeoutEnabled)
            {
                // timeout is disabled, we set maxWaitingMinutes to a very large value to PREVENT timeout & ALLOW re-parsing
                // it's over 9000!!!
                maxWaitingMinutes = 9001;
            }

            // check Partial JSON Files Directory
            var directory = SKBConfiguration.PartialJSONInputFilesDirectory;
            if (!Directory.Exists(directory))
            {
                logger.LogError("ERROR: Partial JSON Input Files Directory DOES NOT EXIST!");
                parsedAllFilesSuccessfully = false;
                return parsedAllFilesSuccessfully;
            }

            #region Initialze DBContexts
            // 1. Initialize AppDBContext
            // This can be dropped in the future, originally used to update `appDbContext.SequesterFileLogs`, but now the table belong to `DataDbContext.SequesterFileLogs`
            var appDbOptionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
#pragma warning disable
            if (SKBConfiguration.isWindows)
            {
                appDbOptionsBuilder.UseSqlServer(
                    configuration.GetConnectionString("CustomerCheckerAppDbConnection")).UseLazyLoadingProxies();
            }
            else
            {
                //appDbOptionsBuilder.UseNpgsql(
                    //configuration.GetConnectionString("PostgreSQLCustomerCheckerAppDbConnection")).UseLazyLoadingProxies();
            }
#pragma warning restore
            using AppDbContext appDbContext = new AppDbContext(appDbOptionsBuilder.Options);
            // 2. Initialize Main DataDbContext
            var mainInstanceOptionsBuilder = new DbContextOptionsBuilder<DataDbContext>();
            SKBAppConfiguration.InitializeDbContextOptionsBuilder(configuration, mainInstanceOptionsBuilder, false);
            using DataDbContext mainInstanceDataDbContext = new DataDbContext(mainInstanceOptionsBuilder.Options);
            // 3. Initialize Redundant DataDbContext
            //var redundantInstanceOptionsBuilder = new DbContextOptionsBuilder<DataDbContext>();
            //SKBAppConfiguration.InitializeDbContextOptionsBuilder(configuration, mainInstanceOptionsBuilder, true);
            //using DataDbContext redundantInstanceDataDbContext = new DataDbContext(mainInstanceOptionsBuilder.Options);
            #endregion

            // Get partial JSON files (ordered with CreationTime from oldest to newest, otherwise use `OrderByDescending` instead)
            List<String> partialJSONFiles;
            try
            {
                partialJSONFiles = Directory.GetFiles(directory, SKBConfiguration.PartialJSONInputFileSearchPattern, SearchOption.AllDirectories).OrderBy(f => new FileInfo(f).CreationTimeUtc).ToList();
            }
            catch (Exception ex)
            {
                logger.LogError("ERROR: Could not read files from directory! " + ex.ToString());
                parsedAllFilesSuccessfully = false;
                return parsedAllFilesSuccessfully;
            }

            foreach (var filePath in partialJSONFiles)
            {
                // Get FileInfo & MD5 Hash
                FileInfo fileInfo;
                string fileMD5;
                try
                {
                    fileInfo = new FileInfo(filePath);
                }
                catch (Exception ex)
                {
                    logger.LogError("ERROR: Could not read FileInfo! " + ex.ToString());
                    parsedAllFilesSuccessfully = false;
                    continue;
                }
                try
                {
                    fileMD5 = ParserTimedHostedServiceHelper.CalculateFileHash(filePath);
                }
                catch (Exception ex)
                {
                    logger.LogError("ERROR: Could not generate MD5 Hash! " + ex.ToString());
                    parsedAllFilesSuccessfully = false;
                    continue;
                }

                // Create Temp File for parsing (NOT DOWNLOADING)
                FileInfo tempFileInfo;
                try
                {
                    tempFileInfo = ParserTimedHostedServiceHelper.EncodeFileToUTF8TempFileForParsing(fileInfo, _shouldReadInputFileWithUTF8Encoding);
                }
                catch (Exception ex)
                {
                    logger.LogError("ERROR: Could not create JSON temp file! " + ex.ToString());
                    parsedAllFilesSuccessfully = false;
                    continue;
                }

                // Get SequesterFileLog From AppDB
                var sequesterFileLog = mainInstanceDataDbContext.SequesterFileLogs.Where(f => f.FileHashMD5 == fileMD5).FirstOrDefault();
                var sequesterFileLogAlreadyExists = sequesterFileLog != null;

                // TODO FIXME DEBUG_ONLY. FOR RELEASE: REMOVE/COMMENT
                //sequesterFileLog = null;
                //sequesterFileLogAlreadyExists = false;

                // skip parsing file if needed
                if (sequesterFileLogAlreadyExists)
                {
                    // file already parsed -- skip parsing
                    if (sequesterFileLog.IsParsingSuccessful)
                    {
                        //logger.LogWarning($"WARNING: JSON File ALready Parsed! {fileInfo?.Name} {fileMD5}");
                        ParserTimedHostedServiceHelper.DeleteTempFile(tempFileInfo.FullName, logger);
                        continue;
                    }

                    // file hasn't been given enough time to finish parsing, let the file continue parsing for a specific amount of time -- skip parsing for now
                    if ((int)currentRedundantDatabaseInstanceType == sequesterFileLog.UsedDataDBInstance && sequesterFileLog.StartedParsingDate.HasValue && (!sequesterFileLog.FinishedParsingDate.HasValue || sequesterFileLog.FinishedParsingDate == default || !sequesterFileLog.ParsingDurationMilliseconds.HasValue))
                    {
                        if ((DateTimeOffset.UtcNow - sequesterFileLog.StartedParsingDate.Value.UtcDateTime).TotalMinutes > maxWaitingMinutes)
                        {
                            logger.LogWarning("WARNING: JSON File Hasn't finished parsing yet!");
                            // delete temp file since we don't need to parse it
                            ParserTimedHostedServiceHelper.DeleteTempFile(tempFileInfo.FullName, logger);
                            continue;
                        }
                    }
                }

                #region Step.1: Update AppDb before parsing
                // Initialize if needed
                sequesterFileLog ??= new SequesterFileLog();
                // Populate Sequester File Meta Info
                sequesterFileLog.StartedParsingDate = DateTimeOffset.UtcNow;
                sequesterFileLog.IsParsingSuccessful = false;
                sequesterFileLog.UsedDataDBInstance = (int)currentRedundantDatabaseInstanceType;
                sequesterFileLog.FileName = fileInfo.Name;
                sequesterFileLog.FileHashMD5 = fileMD5;
                sequesterFileLog.FileSizeBytes = fileInfo.Length;
                sequesterFileLog.FileCreationTimeUtc = fileInfo.CreationTimeUtc;
                sequesterFileLog.FileLastAccessTimeUtc = fileInfo.LastAccessTimeUtc;
                sequesterFileLog.FileLastWriteTimeUtc = fileInfo.LastWriteTimeUtc;
                // Update Existing Row / Insert New Row
                if (sequesterFileLogAlreadyExists)
                {
                    mainInstanceDataDbContext.Update(sequesterFileLog);
                }
                else
                {
                    mainInstanceDataDbContext.Add(sequesterFileLog);
                }
                mainInstanceDataDbContext.SaveChanges();
                #endregion

                #region Step.2: Parse File
                //var parsedEntities = SKBParser.ParseJSON(filePath, logger);
                var parsedEntities = SKBParser.ParseJSON(tempFileInfo.FullName, logger);
                #endregion

                #region Step.3 Update DataDb after parsing
                var parsedEntitiesToInsert = new List<ProvisionallySeizedEntity>(parsedEntities.Count);
                foreach (var parsedEntity in parsedEntities)
                {
                    var existingParsedEntity = mainInstanceDataDbContext.provisionallySeizedEntities.Where(e => e.ProvisionallySeizedEntityOriginalId == parsedEntity.ProvisionallySeizedEntityOriginalId).FirstOrDefault();

                    // Entity does not exist in DataDb, we can insert it safely without risk of duplication
                    if (existingParsedEntity == null)
                    {

                        parsedEntitiesToInsert.Add(parsedEntity);
                    }
                    else
                    {
                        //logger.LogWarning("WARNING: ProvisionallySeizedEntity Already exists and cannot be inserted!");
                    }
                }
                if (parsedEntitiesToInsert.Count > 0)
                {
                    mainInstanceDataDbContext.AddRange(parsedEntitiesToInsert);
                    mainInstanceDataDbContext.SaveChanges();
                }
                #endregion

                #region Step.4: Update AppDb after parsing
                var isParsingSuccessful = parsedEntities.Count > 0;
                // Populate Sequester File Meta Info
                sequesterFileLog.EntitiesParsedCount = parsedEntities.Count;
                sequesterFileLog.EntitiesInsertedCount = parsedEntitiesToInsert.Count;
                sequesterFileLog.FinishedParsingDate = DateTimeOffset.UtcNow;
                sequesterFileLog.IsParsingSuccessful = isParsingSuccessful;
                var parsingDurationTimeSpan = sequesterFileLog.FinishedParsingDate - sequesterFileLog.StartedParsingDate;
                sequesterFileLog.ParsingDurationMilliseconds = (int?)parsingDurationTimeSpan?.TotalMilliseconds;
                sequesterFileLog.ParsingDurationMinutes = (int?)parsingDurationTimeSpan?.TotalMinutes;
                // Update Existing Row
                mainInstanceDataDbContext.Update(sequesterFileLog);
                mainInstanceDataDbContext.SaveChanges();
                #endregion

                // Delete temp file
                try
                {
                    if (File.Exists(tempFileInfo.FullName))
                    {
                        File.Delete(tempFileInfo.FullName);
                    }
                }
                catch (Exception ex)
                {
                    logger.LogError("ERROR: Could not delete JSON temp file! " + ex.ToString());
                    parsedAllFilesSuccessfully = false;
                    continue;
                }

                parsedAllFilesSuccessfully &= isParsingSuccessful;
            }

            _logger.LogInformation("INFO: Parsed All Partial Files Succssfully? " + parsedAllFilesSuccessfully.ToString());

            // Perform Fuzzy Matching after inserting decisions (lengthy TSQL Stored Procedure call)
            var isMatchingTriggerdByDecisions = true;
            await SKBFuzzyMatcher.PerformMatch(configuration, logger, isMatchingTriggerdByDecisions);

            return parsedAllFilesSuccessfully;
        }
    }
}

namespace ReservationPro.Parser
{
    public class ParserTimedHostedServiceHelper
    {
        /// Download input file and update config/flags accordingly
        /// FULL URI: http://10.50.15.41:8080/Telecom/rest/Decisions/All?fromDate=1/1/2020&toDate=1/12/2020
        /// IMPORTANT: fromDate & toDate format: `MM/DD/YYYY`
        static public async Task DownloadInputFile(ILogger<ParserTimedHostedService> logger, IConfiguration configuration)
        {
            const string parameterDateFormat = "dd/MM/yyyy";
            var parameterDateCulture = CultureInfo.InvariantCulture;

            // Get config/parameters
            var fromDate = SKBAppConfiguration.GetLastInputFileDownloadDateUTC(configuration) ?? DateTimeOffset.UtcNow;
            // get the date a days before last download day
            fromDate = fromDate.AddHours(-24);
            fromDate = fromDate.ToLocalTime();
            fromDate = fromDate.Date; // Reset time to the start of the day (useful for `fromDate`)
            var toDate = DateTimeOffset.UtcNow;
            // Fixes a bug where if we set the "toDate" to today, then today's decisions are not included ((THIS BUGFIX INCLUDE TWO MODIFICATIONS, THIS IS #1))
            toDate = toDate.ToLocalTime().AddHours(+24);
            toDate = toDate.ToLocalTime();
            toDate = toDate.Date.AddHours(23).AddMinutes(59).AddSeconds(59); // Reset time to the end of the day (useful for `toDate`)
            var fromDateUrlParameter = fromDate.ToString(parameterDateFormat, parameterDateCulture);
            var toDateUrlParameter = toDate.ToString(parameterDateFormat, parameterDateCulture);

            // Build URI
            string baseUri = configuration["SKBApp:InputFileDownloadURL"];
            var uriBuilder = new UriBuilder(baseUri);

            // METHOD A
            //var query = HttpUtility.ParseQueryString(uriBuilder.Query);
            //query["fromDate"] = fromDateUrlParameter;
            //query["toDate"] = toDateUrlParameter;
            //uriBuilder.Query = query.ToString();

            // METHOD B
            var existingQuery = uriBuilder.Query;
            if (existingQuery.StartsWith("?", StringComparison.Ordinal))
            {
                existingQuery = existingQuery.Substring(1);
            }
            var separator = string.IsNullOrWhiteSpace(existingQuery) ? string.Empty : "&";
            // Keep '/' in date values because this endpoint rejects encoded %2F dates.
            uriBuilder.Query = $"{existingQuery}{separator}fromDate={fromDateUrlParameter}&toDate={toDateUrlParameter}";

            logger.LogWarning($"[Info] #DownloadInputFile URI: {uriBuilder.Uri}");

            // Read credentials from config
            string username = configuration["SKBApp:Username"];
            string password = configuration["SKBApp:Password"];

            // Create Basic Auth header
            string authValue = Convert.ToBase64String(
                Encoding.UTF8.GetBytes($"{username}:{password}")
            );
            // Temp Workaround 2026-04-06 after username password url changed
            string apiAuthBase64 = configuration["SKBApp:ApiAuthBase64"];
            if (!String.IsNullOrWhiteSpace(apiAuthBase64))
            {
                authValue = apiAuthBase64;
            }



            // Define temporary file for download
            string tempDownloadedFilePath = "";
            {
                var tempFileName = toDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                    + "_"
                    + fromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                    + "_decisions_"
                    + DateTime.Now.Ticks
                    + ".txt";
                string tempDownloadedFileDirectoryPath = SKBConfiguration.TemporaryDownloadDirectory; //Path.Combine(Path.GetTempPath(), ParserTimedHostedService.tempDirectoryName);
                Directory.CreateDirectory(tempDownloadedFileDirectoryPath);
                tempDownloadedFilePath = Path.Combine(tempDownloadedFileDirectoryPath, tempFileName);
            }
            logger.LogInformation($"[Info] #DownloadInputFile TempFilePath: {tempDownloadedFilePath}");
            // Delete temp file if already exists
            if (File.Exists(tempDownloadedFilePath))
            {
                try
                {
                    logger.LogInformation($"[Info] #DownloadInputFile Tempfile already exists, deleting...");
                    File.Delete(tempDownloadedFilePath);
                }
                catch (Exception ex)
                {
                    logger.LogWarning($"[Warning] #DownloadInputFile Could not delete temp file {ex.ToString()}");
                }
            }

            // Download into Temp File
            using WebClient client = new WebClient();
            try
            {
                Uri uri = uriBuilder.Uri;

                client.Headers[HttpRequestHeader.Authorization] = $"Basic {authValue}";

                logger.LogInformation($"[Info] #DownloadInputFile Downloading input file... {uri}");

                await client.DownloadFileTaskAsync(uri, tempDownloadedFilePath);
            }
            catch (Exception ex)
            {
                logger.LogError($"[Error] #DownloadInputFile Could not download input file {ex.ToString()}");
                return;
            }

            // DISK: the API is polled every few minutes and usually returns the same
            // content. Previously every poll was stored twice (downloaded + backup)
            // forever. Drop the download if it is identical to the latest stored file.
            try
            {
                var newHash = CalculateFileHash(tempDownloadedFilePath);
                var latestStored = new DirectoryInfo(SKBConfiguration.PartialJSONInputFilesDirectory)
                    .GetFiles(SKBConfiguration.PartialJSONInputFileSearchPattern)
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .FirstOrDefault();
                if (latestStored != null && CalculateFileHash(latestStored.FullName) == newHash)
                {
                    logger.LogInformation($"[Info] #DownloadInputFile Downloaded content unchanged since {latestStored.Name}, discarding duplicate.");
                    DeleteTempFile(tempDownloadedFilePath, logger);
                    SKBAppConfiguration.SetLastInputFileDownloadDateUTC(toDate.AddHours(-24).ToUniversalTime());
                    return;
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning($"[Warning] #DownloadInputFile Could not compare with previous download {ex}");
            }

            // Optional backup copy (SKBApp:DownloadBackupDirectory, empty = disabled).
            // Old backups are removed by CleanupOldFiles after SKBApp:RetentionDays.
            var backupDirectory = configuration["SKBApp:DownloadBackupDirectory"];
            if (!String.IsNullOrWhiteSpace(backupDirectory))
            {
                try
                {
                    Directory.CreateDirectory(backupDirectory);
                    File.Copy(tempDownloadedFilePath, Path.Combine(backupDirectory, DateTime.Now.Ticks + ".txt"), true);
                }
                catch (Exception ex)
                {
                    logger.LogWarning($"[Warning] #DownloadInputFile Could not write backup copy {ex}");
                }
            }

            // Extract FileName
            string fileName = null;
            string header = client.ResponseHeaders["Content-Disposition"] ?? string.Empty;
            const string filenameHeader = "filename=";
            int index = header.LastIndexOf(filenameHeader, StringComparison.OrdinalIgnoreCase);
            if (index > -1)
            {
                fileName = header.Substring(index + filenameHeader.Length);
            }
            if (String.IsNullOrWhiteSpace(fileName))
            {
                // use temp FileName since we couldn't extract remote FileName
                fileName = Path.GetFileName(tempDownloadedFilePath);
            }
            fileName = DateTime.Now.Ticks + "_" + fileName;
            logger.LogInformation($"[Info] #DownloadInputFile Input FileName is {fileName}");

            // Copy Download File into IO folder
            try
            {
                var sourcePath = tempDownloadedFilePath;
                var destinationPath = Path.Combine(SKBConfiguration.PartialJSONInputFilesDirectory, fileName);
                logger.LogInformation($"[Info] #DownloadInputFile Copying downloaded file FROM {sourcePath} TO {destinationPath}");

                File.Copy(sourcePath, destinationPath, true);
            }
            catch (Exception ex)
            {
                logger.LogError($"[Error] #DownloadInputFile Could not copy temp file {ex.ToString()}");
                return;
            }
            try
            {
                logger.LogInformation($"[Info] #DownloadInputFile Deleting TempFile after usage...");

                File.Delete(tempDownloadedFilePath);
            }
            catch (Exception ex)
            {
                logger.LogWarning($"[Warning] #DownloadInputFile Could not delete temp file after usage {ex}");
            }

            // Set config
            // Fixes a bug where if we set the "toDate" to today, then today's decisions are not included ((THIS BUGFIX INCLUDE TWO MODIFICATIONS, THIS IS #2))
            SKBAppConfiguration.SetLastInputFileDownloadDateUTC(toDate.AddHours(-24).ToUniversalTime());
        }

        /// DISK: delete runtime files that were previously kept forever.
        /// - downloaded inputs + backup copies older than SKBApp:RetentionDays (default 30)
        /// - parsing/download temp files and exported CSVs older than 1 day
        static public void CleanupOldFiles(ILogger logger, IConfiguration configuration)
        {
            var retentionDays = 30;
            if (int.TryParse(configuration["SKBApp:RetentionDays"], out var configuredDays) && configuredDays > 0)
            {
                retentionDays = configuredDays;
            }

            DeleteFilesOlderThan(SKBConfiguration.PartialJSONInputFilesDirectory, TimeSpan.FromDays(retentionDays), logger);
            DeleteFilesOlderThan(configuration["SKBApp:DownloadBackupDirectory"], TimeSpan.FromDays(retentionDays), logger);
            DeleteFilesOlderThan(SKBConfiguration.TemporaryParsingDirectory, TimeSpan.FromDays(1), logger);
            DeleteFilesOlderThan(SKBConfiguration.TemporaryDownloadDirectory, TimeSpan.FromDays(1), logger);
            DeleteFilesOlderThan(SKBConfiguration.CsvWritingOutputDirectory, TimeSpan.FromDays(1), logger);
        }

        static private void DeleteFilesOlderThan(string directory, TimeSpan maxAge, ILogger logger)
        {
            if (String.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            {
                return;
            }

            var cutoff = DateTime.UtcNow - maxAge;
            var deleted = 0;
            foreach (var file in new DirectoryInfo(directory).EnumerateFiles())
            {
                if (file.LastWriteTimeUtc >= cutoff)
                {
                    continue;
                }
                try
                {
                    file.Delete();
                    deleted++;
                }
                catch (Exception ex)
                {
                    logger.LogWarning($"[Warning] Cleanup could not delete {file.FullName}: {ex.Message}");
                }
            }
            if (deleted > 0)
            {
                logger.LogInformation($"[Info] Cleanup deleted {deleted} file(s) older than {maxAge.TotalDays} day(s) from {directory}");
            }
        }

        static public FileInfo EncodeFileToUTF8TempFileForParsing(FileInfo originalFileInfo, bool shouldReadInputFileWithUTF8Encoding)
        {
            var tempFilePath = GetTemporaryFileNameForParsing(originalFileInfo.Name, originalFileInfo.Extension);

            const int bufferSizeBytes = 8 * 1024;

            // reader with encoding: default (UTF8)
            // reader with encoding of Windows 1256 (ISO-8859-6)
            using var reader = shouldReadInputFileWithUTF8Encoding
                ? new StreamReader(originalFileInfo.FullName, Encoding.Default, false, bufferSizeBytes)
                : new StreamReader(originalFileInfo.FullName, Encoding.GetEncoding(1256), false, bufferSizeBytes);

            // writer with encoding: default (UTF8)
            using var writer = new StreamWriter(tempFilePath, false, Encoding.Default, bufferSizeBytes);
            // writer with encoding: Windows 65001 (UTF8)
            //using var writer = new StreamWriter(tempFilePath, false, Encoding.UTF8, bufferSizeBytes);
            // writer with encoding: Windows 1200 (UTF16)
            //using var writer = new StreamWriter(tempFilePath, false, Encoding.GetEncoding(1200), bufferSizeBytes);

            // perform copy
            //reader.BaseStream.CopyTo(writer.BaseStream);
            CopyToOutputStream(reader, writer);

            var tempFileInfo = new FileInfo(tempFilePath);

            return tempFileInfo;
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="originalFileName"></param>
        /// e.g. "my_file_name"
        /// <param name="originalFileExtension"></param>
        /// e.g. ".txt"
        /// <returns>filepath</returns>
        static public string GetTemporaryFileNameForParsing(string originalFileName, string originalFileExtension)
        {
            string tempFileDirectoryPath = SKBConfiguration.TemporaryParsingDirectory; //Path.Combine(Path.GetTempPath(), ParserTimedHostedService.tempDirectoryName);
            Directory.CreateDirectory(tempFileDirectoryPath);
            return Path.Combine(tempFileDirectoryPath, DateTime.Now.ToString("yyyyMMddHHmmfff") + "-" + Guid.NewGuid().ToString() + originalFileExtension);
        }

        static private void CopyToOutputStream(StreamReader inputStream, StreamWriter outputStream)
        {
            string line;
            while ((line = inputStream.ReadLine()) != null)
            {
                outputStream.WriteLine(line);
            }
            outputStream.Write(inputStream.ReadToEnd());
        }

        static public void DeleteTempFile(string filePath, ILogger logger)
        {
            // Delete temp file
            try
            {
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                }
            }
            catch (Exception ex)
            {
                logger.LogError("ERROR: Could not delete JSON temp file! " + ex.ToString());
            }
        }

        static public IEnumerable<List<T>> SplitList<T>(List<T> locations, int nSize = 30)
        {
            for (int i = 0; i < locations.Count; i += nSize)
            {
                yield return locations.GetRange(i, Math.Min(nSize, locations.Count - i));
            }
        }

        static public string CalculateFileHash(string path)
        {
            using var md5 = MD5.Create();
            using var stream = File.OpenRead(path);
            var hash = md5.ComputeHash(stream);
            return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
        }
    }
}