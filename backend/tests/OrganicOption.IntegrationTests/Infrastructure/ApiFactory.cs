using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrganicOption.Common.Contracts;

namespace OrganicOption.IntegrationTests.Infrastructure;

/// <summary>
/// The real API in this process: its own Program, routes, sign-in, handlers and database code. Replaced are only the
/// services outside: Keycloak, the mail server, the card payments, the picture storage (a temporary folder).
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly Dictionary<string, string> _settings;

    public FakeCardPayments Cards { get; } = new();
    public FakeMobileBanking MobileBanking { get; } = new();
    public FakeSms Sms { get; } = new();

    /// <param name="settings">Beats appsettings.json and the environment, so no setting of this computer reaches a test.</param>
    public ApiFactory(string connectionString, params (string Key, string Value)[] settings)
    {
        _settings = new Dictionary<string, string>
        {
            ["ConnectionStrings:CoreDatabase"] = connectionString,
            ["ConnectionStrings:Redis"] = "",
            ["Database:MigrateOnStartup"] = "false",
            ["Keycloak:Authority"] = "", // no Keycloak: tokens are checked with the key below only
            ["Jwt:Issuer"] = TestTokens.Issuer,
            ["Jwt:Secret"] = TestTokens.Secret,
            ["AwsSettings:Provider"] = "Local",
            ["AwsSettings:LocalRootPath"] = Path.Combine(Path.GetTempPath(), "oo-integration-tests"),
            ["Routing:Provider"] = "None",
            ["Stripe:SecretKey"] = "",
            ["SslCommerz:StoreId"] = "", // the tests pay by hand (BR-95) and never call the sandbox
            ["RateLimiting:Global:PermitLimit"] = "100000",
            ["RateLimiting:Auth:PermitLimit"] = "100000", // all tests come from one address
            ["Serilog:MinimumLevel:Default"] = "Warning"
        };
        foreach (var (key, value) in settings) _settings[key] = value;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing"); // not "Development": that would read the user secrets of this computer
        foreach (var (key, value) in _settings) builder.UseSetting(key, value);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IIdentityProvider>();
            services.AddSingleton<IIdentityProvider, FakeIdentityProvider>();
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender, NoMail>();
            services.RemoveAll<ISmsSender>();
            services.AddSingleton<ISmsSender>(Sms);
            services.RemoveAll<IPaymentGateway>();
            services.AddSingleton<IPaymentGateway>(Cards);
            services.RemoveAll<IMobileBankingGateway>();
            services.AddSingleton<IMobileBankingGateway>(MobileBanking);
        });
    }

    /// <summary>Calls <c>api/{path}</c>; the answer is read as JSON whatever the status is.</summary>
    public async Task<Answer> SendAsync(HttpMethod method, string path, object? body = null, string? token = null)
    {
        using var request = new HttpRequestMessage(method, $"/api/{path}");
        request.Headers.Add("X-Locale", "en");
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null) request.Content = JsonContent.Create(body);
        using var client = CreateClient();
        using var response = await client.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        return new Answer((int)response.StatusCode, text, response.Headers.Age is not null);
    }

    /// <summary>A form with one picture, as the apps send it.</summary>
    public Task<Answer> UploadAsync(string path, string token, params (string Name, string Value)[] fields) => UploadAsync(path, token, Picture, fields);

    public async Task<Answer> UploadAsync(string path, string token, byte[] content, params (string Name, string Value)[] fields)
    {
        using var form = new MultipartFormDataContent();
        var picture = new ByteArrayContent(content);
        picture.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(picture, "file", "photo.png");
        foreach (var (name, value) in fields) form.Add(new StringContent(value), name);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/{path}") { Content = form };
        request.Headers.Add("X-Locale", "en");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var client = CreateClient();
        using var response = await client.SendAsync(request);
        return new Answer((int)response.StatusCode, await response.Content.ReadAsStringAsync(), false);
    }

    /// <summary>The smallest PNG there is: one pixel.</summary>
    public static byte[] Picture { get; } = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    /// <summary>Another file with a picture: what comes after the end of a PNG does not matter.</summary>
    public static byte[] OtherPicture { get; } = Picture.Concat(new byte[] { 1, 2, 3 }).ToArray();

    public Task<Answer> GetAsync(string path, string? token = null) => SendAsync(HttpMethod.Get, path, null, token);
    public Task<Answer> PostAsync(string path, object? body = null, string? token = null) => SendAsync(HttpMethod.Post, path, body ?? new { }, token);

    private sealed class NoMail : IEmailSender
    {
        public bool IsConfigured => false;
        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}

/// <param name="FromCache">The answer came from the output cache (it has an <c>Age</c>).</param>
public sealed record Answer(int Status, string Text, bool FromCache)
{
    public JsonElement Json => JsonDocument.Parse(Text).RootElement;

    /// <summary>The answer of a call that has to work; otherwise the test fails with what the API said.</summary>
    public JsonElement Ok()
    {
        Assert.True(Status == 200, $"Expected 200, got {Status}: {Text}");
        return Json;
    }
}
