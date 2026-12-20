using System;
using System.Globalization;
using System.IO;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ReservationPro.Configuration;

public enum RedundantDatabaseInstanceType
{
    first = 1, second = 2
}

public static class SKBAppConfiguration
{
    /// Get LastInputFileDownloadDateUTC
    public static DateTimeOffset? GetLastInputFileDownloadDateUTC(IConfiguration configuration)
    {
        const string dateConfigKey = "SKBApp:LastInputFileDownloadDateUTC";
        const string dateFormat = "yyyy-MM-dd";
        var dateCulture = CultureInfo.InvariantCulture;
        const DateTimeStyles dateStyle = DateTimeStyles.AssumeUniversal;

        // parse appsettings and extract config
       var parsedSuccesfully = DateTimeOffset.TryParseExact(
           configuration[dateConfigKey] ?? "",
           dateFormat, dateCulture, dateStyle,
           out DateTimeOffset parsedDate
        );

        // if parsing was not successful, add missing config to appsettings
        if (!parsedSuccesfully)
        {
            return null;
        }

        return parsedDate;
    }
    public static void SetLastInputFileDownloadDateUTC(DateTimeOffset downloadDate)
    {
        const string dateConfigKey = "SKBApp:LastInputFileDownloadDateUTC";
        const string dateFormat = "yyyy-MM-dd";
        var dateCulture = CultureInfo.InvariantCulture;

        AddOrUpdateAppSetting(dateConfigKey, downloadDate.ToUniversalTime().ToString(dateFormat, dateCulture));
    }

    /// <summary>
    /// Returns currently-used `RedundantDatabaseInstanceType`
    /// </summary>
    public static RedundantDatabaseInstanceType GetCurrentRedundantDatabaseInstanceType(IConfiguration configuration)
    {
        // parse appsettings and extract config
        var parsedSuccesfully = Enum.TryParse(configuration["SKBApp:CurrentRedundantDatabaseInstance"] ?? "", out RedundantDatabaseInstanceType currentRedundantDatabaseInstanceType);

        // if parsing was not successful, add missing config to appsettings
        if (!parsedSuccesfully)
        {
            configuration["SKBApp:CurrentRedundantDatabaseInstance"] = currentRedundantDatabaseInstanceType.ToString();
        }

        return currentRedundantDatabaseInstanceType;
    }

    /// <summary>
    /// Iniitializes `DbContextOptionsBuilder`
    /// </summary>
    public static void InitializeDbContextOptionsBuilder(IConfiguration configuration, DbContextOptionsBuilder options, bool initializeUnusedRedundantDbInstance = false)
    {
        // get current RedundantDatabaseInstanceType
        var redundantDatabaseInstanceType = GetCurrentRedundantDatabaseInstanceType(configuration);

        // use backup database instead, and not current database
        if (initializeUnusedRedundantDbInstance)
        {
            redundantDatabaseInstanceType = redundantDatabaseInstanceType.SwitchRedundantDatabaseInstanceType();
        }

        // get connection string
        string selectedDbConnectionString = GetConnectionString(configuration, redundantDatabaseInstanceType);

        // initialize using required DBMS
#pragma warning disable
        if (SKBConfiguration.isWindows)
        {
            options.UseSqlServer(selectedDbConnectionString, o => ReservationPro.Models.SqlCompat.Apply(o)).UseLazyLoadingProxies();
        } else
        {
            //options.UseNpgsql(selectedDbConnectionString).UseLazyLoadingProxies();

        }
#pragma warning restore

        // SECURITY/PERF (Dec 2026): EnableSensitiveDataLogging removed - it wrote customer/decision
        // values into logs and exception messages.
    }

    /// <summary>
    /// Switches to unused DB instance as per `RedundantDatabaseInstanceType`
    /// </summary>
    public static void SwitchToUnusedRedundantDbInstance(IConfiguration configuration)
    {
        // get current RedundantDatabaseInstanceType
        var redundantDatabaseInstanceType = GetCurrentRedundantDatabaseInstanceType(configuration);

        // use backup database instead, and not current database
        redundantDatabaseInstanceType = redundantDatabaseInstanceType.SwitchRedundantDatabaseInstanceType();

        // update AppSettings
        AddOrUpdateAppSetting("SKBApp:CurrentRedundantDatabaseInstance", redundantDatabaseInstanceType.ToString());
    }

    // -------------------------------------
    // -------------- HELPERS --------------
    // -------------------------------------
    public static string GetConnectionString(IConfiguration configuration, RedundantDatabaseInstanceType redundantDatabaseInstance)
    {
#pragma warning disable
        if (SKBConfiguration.isWindows)
        {
            return redundantDatabaseInstance switch
            {
                RedundantDatabaseInstanceType.first => configuration.GetConnectionString("CustomerCheckerDataDbConnection1"),
                RedundantDatabaseInstanceType.second => configuration.GetConnectionString("CustomerCheckerDataDbConnection2"),
                _ => "",
            };
        } else
        {
            return redundantDatabaseInstance switch
            {
                RedundantDatabaseInstanceType.first => configuration.GetConnectionString("PostgreSQLCustomerCheckerDataDbConnection1"),
                RedundantDatabaseInstanceType.second => configuration.GetConnectionString("PostgreSQLCustomerCheckerDataDbConnection2"),
                _ => "",
            };
        }
#pragma warning restore
    }

    public static RedundantDatabaseInstanceType SwitchRedundantDatabaseInstanceType(this RedundantDatabaseInstanceType redundantDatabaseInstanceType)
    {
        return redundantDatabaseInstanceType switch
        {
            RedundantDatabaseInstanceType.first => RedundantDatabaseInstanceType.second,
            RedundantDatabaseInstanceType.second => RedundantDatabaseInstanceType.first,
            _ => RedundantDatabaseInstanceType.first,
        };
    }

    // -------------------------------------------------
    // --------------- AppSettings HELPERS -------------
    // -------------------------------------------------
    public static void GetAppSetting<T>(string sectionPathKey, T value)
    {
        try
        {
            var filePath = Path.Combine(SKBConfiguration.ContentRootPath, SKBConfiguration.AppSettingsFileName);
            string json = File.ReadAllText(filePath);
            dynamic jsonObj = Newtonsoft.Json.JsonConvert.DeserializeObject(json);

            GetValueRecursively(sectionPathKey, jsonObj);


            string output = Newtonsoft.Json.JsonConvert.SerializeObject(jsonObj, Newtonsoft.Json.Formatting.Indented);
            File.WriteAllText(filePath, output);

        }
        catch (Exception ex)
        {
            Console.WriteLine("Error reading app settings | {0}", ex.Message);
        }
    }

    public static void AddOrUpdateAppSetting<T>(string sectionPathKey, T value)
    {
        try
        {
            var filePath = Path.Combine(SKBConfiguration.ContentRootPath, SKBConfiguration.AppSettingsFileName);
            string json = File.ReadAllText(filePath);
            dynamic jsonObj = Newtonsoft.Json.JsonConvert.DeserializeObject(json);

            SetValueRecursively(sectionPathKey, jsonObj, value);

            string output = Newtonsoft.Json.JsonConvert.SerializeObject(jsonObj, Newtonsoft.Json.Formatting.Indented);
            File.WriteAllText(filePath, output);

        }
        catch (Exception ex)
        {
            Console.WriteLine("Error writing app settings | {0}", ex.Message);
        }
    }

    private static string GetValueRecursively(string sectionPathKey, dynamic jsonObj)
    {
        // split the string at the first ':' character
        var remainingSections = sectionPathKey.Split(":", 2);
        string returnedValue;

        var currentSection = remainingSections[0];
        if (remainingSections.Length > 1)
        {
            // continue with the procress, moving down the tree
            var nextSection = remainingSections[1];
            returnedValue = GetValueRecursively(nextSection, jsonObj[currentSection]);
        }
        else
        {
            // we've got to the end of the tree, set the value
            returnedValue = jsonObj[currentSection];
        }

        return returnedValue;
    }

    private static void SetValueRecursively<T>(string sectionPathKey, dynamic jsonObj, T value)
    {
        // split the string at the first ':' character
        var remainingSections = sectionPathKey.Split(":", 2);

        var currentSection = remainingSections[0];
        if (remainingSections.Length > 1)
        {
            // continue with the procress, moving down the tree
            var nextSection = remainingSections[1];
            SetValueRecursively(nextSection, jsonObj[currentSection], value);
        }
        else
        {
            // we've got to the end of the tree, set the value
            jsonObj[currentSection] = value;
        }
    }
}