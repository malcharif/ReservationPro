using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using ReservationPro.Converters;
using ReservationPro.Models;

namespace ReservationPro.Parser
{
    public class SKBParser
    {
        /// Used for performance reasons (to avoid reinitializing the list)
        static public int intialObjectsCount = 100000;
        /// Used for reader/deserializer buffer size -- 128KB seems to be the best for our case since  TotalJSON file is too big (350 MB and up)
        const int parserBufferSizeBytes = 128 * 1024;

        public static List<ProvisionallySeizedEntity> ParseJSON(string filePath, ILogger logger)
        {
            if (!File.Exists(filePath))
            {
                logger.LogInformation("-------- INCORRECT JSON FILE! CHECK: FileName, FileAccessPermission -------");
                return new List<ProvisionallySeizedEntity>();
            }

            //var entities = new List<ProvisionallySeizedEntity>();

            // ##WATCH START
            var watch = System.Diagnostics.Stopwatch.StartNew();
            logger.LogInformation("- - - - - STARTED PARSING - - - - -");

            var entities = new List<ProvisionallySeizedEntity>(intialObjectsCount);
            /// Reusable object
            ProvisionallySeizedEntity provisionallySeizedEntity;
            int objectCount = 0;
            using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read);
            using var jsonStreamReader = new Utf8JsonStreamReader(stream, parserBufferSizeBytes);

            jsonStreamReader.Read(); // move to array start
            jsonStreamReader.Read(); // move to start of the object

            while (jsonStreamReader.TokenType != JsonTokenType.EndArray)
            {
                // deserializer options
                var deserializeOptions = new JsonSerializerOptions();
                deserializeOptions.Converters.Add(new DateTimeOffsetConverter());
                deserializeOptions.DefaultBufferSize = parserBufferSizeBytes;

                // deserialize object with `deserializeOptions`
                provisionallySeizedEntity = jsonStreamReader.Deserialize<ProvisionallySeizedEntity>(deserializeOptions);
                //db.ProvisionallySeizedEntities.AddAsync(provisionallySeizedEntity);
                entities.Add(provisionallySeizedEntity);

                ++objectCount;

                //logger.LogInformation($"JSON objects parsed: {objectCount}");

                //if (objectCount > 0)
                //{
                //    break;
                //}

                // JsonSerializer.Deserialize ends on last token of the object parsed,
                // move to the first token of next object
                jsonStreamReader.Read();
            }

            // ##WATCH END
            // the code that you want to measure comes here
            watch.Stop();
            var elapsedMs = watch.ElapsedMilliseconds;
            logger.LogInformation($"JSON objects parsed: {objectCount}");
            logger.LogInformation("- - - - - ENDED PARSING - - - - -");
            logger.LogInformation($"- - - - - FINISHED IN {elapsedMs} Milliseconds ({elapsedMs / 1000} Seconds) ({elapsedMs / 1000 / 60} Minutes) - - - - -");

            return entities;
            //return new List<ProvisionallySeizedEntity>();
        }
    }
}