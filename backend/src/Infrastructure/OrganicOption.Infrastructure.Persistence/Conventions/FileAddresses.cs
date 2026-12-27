using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using OrganicOption.Domain.Common;

namespace OrganicOption.Infrastructure.Persistence.Conventions;

/// <summary>
/// BR-127: <see cref="FileAddressAttribute"/> columns hold <c>~/</c> and the path of the file; the code sees the whole address.
/// Addresses of other places stay as they are.
/// </summary>
public sealed class FileAddresses
{
    public const string Mark = "~/";
    private readonly string? _base;

    /// <param name="publicBaseUrl">Null when no storage is known: addresses then stay as they are.</param>
    public FileAddresses(string? publicBaseUrl) => _base = string.IsNullOrWhiteSpace(publicBaseUrl) ? null : publicBaseUrl.TrimEnd('/') + "/";

    public string Shorten(string address) =>
        _base is not null && address.StartsWith(_base, StringComparison.OrdinalIgnoreCase) ? Mark + address[_base.Length..] : address;

    public string Full(string stored) => _base is not null && stored.StartsWith(Mark, StringComparison.Ordinal) ? _base + stored[Mark.Length..] : stored;

    internal static IEnumerable<IMutableProperty> Of(ModelBuilder model) => model.Model.GetEntityTypes().SelectMany(e => e.GetProperties()).Where(IsAddress);

    private static bool IsAddress(IReadOnlyProperty property) =>
        property.ClrType == typeof(string) && property.PropertyInfo?.IsDefined(typeof(FileAddressAttribute), false) == true;

    /// <summary>Shortens the addresses that were stored whole before. Can run again at every start; returns how many were changed.</summary>
    public async Task<int> ShortenExistingAsync(DbContext context, CancellationToken cancellationToken = default)
    {
        if (_base is null) return 0;
        var changed = 0;
        foreach (var entity in context.Model.GetEntityTypes().Where(e => e.GetTableName() is not null))
            foreach (var column in entity.GetProperties().Where(IsAddress).Select(p => p.GetColumnName()))
#pragma warning disable EF1002 // identifiers come from the EF model, values are parameters
                changed += await context.Database.ExecuteSqlRawAsync(
                    $"UPDATE \"{entity.GetSchema() ?? "public"}\".\"{entity.GetTableName()}\" SET \"{column}\" = {{0}} || substr(\"{column}\", {{1}}) WHERE starts_with(\"{column}\", {{2}})",
                    new object[] { Mark, _base.Length + 1, _base }, cancellationToken);
#pragma warning restore EF1002
        return changed;
    }
}
