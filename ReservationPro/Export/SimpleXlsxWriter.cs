using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security;
using System.Text;

namespace ReservationPro.Export
{
    /// <summary>
    /// Minimal .xlsx writer (one sheet, text cells, bold header, right-to-left, frozen header, auto filter).
    /// No external package: an .xlsx file is a zip of a few XML parts. Arabic text opens correctly in any Excel,
    /// whatever the Windows language, unlike the Windows-1256 CSV.
    /// </summary>
    public static class SimpleXlsxWriter
    {
        public static void Write(Stream output, string sheetName, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows, IReadOnlyList<double> columnWidths = null)
        {
            using var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
            Add(zip, "[Content_Types].xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
                "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
                "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>" +
                "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>" +
                "</Types>");
            Add(zip, "_rels/.rels",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>" +
                "</Relationships>");
            Add(zip, "xl/workbook.xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">" +
                "<sheets><sheet name=\"" + Esc(SafeSheetName(sheetName)) + "\" sheetId=\"1\" r:id=\"rId1\"/></sheets>" +
                "<definedNames><definedName name=\"_xlnm._FilterDatabase\" localSheetId=\"0\" hidden=\"1\">'" + Esc(SafeSheetName(sheetName)) + "'!$A$1:$" + ColumnName(headers.Count - 1) + "$1</definedName></definedNames>" +
                "</workbook>");
            Add(zip, "xl/_rels/workbook.xml.rels",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>" +
                "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>" +
                "</Relationships>");
            Add(zip, "xl/styles.xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
                "<fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Arial\"/></font><font><b/><sz val=\"11\"/><name val=\"Arial\"/></font></fonts>" +
                "<fills count=\"3\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill>" +
                "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFDDEBF7\"/><bgColor indexed=\"64\"/></patternFill></fill></fills>" +
                "<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders>" +
                "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
                "<cellXfs count=\"3\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
                "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"0\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\"/>" +
                "<xf numFmtId=\"49\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/></cellXfs>" +
                "<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles>" +
                "</styleSheet>");

            var entry = zip.CreateEntry("xl/worksheets/sheet1.xml", CompressionLevel.Optimal);
            using var w = new StreamWriter(entry.Open(), new UTF8Encoding(false));
            w.Write("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
            w.Write("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");
            w.Write("<sheetViews><sheetView rightToLeft=\"1\" workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews>");
            w.Write("<cols>");
            for (var c = 0; c < headers.Count; c++)
            {
                var width = columnWidths != null && c < columnWidths.Count ? columnWidths[c] : 18;
                w.Write("<col min=\"" + (c + 1) + "\" max=\"" + (c + 1) + "\" width=\"" + width.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\" customWidth=\"1\"/>");
            }
            w.Write("</cols><sheetData>");
            var r = 1;
            WriteRow(w, r++, headers, 1);
            foreach (var row in rows) WriteRow(w, r++, row, 2);
            w.Write("</sheetData>");
            w.Write("<autoFilter ref=\"A1:" + ColumnName(headers.Count - 1) + "1\"/>");
            w.Write("</worksheet>");
        }

        private static void WriteRow(StreamWriter w, int r, IReadOnlyList<string> cells, int style)
        {
            w.Write("<row r=\"" + r + "\">");
            for (var c = 0; c < cells.Count; c++)
            {
                var v = cells[c];
                if (string.IsNullOrEmpty(v)) continue;
                // every value is written as text ("style 2" = text format): national numbers keep their leading zeros
                w.Write("<c r=\"" + ColumnName(c) + r + "\" t=\"inlineStr\" s=\"" + style + "\"><is><t xml:space=\"preserve\">" + Esc(Clean(v)) + "</t></is></c>");
            }
            w.Write("</row>");
        }

        private static void Add(ZipArchive zip, string name, string content)
        {
            var e = zip.CreateEntry(name, CompressionLevel.Optimal);
            using var s = new StreamWriter(e.Open(), new UTF8Encoding(false));
            s.Write(content);
        }

        public static string ColumnName(int index)
        {
            var name = "";
            index++;
            while (index > 0)
            {
                var m = (index - 1) % 26;
                name = (char)('A' + m) + name;
                index = (index - m) / 26;
            }
            return name;
        }

        private static string SafeSheetName(string name)
        {
            var cleaned = new string((name ?? "Sheet1").Where(ch => "[]:*?/\\'".IndexOf(ch) < 0).ToArray());
            return cleaned.Length == 0 ? "Sheet1" : (cleaned.Length > 31 ? cleaned.Substring(0, 31) : cleaned);
        }

        // XML 1.0 forbids most control characters; Excel refuses the file if one slips in
        private static string Clean(string v) => new string(v.Where(ch => ch == '\t' || ch == '\n' || ch == '\r' || ch >= ' ').ToArray());

        private static string Esc(string v) => SecurityElement.Escape(v) ?? "";
    }
}
