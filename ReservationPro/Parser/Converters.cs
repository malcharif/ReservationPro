using System;
using System.Globalization;
using System.Collections;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ReservationPro.Converters
{
    public class DateTimeOffsetConverter : JsonConverter<DateTimeOffset?>
    {
        public override DateTimeOffset? Read(
            ref Utf8JsonReader reader,
            Type typeToConvert,
            JsonSerializerOptions options) =>
            SKBTimeZoneConverter.ConvertServerDateTimeStringToUTCDateTime(reader.GetString());
            // Fuzzy Matching-related fields: DateTime/DateTimeOffset should be pre-processed and use date only without time in Converters.cs
            //SKBTimeZoneConverter.ConvertServerDateTimeStringToUTCDateTime(reader.GetString())?.Date;

        public override void Write(
            Utf8JsonWriter writer,
            DateTimeOffset? dateTimeValue,
            JsonSerializerOptions options) =>
                writer.WriteStringValue(dateTimeValue?.ToString(CultureInfo.InvariantCulture));
    }

    public static class SKBTimeZoneConverter
    {
        private static Hashtable timezonesHashtable;

        // "2015 01 06 00:00 AM EET"
        // Refer to https://docs.microsoft.com/en-us/dotnet/standard/base-types/custom-date-and-time-format-strings
        private const string DateTimeFormatHoursOnly = "yyyy MM dd HH:mm tt zz";
        private const string DateTimeFormatHoursMinutes = "yyyy MM dd HH:mm tt zzz";
        private static readonly char[] DateTimeStringDelimiters = new char[] { ' ', '-' };
        private const int AmPmDesignatorIndex = 4;
        private const int TimeZoneElementIndex = 5;

        /// <summary>
        /// Converts dateTimeString to DateTime in UTC
        /// 
        /// NOTE: This also account for daylight saving as there's two versions of each time zone (https://stackoverflow.com/questions/241789/parse-datetime-with-time-zone-of-form-pst-cest-utc-etc#comment95397462_241885)
        /// </summary>
        /// <param name="dateTimeString"></param>
        /// <returns></returns>
        public static DateTimeOffset? ConvertServerDateTimeStringToUTCDateTime(string dateTimeString)
        {
            DateTimeOffset utcDateTime = DateTimeOffset.UtcNow;
            Hashtable timezoneLookup = GetTimeZoneAbbreviationLookup();
            CultureInfo provider = CultureInfo.CurrentCulture;

            if (dateTimeString == null)
            {
                return null;
            }

            // Valid Date Time -- no need for further processing
            if (DateTimeOffset.TryParse(dateTimeString, out utcDateTime))
            {
                utcDateTime = utcDateTime.ToUniversalTime();
                return utcDateTime;
            }

            // Example input: "2015-01-06 00:00 AM EET"
            string[] splittedStringElements = dateTimeString.Split(DateTimeStringDelimiters); // expecting 6 fields

            // invalid number of fields
            if (splittedStringElements.Length - 1 < TimeZoneElementIndex)
            {
                return utcDateTime;
            }

            // Replace AmPm designator with the correct one (e.g. arabic version of AM/PM or English lower-cased version of AM/PM)
            var amPmDesignator = splittedStringElements[AmPmDesignatorIndex];
            if (amPmDesignator.ToUpper() == "AM" || amPmDesignator == "ص")
            {
                amPmDesignator = "AM";
            }
            else if (amPmDesignator.ToUpper() == "PM" || amPmDesignator == "م")
            {
                amPmDesignator = "PM";
            }
            else
            {
                amPmDesignator = "AM";
            }
            splittedStringElements[AmPmDesignatorIndex] = amPmDesignator;

            // Replace timezone abbreviation with the utc offset
            //splittedStringElements[TimeZoneElementIndex] = (string)timezoneLookup[splittedStringElements[TimeZoneElementIndex]];
            // See documentation comments of `GetTimeZoneAbbreviationLookup`
            // - NO NEED to have timezone, this makes dates stored incorrectly in DB.
            // - Here we are just assuming provided date is in UTC because we don't want the date to change!
            // - Alternatively we can use complement/return incorrect offset from orignal datetime within this function before returning with: `utcDateTime.Add(utcDateTime.Offset)`
            // https://en.wikipedia.org/wiki/UTC%C2%B100:00   https://en.wikipedia.org/wiki/List_of_UTC_time_offsets#UTC%C2%B100:00,_Z
            splittedStringElements[TimeZoneElementIndex] = "+00";

            string selectedDateTimeFormat;
            // select proper timezone format, zzz if minutes are specified, zz otherwise
            if (splittedStringElements[TimeZoneElementIndex].Contains(":"))
            {
                // e.g. ACDT;UTC+10:30
                selectedDateTimeFormat = DateTimeFormatHoursMinutes;
            }
            else
            {
                // e.g. EET;UTC+02 or UTC;Z
                selectedDateTimeFormat = DateTimeFormatHoursOnly;
            }

            var constructredDateTimeString = string.Join(" ", splittedStringElements);
            try
            {
                //DateTimeOffset.TryParseExact()
                DateTimeOffset.TryParseExact(constructredDateTimeString, selectedDateTimeFormat, provider, System.Globalization.DateTimeStyles.AdjustToUniversal, out utcDateTime);
                //utcDateTime = DateTimeOffset.ParseExact(constructredDateTimeString, selectedDateTimeFormat, provider).ToUniversalTime();
                //Console.WriteLine("{0} converts to {1} via format {2}.", constructredDateTimeString, utcDateTime.ToString(), selectedDateTimeFormat);
            }
            catch (FormatException)
            {
                //Console.WriteLine("{0} is not in the correct format.", dateTimeString);
            }

            return utcDateTime;
        }

        /// <summary>
        /// This is kept for historical reasons. In case timezone lookup is needed again.
        ///
        /// Resources:
        ///     https://stackoverflow.com/a/2580518/10830091
        ///         discussion
        ///     https://www.red-gate.com/simple-talk/sql/t-sql-programming/how-to-get-sql-server-dates-and-times-horribly-wrong/
        ///         guide & mistakes
        ///     https://docs.microsoft.com/en-us/dotnet/standard/base-types/standard-date-and-time-format-strings?redirectedfrom=MSDN
        ///         CMD+F "Z"
        ///         The time zone component of DateTimeKind.Utc date and time values uses "Z" (which stands for zero offset) to represent UTC.
        /// 
        /// We no longer need to convert date to UTC, we'll just consider it UTC without converting
        ///
        /// This produces dates earlier than what they actually are
        ///
        /// Undesired behavior example:
        ///     2020-05-01 00:00AM +3
        ///     =>
        ///     2020-04-30 21:00PM +0
        ///     !!!!!!
        ///
        /// EXTRA NOTE:
        ///     - This practice is not reocmmended, time zones should be fetched from the system
        ///         - https://docs.microsoft.com/en-us/dotnet/api/system.timezoneinfo.getsystemtimezones?view=net-5.0
        ///         - https://stackoverflow.com/questions/241789/parse-datetime-with-time-zone-of-form-pst-cest-utc-etc#comment55250533_30303587
        /// </summary>
        private static Hashtable GetTimeZoneAbbreviationLookup()
        {
            // already initialized -- return old value
            if (timezonesHashtable != null && timezonesHashtable.Count > 0)
            {
                return timezonesHashtable;
            }

            // initialize new value
            timezonesHashtable = new Hashtable();

            String minifiedTimezones = "ACDT;UTC+10:30|ACST;UTC+09:30|ACT;UTC+08|ADT;UTC-03|AEDT;UTC+11|AEST;UTC+10|AFT;UTC+04:30|AKDT;UTC-08|AKST;UTC-09|AMST;UTC-03|AMT;UTC-04|ART;UTC-03|AST;UTC-04|AWDT;UTC+09|AWST;UTC+08|AZOST;UTC-01|AZT;UTC+04|BDT;UTC+08|BIOT;UTC+06|BIT;UTC-12|BOT;UTC-04|BRT;UTC-03|BST;UTC+01|BTT;UTC+06|CAT;UTC+02|CCT;UTC+06:30|CDT;UTC-05|CEDT;UTC+02|CEST;UTC+02|CET;UTC+01|CHADT;UTC+13:45|CHAST;UTC+12:45|CHOT;UTC+08|ChST;UTC+10|CHUT;UTC+10|CIST;UTC-08|CIT;UTC+08|CKT;UTC-10|CLST;UTC-03|CLT;UTC-04|COST;UTC-04|COT;UTC-05|CST;UTC-06|CT;UTC+08|CVT;UTC-01|CWST;UTC+08:45|CXT;UTC+07|DAVT;UTC+07|DDUT;UTC+10|DFT;UTC+01|EASST;UTC-05|EAST;UTC-06|EAT;UTC+03|ECT;UTC-04|EDT;UTC-04|EEDT;UTC+03|EEST;UTC+03|EET;UTC+02|EGST;UTC+00|EGT;UTC-01|EIT;UTC+09|EST;UTC-05|FET;UTC+03|FJT;UTC+12|FKST;UTC-03|FKT;UTC-04|FNT;UTC-02|GALT;UTC-06|GAMT;UTC-09|GET;UTC+04|GFT;UTC-03|GILT;UTC+12|GIT;UTC-09|GMT;UTC|GST;UTC+04|GYT;UTC-04|HADT;UTC-09|HAEC;UTC+02|HAST;UTC-10|HKT;UTC+08|HMT;UTC+05|HOVT;UTC+07|HST;UTC-10|ICT;UTC+07|IDT;UTC+03|IOT;UTC+03|IRDT;UTC+04:30|IRKT;UTC+08|IRST;UTC+03:30|IST;UTC+05:30|JST;UTC+09|KGT;UTC+06|KOST;UTC+11|KRAT;UTC+07|KST;UTC+09|LHST;UTC+11|LINT;UTC+14|MAGT;UTC+12|MART;UTC-09:30|MAWT;UTC+05|MDT;UTC-06|MET;UTC+01|MEST;UTC+02|MHT;UTC+12|MIST;UTC+11|MIT;UTC-09:30|MMT;UTC+06:30|MSK;UTC+03|MST;UTC-07|MUT;UTC+04|MVT;UTC+05|MYT;UTC+08|NCT;UTC+11|NDT;UTC-02:30|NFT;UTC+11:30|NPT;UTC+05:45|NST;UTC-03:30|NT;UTC-03:30|NUT;UTC-11|NZDT;UTC+13|NZST;UTC+12|OMST;UTC+06|ORAT;UTC+05|PDT;UTC-07|PET;UTC-05|PETT;UTC+12|PGT;UTC+10|PHOT;UTC+13|PKT;UTC+05|PMDT;UTC-02|PMST;UTC-03|PONT;UTC+11|PST;UTC-08|PYST;UTC-03|PYT;UTC-04|RET;UTC+04|ROTT;UTC-03|SAKT;UTC+11|SAMT;UTC+04|SAST;UTC+02|SBT;UTC+11|SCT;UTC+04|SGT;UTC+08|SLST;UTC+05:30|SRET;UTC+11|SRT;UTC-03|SST;UTC-11|SYOT;UTC+03|TAHT;UTC-10|THA;UTC+07|TFT;UTC+05|TJT;UTC+05|TKT;UTC+13|TLT;UTC+09|TMT;UTC+05|TOT;UTC+13|TVT;UTC+12|UCT;UTC|ULAT;UTC+08|USZ1;UTC+02|UTC;UTC|UYST;UTC-02|UYT;UTC-03|UZT;UTC+05|VET;UTC-04:30|VLAT;UTC+10|VOLT;UTC+04|VOST;UTC+06|VUT;UTC+11|WAKT;UTC+12|WAST;UTC+02|WAT;UTC+01|WEDT;UTC+01|WEST;UTC+01|WET;UTC|WIT;UTC+07|WST;UTC+08|YAKT;UTC+09|YEKT;UTC+05|Z;UTC";
            string[] timezones = minifiedTimezones.Split('|');
            string[] timezoneValuePair;
            foreach (string timezone in timezones)
            {
                // Value pair example: ACDT;UTC+10:30
                timezoneValuePair = timezone.Split(';');

                // Console.WriteLine (timezone);

                // Remove UTC from the value
                // Example: { "EET", "+02" }
                timezonesHashtable.Add(timezoneValuePair[0], timezoneValuePair[1].Substring(3));
            }

            return timezonesHashtable;
        }
    }
}
