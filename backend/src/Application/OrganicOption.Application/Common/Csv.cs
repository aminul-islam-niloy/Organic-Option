using System.Text;

namespace OrganicOption.Application.Common;

/// <summary>Reads CSV as spreadsheets write it: quotes, line breaks inside quotes, comma / semicolon / tab, UTF-8 or UTF-16.</summary>
public static class Csv
{
    /// <summary>Null when the bytes are no text (for example an .xlsx file).</summary>
    public static string? Decode(byte[] bytes)
    {
        try
        {
            using var reader = new StreamReader(new MemoryStream(bytes), new UTF8Encoding(false, throwOnInvalidBytes: true), detectEncodingFromByteOrderMarks: true);
            var text = reader.ReadToEnd();
            return text.Contains('\0') ? null : text;
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }

    /// <summary>Lines with their number in the file; empty lines are left out.</summary>
    public static List<(int Line, List<string> Cells)> Parse(string text)
    {
        var first = text.AsSpan(0, text.IndexOfAny(['\r', '\n']) is var end and >= 0 ? end : text.Length);
        var separator = first.Count(';') > first.Count(',') ? ';' : first.Count('\t') > first.Count(',') ? '\t' : ',';
        var rows = new List<(int, List<string>)>();
        var cells = new List<string>();
        var cell = new StringBuilder();
        int line = 1, start = 1;
        var quoted = false;

        void EndRow()
        {
            cells.Add(cell.ToString().Trim());
            cell.Clear();
            if (cells.Any(c => c.Length > 0)) rows.Add((start, cells));
            cells = [];
        }

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\n') line++;
            if (quoted)
            {
                if (c != '"') cell.Append(c);
                else if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                else quoted = false;
            }
            else if (c == '"' && string.IsNullOrWhiteSpace(cell.ToString())) { cell.Clear(); quoted = true; }
            else if (c == separator) { cells.Add(cell.ToString().Trim()); cell.Clear(); }
            else if (c == '\n') { EndRow(); start = line; }
            else if (c != '\r') cell.Append(c);
        }
        if (cell.Length > 0 || cells.Count > 0) EndRow();
        return rows;
    }
}
