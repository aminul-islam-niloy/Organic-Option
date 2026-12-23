namespace OrganicOption.Common.Contracts;

/// <summary>A signed agreement ready to be drawn; every text is in the language it was signed in.</summary>
public sealed class AgreementPdf
{
    public string Title { get; init; } = string.Empty;
    public string Brand { get; init; } = "Organic Option";
    /// <summary>Label and value pairs above the text (shop, percent, version).</summary>
    public IReadOnlyList<(string Label, string Value)> Facts { get; init; } = [];
    /// <summary>Markdown: headings (##), lists (-) and **bold** lines.</summary>
    public string Body { get; init; } = string.Empty;
    public byte[] Signature { get; init; } = [];
    public string SignatureLabel { get; init; } = string.Empty;
    /// <summary>Lines under the signature (name, time, address of the device).</summary>
    public IReadOnlyList<string> SignatureLines { get; init; } = [];
    public Func<int, int, string> PageText { get; init; } = (page, of) => $"{page} / {of}";
}

public interface IAgreementPdfRenderer
{
    byte[] Render(AgreementPdf agreement);
    /// <summary>Whether the bytes are a PNG picture that is not empty and can be drawn on the document.</summary>
    bool IsSignature(byte[] png);
}
