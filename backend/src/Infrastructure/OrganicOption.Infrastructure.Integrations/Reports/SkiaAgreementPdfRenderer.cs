using OrganicOption.Common.Contracts;
using SkiaSharp;

namespace OrganicOption.Infrastructure.Integrations.Reports;

/// <summary>Draws a signed agreement on A4 pages with the fonts and the Bangla shaping of <see cref="SkiaPdfTableRenderer"/>.</summary>
public sealed class SkiaAgreementPdfRenderer : IAgreementPdfRenderer
{
    private const float Width = 595, Height = 842, Margin = 48, TextWidth = Width - 2 * Margin, Bottom = Height - Margin - 22;
    private const float SignatureWidth = 200, SignatureHeight = 80;
    private static readonly SKColor Green = SKColor.Parse("#2E7D32"), Ink = SKColor.Parse("#1F2A20"), Muted = SKColor.Parse("#5B6B5D"), Rule = SKColor.Parse("#D5DED6");

    /// <summary>One line of text at its place; the page is chosen when everything has been measured.</summary>
    private sealed record Line(string Text, float X, float Size, bool Bold, SKColor Color, float Height, string? Bullet = null);

    public bool IsSignature(byte[] png)
    {
        if (png.Length < 8 || !png.AsSpan(0, 4).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47 })) return false;
        using var data = SKData.CreateCopy(png);
        using var codec = SKCodec.Create(data);
        if (codec is null || codec.Info.Width is < 40 or > 3000 || codec.Info.Height is < 20 or > 3000) return false;
        using var picture = SKBitmap.Decode(codec);
        if (picture is null) return false;
        // Something must be drawn: a few dark, visible points are enough.
        var drawn = 0;
        for (var y = 0; y < picture.Height; y += 2)
            for (var x = 0; x < picture.Width; x += 2)
                if (picture.GetPixel(x, y) is { Alpha: > 100 } c && c.Red + c.Green + c.Blue < 500 && ++drawn >= 20) return true;
        return false;
    }

    public byte[] Render(AgreementPdf agreement)
    {
        using var pen = new SkiaPdfTableRenderer.Pen();
        var pages = new List<List<Line>> { new() };
        var y = Margin + 30;
        foreach (var line in Head(agreement, pen).Concat(Body(agreement.Body, pen))) Place(line);

        void Place(Line line)
        {
            // A heading never stands alone at the end of a page.
            var needed = line is { Bold: true, Size: > 11 } ? line.Height + 30 : line.Height;
            if (y + needed > Bottom)
            {
                pages.Add([]);
                y = Margin;
            }
            pages[^1].Add(line);
            y += line.Height;
        }

        var signature = 34 + SignatureHeight + agreement.SignatureLines.Count * 13;
        var signatureOnNewPage = y + signature > Bottom;
        var count = pages.Count + (signatureOnNewPage ? 1 : 0);
        var signatureTop = signatureOnNewPage ? Margin : y;

        using var stream = new MemoryStream();
        using (var document = SKDocument.CreatePdf(stream, new SKDocumentPdfMetadata { Title = agreement.Title, Creator = agreement.Brand, Creation = DateTime.UtcNow }))
        {
            for (var p = 0; p < count; p++)
            {
                var canvas = document.BeginPage(Width, Height);
                var top = Margin;
                if (p == 0)
                {
                    pen.Draw(canvas, agreement.Title, Margin, top + 14, 18, true, Green);
                    pen.Draw(canvas, agreement.Brand, Width - Margin - pen.Measure(agreement.Brand, 11, true), top + 14, 11, true, Muted);
                    canvas.DrawLine(Margin, top + 22, Width - Margin, top + 22, pen.Stroke(Green, 1));
                    top += 30;
                }
                foreach (var line in p < pages.Count ? pages[p] : [])
                {
                    if (line.Bullet is not null) pen.Draw(canvas, line.Bullet, line.X - 11, top + line.Size, line.Size, false, Green);
                    pen.Draw(canvas, line.Text, line.X, top + line.Size, line.Size, line.Bold, line.Color);
                    top += line.Height;
                }
                if (p == count - 1) DrawSignature(canvas, agreement, signatureTop, pen);
                var footer = agreement.PageText(p + 1, count);
                pen.Draw(canvas, footer, Width - Margin - pen.Measure(footer, 8, false), Height - Margin + 8, 8, false, Muted);
                document.EndPage();
            }
            document.Close();
        }
        return stream.ToArray();
    }

    private static void DrawSignature(SKCanvas canvas, AgreementPdf agreement, float top, SkiaPdfTableRenderer.Pen pen)
    {
        pen.Draw(canvas, agreement.SignatureLabel, Margin, top + 20, 11, true, Green);
        using var picture = SKImage.FromEncodedData(agreement.Signature);
        if (picture is not null)
        {
            var scale = Math.Min(SignatureWidth / picture.Width, SignatureHeight / picture.Height);
            canvas.DrawImage(picture, SKRect.Create(Margin, top + 26 + SignatureHeight - picture.Height * scale, picture.Width * scale, picture.Height * scale),
                new SKSamplingOptions(SKCubicResampler.Mitchell));
        }
        var y = top + 30 + SignatureHeight;
        canvas.DrawLine(Margin, y, Margin + SignatureWidth + 40, y, pen.Stroke(Ink, 0.7f));
        for (var i = 0; i < agreement.SignatureLines.Count; i++)
            pen.Draw(canvas, agreement.SignatureLines[i], Margin, y + 13 * (i + 1), i == 0 ? 10 : 8, i == 0, i == 0 ? Ink : Muted);
    }

    private static IEnumerable<Line> Head(AgreementPdf agreement, SkiaPdfTableRenderer.Pen pen)
    {
        foreach (var (label, value) in agreement.Facts)
        {
            var parts = SkiaPdfTableRenderer.Break($"{label}: {value}", TextWidth, 9.5f, false, pen);
            foreach (var part in parts) yield return new Line(part, Margin, 9.5f, false, Muted, 14);
        }
        yield return new Line(string.Empty, Margin, 9.5f, false, Rule, 10);
    }

    private static IEnumerable<Line> Body(string markdown, SkiaPdfTableRenderer.Pen pen)
    {
        foreach (var raw in markdown.ReplaceLineEndings("\n").Split('\n'))
        {
            var text = raw.Trim();
            if (text.Length == 0)
            {
                yield return new Line(string.Empty, Margin, 10, false, Ink, 6);
                continue;
            }
            var heading = text.StartsWith('#');
            var bullet = text.StartsWith("- ", StringComparison.Ordinal) || text.StartsWith("* ", StringComparison.Ordinal);
            var bold = heading || (text.StartsWith("**", StringComparison.Ordinal) && text.EndsWith("**", StringComparison.Ordinal));
            text = (heading ? text.TrimStart('#') : bullet ? text[2..] : text).Replace("**", string.Empty).Trim();
            var size = heading ? 12f : 10f;
            var left = bullet ? Margin + 14 : Margin;
            var first = true;
            foreach (var part in SkiaPdfTableRenderer.Break(text, Width - Margin - left, size, bold, pen))
            {
                yield return new Line(part, left, size, bold, heading ? Green : Ink, heading ? 19 : 15.5f, bullet && first ? "•" : null);
                first = false;
            }
        }
    }
}
