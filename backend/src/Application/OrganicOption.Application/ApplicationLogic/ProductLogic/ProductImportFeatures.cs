using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.ApplicationLogic.ReportLogic;
using OrganicOption.Application.Common;
using OrganicOption.Application.Services;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Enums;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.ProductLogic;

public enum ProductImportAction { Create = 1, Update = 2, Skip = 3, Error = 4 }

public class ProductImportRowModel
{
    /// <summary>Line in the file (the column names are line 1).</summary>
    public int Line { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Category { get; set; }
    public ProductUnit? Unit { get; set; }
    public decimal? UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal StockQuantity { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public ProductImportAction Action { get; set; }
    /// <summary>What is wrong, in the language of the reader.</summary>
    public List<string> Problems { get; set; } = [];

    [JsonIgnore] internal Guid CategoryId { get; set; }
    [JsonIgnore] internal string? Description { get; set; }
    [JsonIgnore] internal decimal? MinOrderQuantity { get; set; }
    [JsonIgnore] internal bool? RequiresPreservation { get; set; }
    [JsonIgnore] internal Guid? ProductId { get; set; }
}

public class ProductImportResult
{
    /// <summary>False = only checked, nothing written.</summary>
    public bool IsSaved { get; set; }
    public int Created { get; set; }
    public int Updated { get; set; }
    public int Skipped { get; set; }
    public int Errors { get; set; }
    /// <summary>Columns of the file that are not used (for example ids or pictures of the old site).</summary>
    public IReadOnlyList<string> UnusedColumns { get; set; } = [];
    public IReadOnlyList<ProductImportRowModel> Rows { get; set; } = [];
}

/// <summary>
/// Products from a CSV file into one shop (BR-85): the sample file, a product list saved from this app, or a table of the old
/// site. First only a check; with <see cref="Save"/> everything is written in one transaction or nothing at all.
/// </summary>
public class ImportProductsCommand : IRequest<ProductImportResult>
{
    public const int MaxRows = 1000;
    public const int MaxBytes = 2 * 1024 * 1024;

    /// <summary>Null = the caller's own shop; only admins may name another one.</summary>
    public Guid? ShopId { get; set; }
    public Stream Content { get; set; } = Stream.Null;
    public bool Save { get; set; }
    /// <summary>A product with the same name gets the price, stock … of the file; otherwise it is left as it is.</summary>
    public bool UpdateExisting { get; set; }
    /// <summary>New products can be bought at once; otherwise the farmer puts them on sale one by one.</summary>
    public bool PutOnSale { get; set; }
    /// <summary>Write the correct lines although others have mistakes.</summary>
    public bool IgnoreErrors { get; set; }
    /// <summary>For products without a date, or with a date in the past.</summary>
    public int ExpiresInDays { get; set; } = 7;

    public class Handler : IRequestHandler<ImportProductsCommand, ProductImportResult>
    {
        private static readonly Dictionary<string, string> Columns = Aliases(
            ("name", "name product productname নাম পণ্য পণ্যেরনাম"),
            ("category", "category producttype producttypes type ক্যাটাগরি ধরন"),
            ("unit", "unit quantitytype একক"),
            ("price", "price unitprice দাম"),
            ("discount", "discount discountpercent ছাড়"),
            ("stock", "stock quantity instock stockquantity স্টক স্টকেআছে"),
            ("minimum", "minorder minorderquantity minimumorder সর্বনিম্নঅর্ডার"),
            ("description", "description বিবরণ"),
            ("expires", "bestbefore expires expiresat expirationtime expirydate মেয়াদ"),
            ("cold", "keepcold requirespreservation preservationrequired ঠান্ডারাখতেহবে"));

        private static readonly Dictionary<string, ProductUnit> Units = EnumCatalogue.Members(typeof(ProductUnit))
            .SelectMany(m => new[] { m.Value, m.LabelEn, m.LabelBn }.Select(t => KeyValuePair.Create(Key(t), (ProductUnit)m.EnumValue)))
            .Concat(new Dictionary<string, ProductUnit>
            {
                ["pcs"] = ProductUnit.Item, ["pc"] = ProductUnit.Item, ["kilogram"] = ProductUnit.Kg, ["g"] = ProductUnit.Gram, ["gm"] = ProductUnit.Gram,
                ["litre"] = ProductUnit.Liter, ["l"] = ProductUnit.Liter
            })
            .DistinctBy(x => x.Key).ToDictionary(x => x.Key, x => x.Value);

        private static readonly string[] DayFormats = ["yyyy-MM-dd", "d/M/yyyy", "d-M-yyyy", "d.M.yyyy"];
        private static readonly string[] TimeFormats = ["yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd'T'HH:mm:ss", "d/M/yyyy HH:mm"];

        private readonly ICoreService _service;
        private readonly IPlatformSettings _settings;
        private readonly ITransactionRunner _transactions;
        private readonly IStockService _stock;
        private readonly IAgreements _agreements;

        public Handler(ICoreService service, IPlatformSettings settings, ITransactionRunner transactions, IStockService stock, IAgreements agreements)
        {
            _agreements = agreements;
            _service = service;
            _settings = settings;
            _transactions = transactions;
            _stock = stock;
        }

        public async Task<ProductImportResult> Handle(ImportProductsCommand request, CancellationToken cancellationToken)
        {
            if (request.ShopId is not null && !_service.IsAdmin) throw new ForbiddenException(ErrorMessages.ShopNotFound);
            var shopId = request.ShopId is { } id
                ? await _service.Context.Shops.Where(s => s.Id == id).Select(s => (Guid?)s.Id).FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException(ErrorMessages.ShopNotFound)
                : (await _service.GetMyShopAsync(cancellationToken)).Id;
            if (request.PutOnSale) await _agreements.EnsureSignedAsync(AgreementParty.Farmer, shopId, cancellationToken); // BR-86

            var lines = await ReadAsync(request.Content, cancellationToken);
            return await _transactions.RunAsync(ct => ImportAsync(request, shopId, lines, ct), cancellationToken);
        }

        private static async Task<List<(int Line, List<string> Cells)>> ReadAsync(Stream content, CancellationToken cancellationToken)
        {
            using var buffer = new MemoryStream();
            await content.CopyToAsync(buffer, cancellationToken);
            if (buffer.Length > MaxBytes) throw new BadRequestException(ErrorMessages.ImportTooLarge);
            var lines = Csv.Parse(Csv.Decode(buffer.ToArray()) ?? throw new BadRequestException(ErrorMessages.ImportNotCsv));
            if (lines.Count < 2) throw new BadRequestException(ErrorMessages.ImportEmpty);
            return lines.Count - 1 > MaxRows ? throw new BadRequestException(ErrorMessages.ImportTooManyRows) : lines;
        }

        private async Task<ProductImportResult> ImportAsync(ImportProductsCommand request, Guid shopId, List<(int Line, List<string> Cells)> lines, CancellationToken cancellationToken)
        {
            var header = lines[0].Cells;
            var columns = new Dictionary<string, int>();
            var unused = new List<string>();
            for (var i = 0; i < header.Count; i++)
                if (!Columns.TryGetValue(Key(header[i]), out var column) || !columns.TryAdd(column, i))
                    if (header[i].Length > 0) unused.Add(header[i]);
            if (new[] { "name", "category", "unit", "price" }.Any(c => !columns.ContainsKey(c))) throw new BadRequestException(ErrorMessages.ImportColumnsMissing);

            var categories = await _service.Context.ProductCategories.AsNoTracking().Where(c => c.IsActive).Select(c => new { c.Id, c.Name, c.NameBn, c.Slug }).ToListAsync(cancellationToken);
            var byCategory = categories.SelectMany(c => new[] { c.Name, c.NameBn, c.Slug }.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => (Key: Key(n!), Category: c)))
                .GroupBy(x => x.Key).ToDictionary(g => g.Key, g => g.First().Category);
            var existing = (await _service.Context.Products.AsNoTracking().Where(p => p.ShopId == shopId).Select(p => new { p.Id, p.Name, p.Status }).ToListAsync(cancellationToken))
                .GroupBy(p => Key(p.Name)).ToDictionary(g => g.Key, g => g.First());

            var bangla = _service.CurrentLocale == "bn";
            string T(string en, string bn) => bangla ? bn : en;
            var now = DateTimeOffset.UtcNow;
            var seen = new Dictionary<string, int>();
            var rows = new List<ProductImportRowModel>();
            foreach (var (line, cells) in lines.Skip(1))
            {
                string Cell(string column) => columns.TryGetValue(column, out var i) && i < cells.Count ? cells[i].Trim() : string.Empty;
                var row = new ProductImportRowModel { Line = line, Name = Unquoted(Cell("name")), Category = Cell("category"), Description = Unquoted(Cell("description")) is { Length: > 0 } d ? d : null };
                rows.Add(row);

                decimal? Number(string column, string en, string bn)
                {
                    var text = Cell(column);
                    if (text.Length == 0) return null;
                    if (ParseNumber(text) is { } number) return number;
                    row.Problems.Add(T($"{en}: \"{text}\" is not a number.", $"{bn}: \"{text}\" কোনো সংখ্যা নয়।"));
                    return null;
                }

                if (row.Name.Length == 0) row.Problems.Add(T("The name is missing.", "নাম নেই।"));
                else if (row.Name.Length > 200) row.Problems.Add(T("The name can have at most 200 letters.", "নাম সর্বোচ্চ ২০০ অক্ষরের হতে পারে।"));
                if (row.Description?.Length > 4000) row.Problems.Add(T("The description is too long.", "বিবরণ খুব বড়।"));
                if (byCategory.TryGetValue(Key(row.Category), out var category))
                {
                    row.CategoryId = category.Id;
                    row.Category = bangla ? category.NameBn ?? category.Name : category.Name;
                }
                else row.Problems.Add(row.Category.Length == 0 ? T("The category is missing.", "ক্যাটাগরি নেই।") : T($"There is no category \"{row.Category}\".", $"\"{row.Category}\" নামে কোনো ক্যাটাগরি নেই।"));
                if (Units.TryGetValue(Key(Cell("unit")), out var unit)) row.Unit = unit;
                else row.Problems.Add(T("Unit: use piece, kg, gram, liter or dozen.", "একক: পিস, কেজি, গ্রাম, লিটার বা ডজন লিখুন।"));

                row.UnitPrice = Number("price", "Price", "দাম");
                if (row.UnitPrice is null && Cell("price").Length == 0 || row.UnitPrice is <= 0 or >= 10_000_000)
                    row.Problems.Add(T("The price must be more than 0.", "দাম ০-এর বেশি হতে হবে।"));
                row.DiscountPercent = Number("discount", "Discount", "ছাড়") ?? 0;
                if (row.DiscountPercent is < 0 or > 90) row.Problems.Add(T("The discount must be from 0 to 90 %.", "ছাড় ০ থেকে ৯০ %-এর মধ্যে হতে হবে।"));
                row.StockQuantity = Math.Round(Number("stock", "Stock", "স্টক") ?? 0, 3);
                if (row.StockQuantity is < 0 or > 10_000_000) row.Problems.Add(T("The stock cannot be less than 0.", "স্টক ০-এর কম হতে পারে না।"));
                row.MinOrderQuantity = Number("minimum", "Smallest order", "সর্বনিম্ন অর্ডার");
                if (row.MinOrderQuantity <= 0) row.Problems.Add(T("The smallest order must be more than 0.", "সর্বনিম্ন অর্ডার ০-এর বেশি হতে হবে।"));
                row.RequiresPreservation = Cell("cold").Length == 0 ? null : Key(Cell("cold")) is "yes" or "true" or "1" or "হ্যাঁ";
                var expires = Cell("expires");
                var at = ParseTime(expires);
                if (expires.Length > 0 && at is null) row.Problems.Add(T($"Best before: write the day like 2026-12-31, not \"{expires}\".", $"মেয়াদ: তারিখ ২০২৬-১২-৩১ এভাবে লিখুন, \"{expires}\" নয়।"));
                row.ExpiresAt = at > now ? at : now.AddDays(request.ExpiresInDays);

                if (row.Name.Length > 0 && !seen.TryAdd(Key(row.Name), line))
                    row.Problems.Add(T($"The same name is already in line {seen[Key(row.Name)]}.", $"একই নাম {BangladeshTime.Digits(seen[Key(row.Name)].ToString(CultureInfo.InvariantCulture), true)} নম্বর লাইনে আছে।"));
                if (existing.TryGetValue(Key(row.Name), out var product))
                {
                    row.ProductId = product.Id;
                    if (product.Status == ProductStatus.Blocked && request.UpdateExisting) row.Problems.Add(T("This product is blocked.", "এই পণ্যটি ব্লক করা আছে।"));
                }
                row.Action = row.Problems.Count > 0 ? ProductImportAction.Error
                    : row.ProductId is null ? ProductImportAction.Create
                    : request.UpdateExisting ? ProductImportAction.Update : ProductImportAction.Skip;
            }

            var result = new ProductImportResult
            {
                Created = rows.Count(r => r.Action == ProductImportAction.Create), Updated = rows.Count(r => r.Action == ProductImportAction.Update),
                Skipped = rows.Count(r => r.Action == ProductImportAction.Skip), Errors = rows.Count(r => r.Action == ProductImportAction.Error), UnusedColumns = unused, Rows = rows
            };
            if (!request.Save) return result;
            if (result.Errors > 0 && !request.IgnoreErrors) throw new BadRequestException(ErrorMessages.ImportHasErrors);
            await SaveAsync(request, shopId, rows, now, cancellationToken);
            result.IsSaved = true;
            return result;
        }

        private async Task SaveAsync(ImportProductsCommand request, Guid shopId, List<ProductImportRowModel> rows, DateTimeOffset now, CancellationToken cancellationToken)
        {
            var updates = rows.Where(r => r.Action == ProductImportAction.Update).Select(r => r.ProductId!.Value).ToArray();
            if (updates.Length > 0) await _stock.LockProductsAsync(updates, cancellationToken);
            var products = await _service.Context.Products.Where(p => updates.Contains(p.Id)).ToDictionaryAsync(p => p.Id, cancellationToken);
            var bannedTerms = (await _settings.GetAsync(cancellationToken)).CatalogBannedTerms;
            var actor = _service.CurrentUser.UserId;
            var lowered = new List<Product>();
            foreach (var row in rows)
            {
                Product product;
                if (row.Action == ProductImportAction.Create)
                {
                    product = new Product { Id = Guid.NewGuid(), ShopId = shopId, Status = ProductStatus.Active, IsAvailable = request.PutOnSale, MinOrderQuantity = 1 };
                    _service.Context.Products.Add(product);
                }
                else if (row.Action != ProductImportAction.Update || !products.TryGetValue(row.ProductId!.Value, out product!)) continue;

                var isNew = row.Action == ProductImportAction.Create;
                var price = Money.Round(row.UnitPrice!.Value);
                var textChanged = isNew || product.CategoryId != row.CategoryId || (row.Description is not null && product.Description != row.Description);
                var priceChanged = isNew || product.UnitPrice != price || product.DiscountPercent != row.DiscountPercent || product.Unit != row.Unit;
                product.Name = isNew ? row.Name : product.Name;
                product.Description = row.Description ?? product.Description;
                product.CategoryId = row.CategoryId;
                product.Unit = row.Unit!.Value;
                product.UnitPrice = price;
                product.DiscountPercent = row.DiscountPercent;
                product.MinOrderQuantity = row.MinOrderQuantity ?? product.MinOrderQuantity;
                product.RequiresPreservation = row.RequiresPreservation ?? product.RequiresPreservation;
                product.ExpiresAt = row.ExpiresAt!.Value;
                product.ExpiryReminderSentAt = null;
                if (product.Status == ProductStatus.Expired) product.Status = ProductStatus.Active;
                if (textChanged) ProductModeration.MarkChanged(product, bannedTerms);

                var change = row.StockQuantity - product.StockQuantity;
                if (change != 0)
                    _stock.Move(product, change > 0 ? StockMovementType.Restock : StockMovementType.Adjustment, change, price, null, "Import", actor);
                if (change < 0) lowered.Add(product);
                if (priceChanged)
                    _service.Context.ProductPriceHistories.Add(new ProductPriceHistory
                    {
                        Id = Guid.NewGuid(), ProductId = product.Id, ShopId = shopId, CategoryId = product.CategoryId, Unit = product.Unit, UnitPrice = product.UnitPrice,
                        DiscountPercent = product.DiscountPercent, EffectivePrice = product.EffectiveUnitPrice, ChangedAt = now
                    });
            }
            await _service.Context.SaveChangesAsync(cancellationToken);
            foreach (var product in lowered) await _stock.ReleaseExcessHoldsAsync(product.Id, product.StockQuantity, cancellationToken);
        }

        /// <summary>Our own export writes 'text for names that look like a formula.</summary>
        private static string Unquoted(string text) => text.Length > 1 && text[0] == '\'' && text[1] is '=' or '+' or '-' or '@' ? text[1..] : text;

        private static Dictionary<string, string> Aliases(params (string Column, string Names)[] columns) =>
            columns.SelectMany(c => c.Names.Split(' ').Select(n => (Key: Key(n), c.Column))).DistinctBy(x => x.Key).ToDictionary(x => x.Key, x => x.Column);

        /// <summary>Same key for "Best before", "best_before" and "BestBefore"; Bangla letters in one of their two spellings.</summary>
        internal static string Key(string? text)
        {
            var key = new StringBuilder();
            foreach (var c in (text ?? string.Empty).Normalize(NormalizationForm.FormC).ToLowerInvariant())
                if (char.IsLetterOrDigit(c) || CharUnicodeInfo.GetUnicodeCategory(c) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark) key.Append(c);
            return key.ToString();
        }

        private static string Latin(string text) => string.Concat(text.Select(c => c is >= '০' and <= '৯' ? (char)('0' + (c - '০')) : c));

        private static decimal? ParseNumber(string text)
        {
            var clean = Latin(text).Replace("৳", "").Replace(",", "").Replace("%", "").Trim();
            return decimal.TryParse(clean, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) ? number : null;
        }

        /// <summary>Bangladesh time; a day alone lasts until its end. Old database exports have parts of a second.</summary>
        private static DateTimeOffset? ParseTime(string text)
        {
            var clean = Latin(text).Split('.') is { Length: 2 } parts && parts[0].Contains(':') ? parts[0] : Latin(text);
            if (DateOnly.TryParseExact(clean, DayFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)) return BangladeshTime.StartOf(day.AddDays(1)).AddMinutes(-1);
            return DateTime.TryParseExact(clean, TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) ? new DateTimeOffset(time, BangladeshTime.Offset).ToUniversalTime() : null;
        }
    }
}

public class ImportProductsCommandValidator : AbstractValidator<ImportProductsCommand>
{
    public ImportProductsCommandValidator() => RuleFor(x => x.ExpiresInDays).InclusiveBetween(1, 365);
}

/// <summary>A small file that shows the columns, with real category names.</summary>
public class GetProductImportSampleQuery : IRequest<ReportFile>
{
    public class Handler : IRequestHandler<GetProductImportSampleQuery, ReportFile>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<ReportFile> Handle(GetProductImportSampleQuery request, CancellationToken cancellationToken)
        {
            var bangla = _service.CurrentLocale == "bn";
            var categories = await _service.Context.ProductCategories.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
                .Select(c => bangla ? c.NameBn ?? c.Name : c.Name).Take(2).ToListAsync(cancellationToken);
            var day = BangladeshTime.Today.AddDays(5).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string[][] lines = bangla
                ? [["নাম", "ক্যাটাগরি", "একক", "দাম", "ছাড় %", "স্টক", "সর্বনিম্ন অর্ডার", "মেয়াদ", "ঠান্ডা রাখতে হবে", "বিবরণ"],
                   ["দেশি টমেটো", categories[0], "কেজি", "60", "0", "50", "1", day, "না", "আজ সকালে তোলা"], ["পুঁইশাক", categories[^1], "পিস", "25", "10", "40", "2", day, "না", ""]]
                : [["Name", "Category", "Unit", "Price", "Discount %", "Stock", "Min order", "Best before", "Keep cold", "Description"],
                   ["Local tomato", categories[0], "Kg", "60", "0", "50", "1", day, "no", "Picked this morning"], ["Malabar spinach", categories[^1], "Piece", "25", "10", "40", "2", day, "no", ""]];
            return new ReportFile(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(string.Join("\r\n", lines.Select(l => string.Join(',', l))) + "\r\n")).ToArray(),
                "text/csv; charset=utf-8", "products-sample.csv");
        }
    }
}
