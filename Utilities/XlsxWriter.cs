using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security;
using System.Text;

namespace Zimmet_Bakim_Takip.Utilities
{
    /// <summary>
    /// Ek paket gerektirmeyen, Excel'in doğrudan açtığı sade .xlsx yazıcısı.
    /// Her sayfa: kalın ve sabitlenmiş başlık satırı, filtre, tarih ve para biçimli hücreler.
    /// Hücre değerleri: string, sayı (int/long/decimal/double), DateTime, bool ve null.
    /// </summary>
    public sealed class XlsxWriter
    {
        /// <summary>Para biçiminde gösterilecek değerler için sarmalayıcı.</summary>
        public readonly record struct Money(decimal Value);

        private sealed record Sheet(string Name, string[] Headers, List<object?[]> Rows);
        private readonly List<Sheet> _sheets = new();

        // styles.xml'deki cellXfs sırası
        private const int StyleHeader = 1, StyleDate = 2, StyleMoney = 3;

        public XlsxWriter AddSheet(string name, string[] headers, IEnumerable<object?[]> rows)
        {
            string safe = new string(name.Where(c => "[]:*?/\\".IndexOf(c) < 0).ToArray()).Trim();
            if (safe.Length == 0) safe = "Sayfa" + (_sheets.Count + 1);
            if (safe.Length > 31) safe = safe[..31];
            _sheets.Add(new Sheet(safe, headers, rows.ToList()));
            return this;
        }

        public void Save(string path)
        {
            if (_sheets.Count == 0) throw new InvalidOperationException("Dışa aktarılacak sayfa yok.");

            // Önce geçici dosyaya yaz: yarıda kalan bir dışa aktarma eski dosyayı bozmasın
            string temp = path + ".tmp";
            try
            {
                WriteTo(temp);
                File.Move(temp, path, overwrite: true);
            }
            catch
            {
                try { File.Delete(temp); } catch { /* geçici dosya silinemezse önemli değil */ }
                throw;
            }
        }

        private void WriteTo(string temp)
        {
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                Write(zip, "[Content_Types].xml", ContentTypes());
                Write(zip, "_rels/.rels",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                    "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                    "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>" +
                    "</Relationships>");
                Write(zip, "xl/workbook.xml", Workbook());
                Write(zip, "xl/_rels/workbook.xml.rels", WorkbookRels());
                Write(zip, "xl/styles.xml", Styles());
                for (int i = 0; i < _sheets.Count; i++)
                    Write(zip, $"xl/worksheets/sheet{i + 1}.xml", SheetXml(_sheets[i]));
            }
        }

        private static void Write(ZipArchive zip, string name, string content)
        {
            using var writer = new StreamWriter(zip.CreateEntry(name, CompressionLevel.Optimal).Open(), new UTF8Encoding(false));
            writer.Write(content);
        }

        private string ContentTypes()
        {
            var sb = new StringBuilder(
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
                "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
                "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>");
            for (int i = 1; i <= _sheets.Count; i++)
                sb.Append($"<Override PartName=\"/xl/worksheets/sheet{i}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>");
            return sb.Append("</Types>").ToString();
        }

        private string Workbook()
        {
            var sb = new StringBuilder(
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" " +
                "xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets>");
            for (int i = 0; i < _sheets.Count; i++)
                sb.Append($"<sheet name=\"{Esc(_sheets[i].Name)}\" sheetId=\"{i + 1}\" r:id=\"rId{i + 1}\"/>");
            sb.Append("</sheets><definedNames>");
            for (int i = 0; i < _sheets.Count; i++)
            {
                var s = _sheets[i];
                sb.Append($"<definedName name=\"_xlnm._FilterDatabase\" localSheetId=\"{i}\" hidden=\"1\">" +
                          $"'{Esc(s.Name.Replace("'", "''"))}'!$A$1:${Col(s.Headers.Length - 1)}${s.Rows.Count + 1}</definedName>");
            }
            return sb.Append("</definedNames></workbook>").ToString();
        }

        private string WorkbookRels()
        {
            var sb = new StringBuilder(
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">");
            for (int i = 1; i <= _sheets.Count; i++)
                sb.Append($"<Relationship Id=\"rId{i}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet{i}.xml\"/>");
            sb.Append($"<Relationship Id=\"rId{_sheets.Count + 1}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>");
            return sb.Append("</Relationships>").ToString();
        }

        private static string Styles() =>
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
            "<numFmts count=\"2\"><numFmt numFmtId=\"164\" formatCode=\"dd\\.mm\\.yyyy\"/><numFmt numFmtId=\"165\" formatCode=\"#,##0.00\"/></numFmts>" +
            "<fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font>" +
            "<font><b/><sz val=\"11\"/><color rgb=\"FFFFFFFF\"/><name val=\"Calibri\"/></font></fonts>" +
            "<fills count=\"3\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill>" +
            "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FF1F3A5F\"/><bgColor indexed=\"64\"/></patternFill></fill></fills>" +
            "<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders>" +
            "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
            "<cellXfs count=\"4\">" +
            "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
            "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"0\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\"/>" +
            "<xf numFmtId=\"164\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +
            "<xf numFmtId=\"165\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +
            "</cellXfs><cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles></styleSheet>";

        private static string SheetXml(Sheet sheet)
        {
            int colCount = sheet.Headers.Length;
            var widths = sheet.Headers.Select(h => (double)h.Length).ToArray();
            foreach (var row in sheet.Rows)
                for (int c = 0; c < colCount && c < row.Length; c++)
                    widths[c] = Math.Max(widths[c], DisplayLength(row[c]));

            var sb = new StringBuilder(
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
                "<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews>" +
                "<cols>");
            for (int c = 0; c < colCount; c++)
                sb.Append($"<col min=\"{c + 1}\" max=\"{c + 1}\" width=\"{Math.Min(60, widths[c] + 3).ToString("0.#", CultureInfo.InvariantCulture)}\" customWidth=\"1\"/>");
            sb.Append("</cols><sheetData>");

            sb.Append("<row r=\"1\">");
            for (int c = 0; c < colCount; c++)
                sb.Append($"<c r=\"{Col(c)}1\" t=\"inlineStr\" s=\"{StyleHeader}\"><is><t>{Esc(sheet.Headers[c])}</t></is></c>");
            sb.Append("</row>");

            for (int r = 0; r < sheet.Rows.Count; r++)
            {
                int rowNo = r + 2;
                sb.Append($"<row r=\"{rowNo}\">");
                var row = sheet.Rows[r];
                for (int c = 0; c < colCount && c < row.Length; c++)
                    AppendCell(sb, $"{Col(c)}{rowNo}", row[c]);
                sb.Append("</row>");
            }
            sb.Append("</sheetData>");
            sb.Append($"<autoFilter ref=\"A1:{Col(colCount - 1)}{sheet.Rows.Count + 1}\"/>");
            return sb.Append("</worksheet>").ToString();
        }

        private static void AppendCell(StringBuilder sb, string reference, object? value)
        {
            switch (value)
            {
                case null:
                    return;
                case DateTime d:
                    sb.Append($"<c r=\"{reference}\" s=\"{StyleDate}\"><v>{d.ToOADate().ToString(CultureInfo.InvariantCulture)}</v></c>");
                    return;
                case Money m:
                    sb.Append($"<c r=\"{reference}\" s=\"{StyleMoney}\"><v>{m.Value.ToString(CultureInfo.InvariantCulture)}</v></c>");
                    return;
                case int or long or decimal or double or float:
                    sb.Append($"<c r=\"{reference}\"><v>{Convert.ToString(value, CultureInfo.InvariantCulture)}</v></c>");
                    return;
                case bool b:
                    value = b ? "Evet" : "Hayır";
                    break;
            }
            string text = value.ToString() ?? string.Empty;
            if (text.Length == 0) return;
            if (text.Length > 32767) text = text[..32767];
            sb.Append($"<c r=\"{reference}\" t=\"inlineStr\"><is><t xml:space=\"preserve\">{Esc(text)}</t></is></c>");
        }

        private static double DisplayLength(object? value) => value switch
        {
            null => 0,
            DateTime => 10,
            Money m => m.Value.ToString("N2", CultureInfo.GetCultureInfo("tr-TR")).Length,
            _ => Math.Min(60, (value.ToString() ?? "").Length)
        };

        private static string Col(int index)
        {
            string name = "";
            for (index++; index > 0; index = (index - 1) / 26)
                name = (char)('A' + (index - 1) % 26) + name;
            return name;
        }

        // XML'de geçersiz kontrol karakterlerini at, sonra kaçışla
        private static string Esc(string text) =>
            SecurityElement.Escape(new string(text.Where(ch => ch == '\t' || ch == '\n' || ch == '\r' || ch >= ' ').ToArray())) ?? string.Empty;
    }
}
