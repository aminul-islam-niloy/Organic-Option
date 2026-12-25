using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OrganicOption.Common.Contracts;
using OrganicOption.Infrastructure.Integrations;
using OrganicOption.Infrastructure.Integrations.Push;
using Xunit;

namespace OrganicOption.UnitTests;

public class FcmPushSenderTests
{
    private static readonly PushMessage Order = new("Order placed", "OO-1", "/orders/1", new Dictionary<string, string> { ["type"] = "OrderPlaced" }, Tag: "1");

    [Fact]
    public void Offer_is_data_only_and_short_lived()
    {
        var payload = FcmPushSender.Payload("t", Order with { DataOnly = true });

        Assert.Null(payload["notification"]);
        Assert.Equal("Order placed", payload["data"]!["title"]!.GetValue<string>());
        Assert.Equal("60", payload["webpush"]!["headers"]!["TTL"]!.GetValue<string>());
    }

    [Fact]
    public void Message_carries_the_page_to_open()
    {
        var payload = FcmPushSender.Payload("t", Order);

        Assert.Equal("Order placed", payload["notification"]!["title"]!.GetValue<string>());
        Assert.Equal("/orders/1", payload["data"]!["route"]!.GetValue<string>());
        Assert.Equal("OrderPlaced", payload["data"]!["type"]!.GetValue<string>());
        Assert.Equal("1", payload["data"]!["tag"]!.GetValue<string>());
    }

    [Fact]
    public async Task One_access_token_serves_many_messages_and_unknown_devices_come_back()
    {
        var google = new FakeGoogle(token => token == "gone" ? HttpStatusCode.NotFound : HttpStatusCode.OK);
        using var sender = Sender(google);

        Assert.Equal(new[] { "gone" }, await sender.SendAsync(new[] { "a", "gone", "b" }, Order, default));
        Assert.Empty(await sender.SendAsync(new[] { "a" }, Order, default));

        Assert.Equal(1, google.TokenRequests);
        Assert.Equal(4, google.Messages);
    }

    [Theory]
    [InlineData(404, "{}", true)]
    [InlineData(403, """{"error":{"details":[{"errorCode":"SENDER_ID_MISMATCH"}]}}""", true)]
    [InlineData(400, """{"error":{"status":"INVALID_ARGUMENT","details":[{"errorCode":"INVALID_ARGUMENT"},{"fieldViolations":[{"field":"message.token"}]}]}}""", true)]
    [InlineData(400, """{"error":{"status":"INVALID_ARGUMENT","details":[{"fieldViolations":[{"field":"message.webpush.headers"}]}]}}""", false)]
    [InlineData(400, "<html>", false)]
    [InlineData(400, "[]", false)]
    [InlineData(401, "{}", false)]
    [InlineData(503, """{"error":{"details":[{"fieldViolations":[{"field":"message.token"}]}]}}""", false)]
    public void Only_a_complaint_about_the_address_drops_the_device(int status, string error, bool unknown) =>
        Assert.Equal(unknown, FcmPushSender.IsUnknownDevice((HttpStatusCode)status, error));

    [Fact]
    public async Task Another_error_never_drops_a_device()
    {
        using var sender = Sender(new FakeGoogle(_ => HttpStatusCode.InternalServerError));

        Assert.Empty(await sender.SendAsync(new[] { "a" }, Order, default));
    }

    [Fact]
    public async Task Google_out_of_reach_does_not_throw_and_is_left_alone_for_a_while()
    {
        var google = new FakeGoogle(_ => throw new HttpRequestException("no network"));
        using var sender = Sender(google);

        Assert.Empty(await sender.SendAsync(new[] { "a" }, Order, default));
        Assert.Empty(await sender.SendAsync(new[] { "a" }, Order, default));

        Assert.Equal(3, google.Messages); // three tries of the first message, the second one is not tried in the pause
    }

    [Fact]
    public async Task A_request_without_an_answer_is_sent_again()
    {
        var lost = 2;
        var google = new FakeGoogle(_ => Interlocked.Decrement(ref lost) >= 0 ? throw new TaskCanceledException("too slow") : HttpStatusCode.OK);
        using var sender = Sender(google);

        Assert.Empty(await sender.SendAsync(new[] { "a" }, Order, default));
        Assert.Empty(await sender.SendAsync(new[] { "b" }, Order, default));

        Assert.Equal(4, google.Messages); // the third try arrived and there was no pause
    }

    [Theory]
    [InlineData("")]
    [InlineData("no/such/file.json")]
    [InlineData("{ not json")]
    [InlineData("{\"client_email\":\"a@b\"}")]
    public void Without_a_usable_account_push_is_off(string account)
    {
        using var sender = new FcmPushSender(new FakeGoogle(_ => HttpStatusCode.OK), Options.Create(new FcmOptions { ProjectId = "p", ServiceAccount = account }), NullLogger<FcmPushSender>.Instance);

        Assert.False(sender.IsConfigured);
    }

    [Fact]
    public void The_key_is_never_in_the_text_of_the_account()
    {
        var account = ServiceAccount.Load(Account(), out _)!;

        Assert.DoesNotContain("PRIVATE", account.ToString());
        Assert.DoesNotContain("PRIVATE", $"{account}");
    }

    private static string Account()
    {
        using var rsa = RSA.Create(2048);
        return JsonSerializer.Serialize(new { client_email = "push@example.test", private_key = rsa.ExportPkcs8PrivateKeyPem() });
    }

    private static FcmPushSender Sender(FakeGoogle google) =>
        new(google, Options.Create(new FcmOptions { ProjectId = "p", ServiceAccount = Account() }), NullLogger<FcmPushSender>.Instance) { Wait = (_, _) => Task.CompletedTask };

    /// <summary>Answers for the token and the message address; <c>answer</c> gets the device token.</summary>
    private sealed class FakeGoogle(Func<string, HttpStatusCode> answer) : HttpMessageHandler, IHttpClientFactory
    {
        private int _tokens, _messages;
        public int TokenRequests => _tokens;
        public int Messages => _messages;

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.Host == "oauth2.googleapis.com")
            {
                Interlocked.Increment(ref _tokens);
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"access_token":"x","expires_in":3600}""", System.Text.Encoding.UTF8, "application/json") };
            }
            Interlocked.Increment(ref _messages);
            var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!;
            return new HttpResponseMessage(answer(body["message"]!["token"]!.GetValue<string>())) { Content = new StringContent("{}") };
        }
    }
}
