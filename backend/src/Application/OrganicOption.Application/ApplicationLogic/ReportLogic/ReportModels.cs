using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;
using FluentValidation;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Enums;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.ReportLogic;

/// <summary>What to show (BR-84). Days are Bangladesh days, both included; without days: the last 30 days.</summary>
public abstract class ReportRequest
{
    public const int MaxDays = 366;
    public const int MaxRowsInTable = 5_000;
    public const int MaxRowsInCsv = 50_000;

    public ReportKind Report { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    /// <summary>The order of an <see cref="ReportKind.OrderSlip"/>.</summary>
    public Guid? OrderId { get; set; }

    /// <summary>Set by the API, never by the client.</summary>
    [JsonIgnore] public int MaxRows { get; set; } = MaxRowsInTable;

    [JsonIgnore] internal DateOnly LastDay => To ?? BangladeshTime.Today;
    [JsonIgnore] internal DateOnly FirstDay => From ?? LastDay.AddDays(-29);
    [JsonIgnore] internal DateTimeOffset Start => BangladeshTime.StartOf(FirstDay);
    [JsonIgnore] internal DateTimeOffset End => BangladeshTime.StartOf(LastDay.AddDays(1));
}

public abstract class ReportRequestValidator<T> : AbstractValidator<T> where T : ReportRequest
{
    protected ReportRequestValidator()
    {
        RuleFor(x => x.Report).IsInEnum();
        RuleFor(x => x.OrderId).NotEmpty().When(x => x.Report == ReportKind.OrderSlip);
        RuleFor(x => x.To).Must((x, _) => x.FirstDay <= x.LastDay).WithMessage(ErrorMessages.ReportDaysOrder)
            .Must((x, _) => x.LastDay.DayNumber - x.FirstDay.DayNumber < ReportRequest.MaxDays).WithMessage(ErrorMessages.ReportTooLong)
            .When(x => x.Report != ReportKind.OrderSlip);
    }
}

public class ReportColumnModel
{
    public string Label { get; set; } = string.Empty;
    public ReportColumnType Type { get; set; }
}

public class ReportFactModel
{
    public string Label { get; set; } = string.Empty;
    public ReportColumnType Type { get; set; }
    public string? Value { get; set; }
}

/// <summary>
/// A table with everything needed to show, print or save it. Values are language-neutral texts: money and quantities
/// "1250.5", days "2026-12-23", times "2026-12-23T14:05" (Bangladesh time).
/// </summary>
public class ReportModel
{
    public ReportKind Report { get; set; }
    public string Title { get; set; } = string.Empty;
    /// <summary>Shop, rider or customer the report belongs to.</summary>
    public string Owner { get; set; } = string.Empty;
    public string? Details { get; set; }
    /// <summary>Null when the table shows the present state (product list) or one order.</summary>
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public DateTimeOffset GeneratedAt { get; set; }
    public IReadOnlyList<ReportFactModel> Facts { get; set; } = [];
    public IReadOnlyList<ReportColumnModel> Columns { get; set; } = [];
    public IReadOnlyList<IReadOnlyList<string?>> Rows { get; set; } = [];
    /// <summary>One value per column; empty when nothing is added up.</summary>
    public IReadOnlyList<string?> Totals { get; set; } = [];
    /// <summary>There are more rows than shown: choose a shorter period.</summary>
    public bool IsTruncated { get; set; }
}

/// <summary>Collects columns, rows and totals of one report in the language of the reader.</summary>
internal sealed class ReportBuilder
{
    private readonly ReportRequest _request;
    private readonly List<ReportColumnModel> _columns = [];
    private readonly List<bool> _summed = [];
    private readonly List<decimal> _sums = [];
    private readonly List<IReadOnlyList<string?>> _rows = [];
    private readonly List<ReportFactModel> _facts = [];
    private bool _truncated;

    public ReportBuilder(ReportRequest request, string locale)
    {
        _request = request;
        Locale = locale;
    }

    public string Locale { get; }
    public bool Bangla => Locale == "bn";
    public string Text(string en, string bn) => Bangla ? bn : en;
    public string Label<TEnum>(TEnum value) where TEnum : struct, Enum => EnumCatalogue.Label(value, Locale);
    public string Quantity(decimal quantity, ProductUnit unit) =>
        $"{BangladeshTime.Digits(quantity.ToString("0.###", CultureInfo.InvariantCulture), Bangla)} {Label(unit)}";

    public ReportBuilder Column(string en, string bn, ReportColumnType type = ReportColumnType.Text, bool total = false)
    {
        _columns.Add(new ReportColumnModel { Label = Text(en, bn), Type = type });
        _summed.Add(total);
        _sums.Add(0);
        return this;
    }

    public void Row(params object?[] cells)
    {
        if (cells.Length != _columns.Count) throw new InvalidOperationException($"{_request.Report}: {cells.Length} cells for {_columns.Count} columns.");
        if (_rows.Count >= _request.MaxRows)
        {
            _truncated = true;
            return;
        }
        for (var i = 0; i < cells.Length; i++)
            if (_summed[i] && cells[i] is { } value) _sums[i] += Convert.ToDecimal(value, CultureInfo.InvariantCulture);
        _rows.Add(cells.Select((c, i) => Neutral(c, _columns[i].Type)).ToList());
    }

    public ReportBuilder Fact(string en, string bn, object? value, ReportColumnType type = ReportColumnType.Text)
    {
        _facts.Add(new ReportFactModel { Label = Text(en, bn), Type = type, Value = Neutral(value, type) });
        return this;
    }

    public ReportModel Build(string owner, string? details, bool hasPeriod = true) => new()
    {
        Report = _request.Report, Title = Label(_request.Report), Owner = owner, Details = details, GeneratedAt = DateTimeOffset.UtcNow,
        From = hasPeriod ? _request.FirstDay : null, To = hasPeriod ? _request.LastDay : null, Facts = _facts, Columns = _columns, Rows = _rows,
        Totals = _rows.Count > 0 && _summed.Contains(true)
            ? _summed.Select((summed, i) => summed ? Neutral(_sums[i], _columns[i].Type) : null).ToList()
            : [],
        IsTruncated = _truncated
    };

    private static string? Neutral(object? value, ReportColumnType type) => value switch
    {
        null => null,
        string s => s,
        DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTimeOffset t => t.ToOffset(BangladeshTime.Offset).ToString(type == ReportColumnType.Date ? "yyyy-MM-dd" : "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture),
        double d => d.ToString("0.##", CultureInfo.InvariantCulture),
        IFormattable n => n.ToString(type == ReportColumnType.Money ? "0.00" : "0.###", CultureInfo.InvariantCulture),
        _ => value.ToString()
    };
}

/// <summary>CSV or PDF file of a report.</summary>
public sealed record ReportFile(byte[] Content, string ContentType, string FileName);

public enum ReportFormat { Csv = 1, Pdf = 2 }

public class ExportReportCommand : IRequest<ReportFile>
{
    public ReportModel Report { get; set; } = new();
    public ReportFormat Format { get; set; }

    public class Handler : IRequestHandler<ExportReportCommand, ReportFile>
    {
        private readonly ICoreService _service;
        private readonly IPdfTableRenderer _pdf;

        public Handler(ICoreService service, IPdfTableRenderer pdf)
        {
            _service = service;
            _pdf = pdf;
        }

        public Task<ReportFile> Handle(ExportReportCommand request, CancellationToken cancellationToken)
        {
            var report = request.Report;
            var name = SnakeCase.From(report.Report.ToString()).Replace('_', '-')
                       + (report.From is { } from && report.To is { } to ? $"-{from:yyyy-MM-dd}-{to:yyyy-MM-dd}" : $"-{BangladeshTime.Today:yyyy-MM-dd}");
            return Task.FromResult(request.Format == ReportFormat.Csv
                ? new ReportFile(ReportCsv.Write(report), "text/csv; charset=utf-8", name + ".csv")
                : new ReportFile(_pdf.Render(ReportText.ToPdf(report, _service.CurrentLocale == "bn")), "application/pdf", name + ".pdf"));
        }
    }
}

/// <summary>Plain numbers and ISO days, so a spreadsheet can calculate with them; UTF-8 with BOM, so Excel shows Bangla.</summary>
internal static class ReportCsv
{
    public static byte[] Write(ReportModel report)
    {
        var text = new StringBuilder();
        Line(text, report.Columns.Select(c => Cell(c.Label, ReportColumnType.Text)));
        foreach (var row in report.Rows) Line(text, row.Select((value, i) => Cell(value, report.Columns[i].Type)));
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(text.ToString())).ToArray();
    }

    private static void Line(StringBuilder text, IEnumerable<string> cells) => text.Append(string.Join(',', cells)).Append("\r\n");

    internal static string Cell(string? value, ReportColumnType type)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        if (type == ReportColumnType.DateTime) return value.Replace('T', ' ');
        if (type != ReportColumnType.Text) return value;
        // A name such as "=cmd()" must not run as a formula in a spreadsheet; a phone number keeps its first zero and "+".
        if (value[0] is '=' or '+' or '-' or '@' or '\t' or '\r') value = "'" + value;
        return value.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
    }
}

/// <summary>Values as people read them, for the PDF (the apps do the same on the screen).</summary>
internal static class ReportText
{
    public static PdfTable ToPdf(ReportModel report, bool bangla)
    {
        string T(string en, string bn) => bangla ? bn : en;
        string Day(DateOnly d) => Format(d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), ReportColumnType.Date, bangla);
        var lines = new List<string> { report.Owner };
        if (!string.IsNullOrWhiteSpace(report.Details)) lines.Add(report.Details);
        if (report.From is { } from && report.To is { } to) lines.Add(from == to ? Day(from) : $"{Day(from)} – {Day(to)}");
        var made = report.GeneratedAt.ToOffset(BangladeshTime.Offset).ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture);
        return new PdfTable
        {
            Title = report.Title, Lines = lines, Facts = report.Facts.Select(f => (f.Label, Format(f.Value, f.Type, bangla))).ToList(),
            Columns = report.Columns.Select(c => new PdfColumn(c.Label, c.Type is ReportColumnType.Money or ReportColumnType.Quantity or ReportColumnType.Number)).ToList(),
            Rows = report.Rows.Select(r => (IReadOnlyList<string>)r.Select((v, i) => Format(v, report.Columns[i].Type, bangla)).ToList()).ToList(),
            Totals = report.Totals.Select((v, i) => i == 0 && v is null ? T("Total", "মোট") : v is null ? "" : Format(v, report.Columns[i].Type, bangla)).ToList(),
            Note = report.IsTruncated ? T("Only the first rows are shown. Choose a shorter period.", "শুধু প্রথম সারিগুলো দেখানো হয়েছে। ছোট সময় বেছে নিন।") : null,
            EmptyText = T("Nothing in this period.", "এই সময়ে কিছু নেই।"), Brand = T("Organic Option", "অর্গানিক অপশন"),
            PageText = (page, of) => $"{T("Made on", "তৈরি")} {Format(made, ReportColumnType.DateTime, bangla)}   ·   "
                                     + BangladeshTime.Digits(T($"Page {page} of {of}", $"পৃষ্ঠা {page} / {of}"), bangla)
        };
    }

    public static string Format(string? value, ReportColumnType type, bool bangla)
    {
        if (string.IsNullOrEmpty(value)) return "–";
        switch (type)
        {
            case ReportColumnType.Date:
                return BangladeshTime.Day(DateTime.Parse(value, CultureInfo.InvariantCulture), bangla);
            case ReportColumnType.DateTime:
                var at = DateTime.Parse(value, CultureInfo.InvariantCulture);
                return $"{BangladeshTime.Day(at, bangla)}, {BangladeshTime.Digits(at.ToString("HH:mm", CultureInfo.InvariantCulture), bangla)}";
            case ReportColumnType.Money or ReportColumnType.Quantity or ReportColumnType.Number:
                var number = decimal.Parse(value, CultureInfo.InvariantCulture);
                var text = BangladeshTime.Digits(Math.Abs(number).ToString(type == ReportColumnType.Money ? "#,##0.00" : "#,##0.###", bangla ? Lakh : NumberFormatInfo.InvariantInfo), bangla);
                return (number < 0 ? "−" : "") + (type == ReportColumnType.Money ? "৳" : "") + text;
            default:
                return value;
        }
    }

    /// <summary>12,34,567 as usual in Bangla texts.</summary>
    private static readonly NumberFormatInfo Lakh = new() { NumberGroupSizes = [3, 2] };
}
