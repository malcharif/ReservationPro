using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using ReservationPro.Converters;
using ReservationPro.Models;

namespace ReservationPro.Parser
{
    public enum DecisionFileContent
    {
        /// A JSON array of decisions
        Array,
        /// Empty file, whitespace, "null" or "[]": the national system had nothing for that period
        Empty,
        /// Not a decisions file (HTML error page, error JSON, truncated download...)
        Invalid,
    }

    /// <summary>
    /// Streams decisions out of a file exported by the national system.
    ///
    /// Replaces the old Utf8JsonStreamReader + temp-copy approach:
    ///  - no temporary copy of the file (saves disk and time),
    ///  - streaming deserialization (constant memory even for 400 MB files),
    ///  - UTF-8 with or without BOM, invalid bytes replaced instead of crashing,
    ///    Windows-1256 files detected and converted,
    ///  - "null" / empty / HTML responses are recognized instead of looping or crashing.
    /// </summary>
    public static class DecisionFileReader
    {
        private const int BufferSize = 128 * 1024;

        public static JsonSerializerOptions CreateOptions()
        {
            var options = new JsonSerializerOptions
            {
                DefaultBufferSize = BufferSize,
                AllowTrailingCommas = true,
                ReadCommentHandling = JsonCommentHandling.Skip,
            };
            options.Converters.Add(new DateTimeOffsetConverter());
            return options;
        }

        /// Look at the beginning of the file to know what it contains.
        public static DecisionFileContent Inspect(string path, out string preview)
        {
            preview = string.Empty;
            var info = new FileInfo(path);
            if (!info.Exists || info.Length == 0) return DecisionFileContent.Empty;

            var encoding = DetectEncoding(path);
            using var fs = OpenShared(path);
            using var reader = new StreamReader(fs, encoding, detectEncodingFromByteOrderMarks: true);
            var buffer = new char[4096];
            var read = reader.ReadBlock(buffer, 0, buffer.Length);
            var head = new string(buffer, 0, read).TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
            preview = head.Length > 200 ? head.Substring(0, 200) : head;

            if (head.Length == 0) return DecisionFileContent.Empty;
            if (head.StartsWith("null", StringComparison.OrdinalIgnoreCase) && head.Trim().Length == 4) return DecisionFileContent.Empty;
            if (head[0] != '[') return DecisionFileContent.Invalid;
            var afterBracket = head.Substring(1).TrimStart(' ', '\t', '\r', '\n');
            if (afterBracket.StartsWith("]", StringComparison.Ordinal)) return DecisionFileContent.Empty;
            return DecisionFileContent.Array;
        }

        /// Stream every decision object of the file.
        public static async IAsyncEnumerable<ProvisionallySeizedEntity> ReadAsync(string path, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var encoding = DetectEncoding(path);
            await using var fs = OpenShared(path);
            // Transcode to clean UTF-8: invalid sequences become U+FFFD instead of throwing,
            // and Windows-1256 files become UTF-8.
            await using var utf8 = Encoding.CreateTranscodingStream(fs, encoding, new UTF8Encoding(false), leaveOpen: true);
            var options = CreateOptions();
            await foreach (var entity in JsonSerializer.DeserializeAsyncEnumerable<ProvisionallySeizedEntity>(utf8, options, cancellationToken))
            {
                if (entity != null)
                {
                    yield return entity;
                }
            }
        }

        public static FileStream OpenShared(string path)
        {
            return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, BufferSize, FileOptions.SequentialScan | FileOptions.Asynchronous);
        }

        /// UTF-8 unless the first 1 MB is not valid UTF-8 and looks like Windows-1256 (Arabic ANSI).
        public static Encoding DetectEncoding(string path)
        {
            var utf8Lenient = new UTF8Encoding(false, false);
            try
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                var sample = new byte[Math.Min(1024 * 1024, (int)Math.Min(int.MaxValue, fs.Length))];
                var read = fs.Read(sample, 0, sample.Length);
                var invalid = CountInvalidUtf8(sample, read, out var validMultiByte);
                if (invalid > 10 && invalid > validMultiByte)
                {
                    return Encoding.GetEncoding(1256);
                }
            }
            catch (Exception)
            {
                // fall back to UTF-8
            }
            return utf8Lenient;
        }

        private static int CountInvalidUtf8(byte[] bytes, int length, out int validMultiByte)
        {
            var invalid = 0;
            validMultiByte = 0;
            var i = 0;
            while (i < length)
            {
                var b = bytes[i];
                int needed;
                if (b < 0x80) { i++; continue; }
                else if ((b & 0xE0) == 0xC0) needed = 1;
                else if ((b & 0xF0) == 0xE0) needed = 2;
                else if ((b & 0xF8) == 0xF0) needed = 3;
                else { invalid++; i++; continue; }

                if (i + needed >= length) break; // cut at the end of the sample
                var ok = true;
                for (var k = 1; k <= needed; k++)
                {
                    if ((bytes[i + k] & 0xC0) != 0x80) { ok = false; break; }
                }
                if (ok) { validMultiByte++; i += needed + 1; }
                else { invalid++; i++; }
            }
            return invalid;
        }
    }
}
