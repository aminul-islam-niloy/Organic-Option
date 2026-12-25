using System.Globalization;
using System.Reflection;
using OrganicOption.Common.Contracts;
using SkiaSharp;
using SkiaSharp.HarfBuzz;

namespace OrganicOption.Infrastructure.Integrations.Reports;

/// <summary>
/// Draws a table on A4 pages (MIT libraries SkiaSharp + HarfBuzz). HarfBuzz joins Bangla letters correctly, which most free
/// PDF writers do not. Font: Hind Siliguri (SIL Open Font License), the font of the apps, embedded in the file.
/// </summary>
public sealed class SkiaPdfTableRenderer : IPdfTableRenderer
{
    private const float ShortSide = 595, LongSide = 842, Margin = 36, Pad = 4, Line = 12.5f, Footer = 26;
    private const int LandscapeFrom = 7, MeasuredRows = 400;
    private static readonly SKTypeface Regular = Load("HindSiliguri-Regular.ttf");
    private static readonly SKTypeface SemiBold = Load("HindSiliguri-SemiBold.ttf");
    private static readonly SKTypeface DigitsRegular = Load("BanglaDigits-Regular.ttf"); // ০ to ৯ of Noto Sans Bengali
    private static readonly SKTypeface DigitsSemiBold = Load("BanglaDigits-SemiBold.ttf");
    private static readonly SKColor Green = SKColor.Parse("#2E7D32"), Ink = SKColor.Parse("#1F2A20"), Muted = SKColor.Parse("#5B6B5D"),
        Tint = SKColor.Parse("#E8F3E9"), Rule = SKColor.Parse("#D5DED6");

    public byte[] Render(PdfTable table)
    {
        using var pen = new Pen();
        var landscape = table.Columns.Count >= LandscapeFrom;
        var (width, height) = landscape ? (LongSide, ShortSide) : (ShortSide, LongSide);
        var widths = Widths(table, width - 2 * Margin, pen);
        var rows = table.Rows.Select(r => Wrap(r, table.Columns, widths, pen, bold: false)).ToList();
        var header = Wrap(table.Columns.Select(c => c.Label).ToList(), table.Columns, widths, pen, bold: true);
        var headHeight = HeadHeight(table, width, pen);

        // First pass: which rows go on which page, so that every page can say "1 of 3".
        var pages = new List<(int From, int To)>();
        var y = Margin + headHeight + header.Height;
        var from = 0;
        for (var i = 0; i < rows.Count; i++)
        {
            if (y + rows[i].Height > height - Margin - Footer && i > from)
            {
                pages.Add((from, i));
                from = i;
                y = Margin + header.Height;
            }
            y += rows[i].Height;
        }
        pages.Add((from, rows.Count));
        var totals = table.Totals.Count > 0 ? Wrap(table.Totals, table.Columns, widths, pen, bold: true) : null;
        var tail = (totals?.Height ?? 0) + (table.Note is null ? 0 : 2 * Line);
        var tailOnNewPage = tail > 0 && y + tail > height - Margin - Footer;
        var count = pages.Count + (tailOnNewPage ? 1 : 0);

        using var stream = new MemoryStream();
        using (var document = SKDocument.CreatePdf(stream, new SKDocumentPdfMetadata { Title = table.Title, Creator = "Organic Option", Creation = DateTime.UtcNow }))
        {
            for (var p = 0; p < count; p++)
            {
                var canvas = document.BeginPage(width, height);
                y = Margin;
                if (p == 0)
                {
                    DrawHead(canvas, table, width, pen);
                    y += headHeight;
                }
                if (p < pages.Count && table.Columns.Count > 0)
                {
                    canvas.DrawRect(Margin, y, width - 2 * Margin, header.Height, pen.Fill(Tint));
                    DrawRow(canvas, header, table.Columns, widths, y, pen, bold: true, Green);
                    y += header.Height;
                    for (var i = pages[p].From; i < pages[p].To; i++)
                    {
                        DrawRow(canvas, rows[i], table.Columns, widths, y, pen, bold: false, Ink);
                        y += rows[i].Height;
                        canvas.DrawLine(Margin, y, width - Margin, y, pen.Stroke(Rule, 0.5f));
                    }
                    if (rows.Count == 0)
                    {
                        pen.Draw(canvas, table.EmptyText, Margin + Pad, y + 2 * Line, 9, false, Muted);
                        y += 3 * Line;
                    }
                }
                if (p == count - 1)
                {
                    if (totals is not null)
                    {
                        canvas.DrawLine(Margin, y, width - Margin, y, pen.Stroke(Green, 1.2f));
                        DrawRow(canvas, totals, table.Columns, widths, y, pen, bold: true, Ink);
                        y += totals.Height;
                    }
                    if (table.Note is not null) pen.Draw(canvas, table.Note, Margin + Pad, y + 1.5f * Line, 9, false, Muted);
                }
                pen.Draw(canvas, table.PageText(p + 1, count), Margin, height - Margin + 6, 8, false, Muted);
                document.EndPage();
            }
            document.Close();
        }
        return stream.ToArray();
    }

    private static float HeadHeight(PdfTable table, float width, Pen pen)
    {
        var lines = table.Lines.Sum(l => Break(l, width - 2 * Margin - 130, 9.5f, false, pen).Count);
        return 26 + lines * 13.5f + FactLines(table, width, pen).Count * 27 + 14;
    }

    private static void DrawHead(SKCanvas canvas, PdfTable table, float width, Pen pen)
    {
        var y = Margin + 15;
        pen.Draw(canvas, table.Title, Margin, y, 17, true, Green);
        pen.Draw(canvas, table.Brand, width - Margin - pen.Measure(table.Brand, 11, true), y, 11, true, Muted);
        y += 4;
        foreach (var line in table.Lines.SelectMany(l => Break(l, width - 2 * Margin - 130, 9.5f, false, pen)))
            pen.Draw(canvas, line, Margin, y += 13.5f, 9.5f, false, Ink);
        y += 9;
        foreach (var facts in FactLines(table, width, pen))
        {
            var x = Margin;
            foreach (var (label, value, size) in facts)
            {
                pen.Draw(canvas, label, x, y + 9, 7.5f, false, Muted);
                pen.Draw(canvas, value, x, y + 20.5f, 10, true, Ink);
                x += size;
            }
            y += 27;
        }
    }

    /// <summary>Label over value, side by side; a new line when the next one does not fit.</summary>
    private static List<List<(string Label, string Value, float Width)>> FactLines(PdfTable table, float width, Pen pen)
    {
        var lines = new List<List<(string, string, float)>>();
        var left = 0f;
        foreach (var (label, text) in table.Facts)
        {
            var value = Break(text, width - 2 * Margin, 10, true, pen) is { Count: > 1 } parts ? parts[0].TrimEnd() + " …" : text;
            var size = Math.Max(pen.Measure(label, 7.5f, false), pen.Measure(value, 10, true)) + 22;
            if (lines.Count == 0 || size > left + 22)
            {
                lines.Add([]);
                left = width - 2 * Margin;
            }
            lines[^1].Add((label, value, size));
            left -= size;
        }
        return lines;
    }

    /// <summary>Numbers get the room they need; texts share the rest and are wrapped when it is too little.</summary>
    private static float[] Widths(PdfTable table, float available, Pen pen)
    {
        var sample = table.Rows.Take(MeasuredRows).ToList();
        var natural = table.Columns.Select((c, i) =>
        {
            var cells = sample.Count == 0 ? 0 : sample.Max(r => pen.Measure(r[i], 8.5f, false));
            var total = table.Totals.Count > 0 ? pen.Measure(table.Totals[i], 8.5f, true) : 0;
            var label = c.Label.Split(' ').Max(word => pen.Measure(word, 8.5f, true));
            return Math.Max(Math.Max(cells, total), Math.Max(label, Math.Min(pen.Measure(c.Label, 8.5f, true), 70))) + 2 * Pad;
        }).ToArray();
        var texts = Enumerable.Range(0, natural.Length).Where(i => !table.Columns[i].IsNumber).ToList();
        if (texts.Count == 0) texts = Enumerable.Range(0, natural.Length).ToList();
        var rest = available - natural.Where((_, i) => !texts.Contains(i)).Sum();
        var wanted = texts.Sum(i => natural[i]);
        if (wanted <= rest)
        {
            foreach (var i in texts) natural[i] += (rest - wanted) * natural[i] / wanted;
            return natural;
        }
        // Short texts (status, unit) keep their width; the long ones share what is left.
        var open = texts.OrderBy(i => natural[i]).ToList();
        while (open.Count > 0)
        {
            var share = rest / open.Count;
            var i = open[0];
            if (natural[i] > share)
            {
                foreach (var k in open) natural[k] = share;
                break;
            }
            rest -= natural[i];
            open.RemoveAt(0);
        }
        return natural;
    }

    private sealed record Row(IReadOnlyList<IReadOnlyList<string>> Cells, float Height);

    private static Row Wrap(IReadOnlyList<string> texts, IReadOnlyList<PdfColumn> columns, float[] widths, Pen pen, bool bold)
    {
        var cells = texts.Select((t, i) => Break(t, widths[i] - 2 * Pad, 8.5f, bold, pen)).ToList();
        return new Row(cells, (cells.Count == 0 ? 1 : cells.Max(c => Math.Max(1, c.Count))) * Line + 6);
    }

    private static void DrawRow(SKCanvas canvas, Row row, IReadOnlyList<PdfColumn> columns, float[] widths, float y, Pen pen, bool bold, SKColor color)
    {
        var x = Margin;
        for (var i = 0; i < row.Cells.Count; i++)
        {
            for (var l = 0; l < row.Cells[i].Count; l++)
            {
                var text = row.Cells[i][l];
                var left = columns[i].IsNumber ? x + widths[i] - Pad - pen.Measure(text, 8.5f, bold) : x + Pad;
                pen.Draw(canvas, text, left, y + 3 + (l + 1) * Line - 3.5f, 8.5f, bold, color);
            }
            x += widths[i];
        }
    }

    internal static IReadOnlyList<string> Break(string text, float width, float size, bool bold, Pen pen)
    {
        if (text.Length == 0) return [];
        if (pen.Measure(text, size, bold) <= width + 0.5f) return [text];
        var lines = new List<string>();
        var line = "";
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var longer = line.Length == 0 ? word : line + " " + word;
            if (pen.Measure(longer, size, bold) <= width)
            {
                line = longer;
                continue;
            }
            if (line.Length > 0) lines.Add(line);
            line = word;
            while (pen.Measure(line, size, bold) > width)
            {
                // One word wider than the column (order number, link): cut between whole letters, never inside a joined one.
                var letters = StringInfo.ParseCombiningCharacters(line);
                var fit = letters.Length - 1;
                while (fit > 1 && pen.Measure(line[..letters[fit]], size, bold) > width) fit--;
                if (fit < 1) break;
                lines.Add(line[..letters[fit]]);
                line = line[letters[fit]..];
            }
        }
        if (line.Length > 0) lines.Add(line);
        return lines;
    }

    private static SKTypeface Load(string file)
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream(assembly.GetManifestResourceNames().Single(n => n.EndsWith(file, StringComparison.Ordinal)))!;
        return SKTypeface.FromStream(stream) ?? throw new InvalidOperationException($"Font {file} cannot be read.");
    }

    /// <summary>Fonts, shapers and colours of one document; not shared between threads.</summary>
    internal sealed class Pen : IDisposable
    {
        private readonly SKShaper _regular = new(Regular), _bold = new(SemiBold);
        private readonly Dictionary<(float, bool), SKFont> _fonts = [], _digits = [];
        private readonly Dictionary<(string, float, bool), float> _measured = [];
        private readonly SKPaint _fill = new() { IsAntialias = true, Style = SKPaintStyle.Fill };
        private readonly SKPaint _stroke = new() { IsAntialias = true, Style = SKPaintStyle.Stroke };

        public SKPaint Fill(SKColor color) { _fill.Color = color; return _fill; }
        public SKPaint Stroke(SKColor color, float width) { _stroke.Color = color; _stroke.StrokeWidth = width; return _stroke; }

        public float Measure(string text, float size, bool bold)
        {
            if (text.Length == 0) return 0;
            if (_measured.TryGetValue((text, size, bold), out var width)) return width;
            width = Runs(text).Sum(run => run.Script switch
            {
                Script.Bangla => (bold ? _bold : _regular).Shape(run.Text, Font(size, bold)).Width,
                Script.Digits => Digits(size, bold).MeasureText(run.Text),
                _ => Font(size, bold).MeasureText(run.Text)
            });
            return _measured[(text, size, bold)] = width;
        }

        public void Draw(SKCanvas canvas, string text, float x, float y, float size, bool bold, SKColor color)
        {
            if (text.Length == 0) return;
            foreach (var (run, script) in Runs(text))
            {
                if (script == Script.Bangla) canvas.DrawShapedText(bold ? _bold : _regular, run, x, y, SKTextAlign.Left, Font(size, bold), Fill(color));
                else canvas.DrawText(run, x, y, SKTextAlign.Left, script == Script.Digits ? Digits(size, bold) : Font(size, bold), Fill(color));
                x += Measure(run, size, bold);
            }
        }

        private SKFont Font(float size, bool bold) => _fonts.TryGetValue((size, bold), out var font)
            ? font
            : _fonts[(size, bold)] = new SKFont(bold ? SemiBold : Regular, size) { Subpixel = true };

        private SKFont Digits(float size, bool bold) => _digits.TryGetValue((size, bold), out var font)
            ? font
            : _digits[(size, bold)] = new SKFont(bold ? DigitsSemiBold : DigitsRegular, size) { Subpixel = true };

        internal enum Script { Latin, Bangla, Digits }

        /// <summary>
        /// HarfBuzz takes one script for a whole text, the one of its first letter. "Potato ২ কেজি" would be shaped as Latin and
        /// the vowel signs would stand in the wrong place, so Bangla and other letters are drawn as separate pieces. Spaces and
        /// signs stay with the letters before them. Bangla digits have their own font: the ১ of Hind Siliguri is hard to read.
        /// </summary>
        internal static List<(string Text, Script Script)> Runs(string text)
        {
            var runs = new List<(string, Script)>();
            var start = 0;
            Script? current = null;
            for (var i = 0; i < text.Length; i++)
            {
                var next = text[i] switch
                {
                    >= '\u09E6' and <= '\u09EF' => Script.Digits,
                    >= '\u0980' and <= '\u09FF' => Script.Bangla,
                    var c when char.IsLetter(c) => Script.Latin,
                    _ => current is null or Script.Digits ? Script.Latin : current.Value // the digits font has only the digits
                };
                if (next == current) continue;
                if (current is not null)
                {
                    runs.Add((text[start..i], current.Value));
                    start = i;
                }
                current = next;
            }
            runs.Add((text[start..], current ?? Script.Latin));
            return runs;
        }

        public void Dispose()
        {
            _regular.Dispose();
            _bold.Dispose();
            _fill.Dispose();
            _stroke.Dispose();
            foreach (var font in _fonts.Values.Concat(_digits.Values)) font.Dispose();
        }
    }
}
