using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OrganicOption.Application.ApplicationLogic.ProfileLogic;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Infrastructure.Integrations;
using OrganicOption.Infrastructure.Integrations.Redis;
using OrganicOption.Infrastructure.Integrations.Storage;
using OrganicOption.Infrastructure.Persistence.Conventions;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Middlewares;

namespace OrganicOption.UnitTests;

/// <summary>Links to private pictures, virus scan, addresses without a server, wrong codes, broken off requests.</summary>
public class FileSafetyTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 27, 10, 59, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    // ---------------------------------------------------------------- links

    private static SignedFileLinks Links(Clock clock, string key = "key") => new(
        new LocalFileStorage(Options.Create(new FileStorageOptions { LocalRootPath = Path.GetTempPath() })),
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Security:FieldEncryptionKey"] = key, ["Keycloak:ApiBaseUrl"] = "https://api.test/" }).Build(), clock);

    [Fact]
    public void A_link_opens_the_picture_for_one_to_two_hours_and_only_unchanged()
    {
        const string stored = "/uploads/support/1/2026/12/a.jpg";
        var clock = new Clock();
        var links = Links(clock);
        var link = links.For(stored)!;
        Assert.StartsWith("https://api.test/api/File/Picture/", link);
        Assert.DoesNotContain(".jpg", link);
        var token = link[(link.LastIndexOf('/') + 1)..];
        Assert.Equal(stored, links.Open(token));

        // The same link within the hour, so the browser keeps the picture.
        clock.Now = clock.Now.AddSeconds(30);
        Assert.Equal(link, links.For(stored));

        Assert.Null(links.Open(token[..^1] + (token[^1] == 'A' ? 'B' : 'A')));
        Assert.Null(links.Open("short"));
        Assert.Null(Links(clock, "another key").Open(token));
        clock.Now = clock.Now.AddHours(1);
        Assert.Equal(stored, links.Open(token));
        clock.Now = clock.Now.AddMinutes(1);
        Assert.Null(links.Open(token));
    }

    [Theory]
    [InlineData("/uploads/products/1/a.jpg")]
    [InlineData("https://elsewhere.test/a.jpg")]
    [InlineData(null)]
    public void Public_addresses_stay_as_they_are(string? url) => Assert.Equal(url, Links(new Clock()).For(url));

    // ---------------------------------------------------------------- addresses

    [Fact]
    public void Addresses_are_kept_without_the_server()
    {
        var here = new FileAddresses("http://localhost:8333/pictures/");
        var stored = here.Shorten("http://localhost:8333/pictures/organic-option/dev/a.jpg");
        Assert.Equal("~/organic-option/dev/a.jpg", stored);
        Assert.Equal("https://cdn.test/organic-option/dev/a.jpg", new FileAddresses("https://cdn.test").Full(stored));
        Assert.Equal("https://elsewhere.test/a.jpg", here.Shorten("https://elsewhere.test/a.jpg"));
        Assert.Equal("https://elsewhere.test/a.jpg", here.Full("https://elsewhere.test/a.jpg"));
        Assert.Equal("x", new FileAddresses(null).Shorten("x"));
    }

    // ---------------------------------------------------------------- virus scan

    /// <summary>Speaks like clamd: reads the pieces of INSTREAM and says FOUND when the file holds "virus".</summary>
    private static async Task<string> ClamdAsync(TcpListener listener)
    {
        using var client = await listener.AcceptTcpClientAsync();
        await using var stream = client.GetStream();
        var command = new byte[10];
        await stream.ReadExactlyAsync(command);
        using var file = new MemoryStream();
        var size = new byte[4];
        while (true)
        {
            await stream.ReadExactlyAsync(size);
            var length = BinaryPrimitives.ReadInt32BigEndian(size);
            if (length == 0) break;
            var piece = new byte[length];
            await stream.ReadExactlyAsync(piece);
            file.Write(piece);
        }
        var text = Encoding.ASCII.GetString(file.ToArray());
        await stream.WriteAsync(Encoding.ASCII.GetBytes(text.Contains("virus") ? "stream: Test.Virus-1 FOUND\0" : "stream: OK\0"));
        return $"{Encoding.ASCII.GetString(command).TrimEnd('\0')}:{file.Length}";
    }

    private static ClamAvScanner Scanner(int port, string? host = "127.0.0.1", bool required = true) =>
        new(Options.Create(new VirusScanOptions { Host = host, Port = port, Required = required, TimeoutSeconds = 5 }), NullLogger<ClamAvScanner>.Instance);

    [Theory]
    [InlineData("%PDF-1.7 a scan", FileScanState.Clean, null)]
    [InlineData("%PDF-1.7 a virus", FileScanState.Infected, "Test.Virus-1")]
    public async Task The_scanner_gets_the_whole_file(string start, FileScanState state, string? finding)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var clamd = ClamdAsync(listener);
        using var file = new MemoryStream(Encoding.ASCII.GetBytes(start.PadRight(150_000)));
        Assert.Equal(new FileScan(state, finding), await Scanner(((IPEndPoint)listener.LocalEndpoint).Port).ScanAsync(file, default));
        Assert.Equal("zINSTREAM:150000", await clamd);
        Assert.Equal(0, file.Position);
    }

    [Fact]
    public async Task Without_an_answer_of_the_scanner_no_pdf_is_taken()
    {
        int free;
        using (var listener = new TcpListener(IPAddress.Loopback, 0))
        {
            listener.Start();
            free = ((IPEndPoint)listener.LocalEndpoint).Port;
        }
        using var file = new MemoryStream("%PDF-1.7 a scan"u8.ToArray());
        await Assert.ThrowsAsync<ServiceUnavailableException>(() => FileRules.EnsureSafePdfAsync(file, Scanner(free), default));
        await Assert.ThrowsAsync<ServiceUnavailableException>(() => FileRules.EnsureSafePdfAsync(file, Scanner(0, null), default));
        await FileRules.EnsureSafePdfAsync(file, Scanner(0, null, required: false), default); // local work
        Assert.Equal(0, file.Position);
    }

    [Theory]
    [InlineData("%PDF-1.7 /OpenAction << /S /JavaScript >>")]
    [InlineData("%PDF-1.7 /S /Launch /F (cmd.exe)")]
    [InlineData("%PDF-1.7 /Type /EmbeddedFile")]
    public async Task A_pdf_with_a_program_or_a_file_inside_is_refused(string text)
    {
        using var file = new MemoryStream(Encoding.ASCII.GetBytes(text));
        var refused = await Assert.ThrowsAsync<BadRequestException>(() => FileRules.EnsureSafePdfAsync(file, Scanner(0, null, required: false), default));
        Assert.Equal(ErrorMessages.PdfWithProgram, refused.Message);
    }

    // ---------------------------------------------------------------- wrong codes

    [Fact]
    public async Task Ten_different_wrong_codes_make_a_pause_of_ten_minutes()
    {
        var clock = new Clock();
        var codes = new MemoryWrongCodes(clock);
        var (me, other) = (Guid.NewGuid(), Guid.NewGuid());
        for (var i = 0; i < 30; i++) await codes.AddAsync(me, "SAME", default); // the cart asks again with every change
        for (var i = 0; i < 8; i++) await codes.AddAsync(me, $"CODE{i}", default);
        Assert.False(await codes.TooManyAsync(me, default));
        await codes.AddAsync(me, "CODE8", default);
        Assert.True(await codes.TooManyAsync(me, default));
        Assert.False(await codes.TooManyAsync(other, default));
        clock.Now = clock.Now.AddMinutes(10);
        Assert.False(await codes.TooManyAsync(me, default));
    }

    // ---------------------------------------------------------------- BE-174

    [Fact]
    public void A_request_the_browser_broke_off_is_not_an_error_of_the_server()
    {
        var open = new DefaultHttpContext();
        var gone = new DefaultHttpContext { RequestAborted = new CancellationToken(true) };
        Assert.True(ExceptionHandlerMiddleware.BrokenOff(new OperationCanceledException(), gone));
        Assert.True(ExceptionHandlerMiddleware.BrokenOff(new IOException("The client reset the request stream."), open));
        Assert.True(ExceptionHandlerMiddleware.BrokenOff(new Microsoft.AspNetCore.Connections.ConnectionResetException("reset"), open));
        // A slow query that was cancelled, or a full disk, is one.
        Assert.False(ExceptionHandlerMiddleware.BrokenOff(new OperationCanceledException(), open));
        Assert.False(ExceptionHandlerMiddleware.BrokenOff(new IOException("There is not enough space on the disk."), open));
        Assert.False(ExceptionHandlerMiddleware.BrokenOff(new InvalidOperationException(), gone));
    }
}
