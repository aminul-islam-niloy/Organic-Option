namespace OrganicOption.Domain.Common;

/// <summary>
/// The address of a file in our storage. The database keeps it without the name of the server (<c>~/organic-option/…</c>) and the
/// persistence layer puts the present one in front (BR-127): when the pictures move, only a setting changes.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class FileAddressAttribute : Attribute;
