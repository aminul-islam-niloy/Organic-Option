namespace OrganicOption.Common.Contracts;

/// <summary>A table ready to be drawn: every text is already in the reader's language and format.</summary>
public sealed class PdfTable
{
    public string Title { get; init; } = string.Empty;
    /// <summary>Lines under the title (shop, address, period).</summary>
    public IReadOnlyList<string> Lines { get; init; } = [];
    public IReadOnlyList<(string Label, string Value)> Facts { get; init; } = [];
    public IReadOnlyList<PdfColumn> Columns { get; init; } = [];
    public IReadOnlyList<IReadOnlyList<string>> Rows { get; init; } = [];
    /// <summary>One text per column, or empty when the table has no total line.</summary>
    public IReadOnlyList<string> Totals { get; init; } = [];
    public string? Note { get; init; }
    public string EmptyText { get; init; } = string.Empty;
    public string Brand { get; init; } = "Organic Option";
    /// <summary>Text at the bottom of each page, e.g. "Page 1 of 3".</summary>
    public Func<int, int, string> PageText { get; init; } = (page, of) => $"{page} / {of}";
}

/// <summary>Numbers are aligned right and never wrapped.</summary>
public sealed record PdfColumn(string Label, bool IsNumber);

public interface IPdfTableRenderer
{
    byte[] Render(PdfTable table);
}
