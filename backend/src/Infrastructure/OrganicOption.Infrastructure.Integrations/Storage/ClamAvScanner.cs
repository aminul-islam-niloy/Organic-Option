using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrganicOption.Common.Contracts;

namespace OrganicOption.Infrastructure.Integrations.Storage;

/// <summary>Section <c>VirusScan</c>.</summary>
public sealed class VirusScanOptions
{
    public const string Section = "VirusScan";
    /// <summary>Host of the ClamAV service (<c>clamd</c>). Empty = no scan.</summary>
    public string? Host { get; set; }
    public int Port { get; set; } = 3310;
    public int TimeoutSeconds { get; set; } = 20;
    /// <summary>True on the server: without an answer of the scanner no PDF is taken.</summary>
    public bool Required { get; set; }
}

/// <summary>ClamAV over TCP with its command INSTREAM: the file is sent in pieces, the answer is "stream: OK" or "stream: … FOUND".</summary>
public sealed class ClamAvScanner : IFileScanner
{
    private const int PieceSize = 64 * 1024;
    private readonly VirusScanOptions _options;
    private readonly ILogger<ClamAvScanner> _logger;

    public ClamAvScanner(IOptions<VirusScanOptions> options, ILogger<ClamAvScanner> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task<FileScan> ScanAsync(Stream content, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.Host)) return new FileScan(_options.Required ? FileScanState.NotAvailable : FileScanState.NotConfigured);
        var start = content.Position;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));
        try
        {
            var answer = await AskAsync(content, limit.Token);
            if (answer.EndsWith(" FOUND", StringComparison.Ordinal))
                return new FileScan(FileScanState.Infected, answer[(answer.IndexOf(':') + 1)..^" FOUND".Length].Trim());
            if (answer.EndsWith(": OK", StringComparison.Ordinal)) return new FileScan(FileScanState.Clean);
            _logger.LogError("The virus scanner answered {Answer}", answer);
        }
        catch (Exception ex) when (ex is SocketException or IOException || ex is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(ex, "The virus scanner at {Host}:{Port} does not answer", _options.Host, _options.Port);
        }
        finally
        {
            content.Position = start;
        }
        return new FileScan(FileScanState.NotAvailable);
    }

    private async Task<string> AskAsync(Stream content, CancellationToken cancellationToken)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(_options.Host!, _options.Port, cancellationToken);
        await using var stream = client.GetStream();
        await stream.WriteAsync("zINSTREAM\0"u8.ToArray(), cancellationToken);
        var piece = new byte[4 + PieceSize];
        int read;
        while ((read = await content.ReadAtLeastAsync(piece.AsMemory(4), PieceSize, false, cancellationToken)) > 0)
        {
            BinaryPrimitives.WriteInt32BigEndian(piece, read);
            await stream.WriteAsync(piece.AsMemory(0, 4 + read), cancellationToken);
        }
        await stream.WriteAsync(new byte[4], cancellationToken); // a piece of length 0 is the end
        using var answer = new MemoryStream();
        await stream.CopyToAsync(answer, cancellationToken);
        return Encoding.UTF8.GetString(answer.ToArray()).TrimEnd('\0', '\n');
    }
}
