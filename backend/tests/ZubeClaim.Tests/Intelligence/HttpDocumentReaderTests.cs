using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ZubeClaim.Domain.Intelligence;
using ZubeClaim.Infrastructure.Intelligence;

namespace ZubeClaim.Tests.Intelligence;

/// <summary>The reading service handles hostile files, so its answers are treated as if it had been taken over.</summary>
public sealed class HttpDocumentReaderTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
    private const string Good = """{"readerVersion":"reader-1","status":"Read","pages":1,"usedOcr":false,"fields":[{"name":"Total","status":"Found","value":"15000.00","page":1,"quote":"Total: 15,000.00","confidence":1.0}],"items":[{"code":"CONSULT","description":"Eye","quantity":1,"amount":"15000.00","page":1,"quote":"CONSULT Eye 1 15,000.00 15,000.00","confidence":1.0}]}""";

    [Fact]
    public async Task Good_answer_is_accepted_and_the_key_travels_only_in_its_header()
    {
        var service = new FakeService(HttpStatusCode.OK, Good);
        var reading = await Reader(service).ReadAsync("%PDF-"u8.ToArray(), Cancel);

        Assert.Equal((ReadingStatus.Read, 2), (reading!.Status, reading.Values.Count));
        Assert.Equal("a-test-key", Assert.Single(service.Last!.Headers.GetValues("X-Zubeclaim-Key")));
        Assert.Equal("http://127.0.0.1:8072/v1/read", service.Last.RequestUri!.ToString());
    }

    [Theory]
    [InlineData("\"page\":1,\"quote\":\"Total", "\"page\":2,\"quote\":\"Total")] // a page that does not exist
    [InlineData("\"quote\":\"Total: 15,000.00\"", "\"quote\":null")] // a value without its words
    [InlineData("\"quote\":\"Total: 15,000.00\"", "\"quote\":\"\\u0000\"")]
    [InlineData("\"value\":\"15000.00\"", "\"value\":\"-1\"")]
    [InlineData("\"value\":\"15000.00\"", "\"value\":\"all of it\"")]
    [InlineData("\"name\":\"Total\"", "\"name\":\"Approve\"")]
    [InlineData("\"name\":\"Total\"", "\"name\":\"7\"")]
    [InlineData("\"status\":\"Read\"", "\"status\":\"Approved\"")]
    [InlineData("\"confidence\":1.0}],\"items\"", "\"confidence\":7}],\"items\"")]
    [InlineData("\"quantity\":1", "\"quantity\":0")]
    [InlineData("\"quote\":\"CONSULT Eye", "\"quote\":\"SOMETHING Eye")] // the words do not contain the code
    [InlineData("\"pages\":1", "\"pages\":5000")]
    [InlineData("{\"readerVersion\"", "[{\"readerVersion\"")]
    public async Task Answer_with_one_wrong_part_is_rejected_as_a_whole(string part, string forged)
    {
        Assert.Contains(part, Good, StringComparison.Ordinal);
        var reading = await Reader(new FakeService(HttpStatusCode.OK, Good.Replace(part, forged, StringComparison.Ordinal))).ReadAsync([1], Cancel);
        Assert.Equal(ReadingStatus.Unreadable, reading!.Status);
        Assert.Empty(reading.Values);
    }

    [Fact]
    public async Task Service_that_is_off_wrong_or_without_a_key_means_wait()
    {
        Assert.Null(await Reader(new FakeService(HttpStatusCode.Unauthorized, "{}")).ReadAsync([1], Cancel));
        Assert.Null(await Reader(new FakeService(HttpStatusCode.InternalServerError, "secret text")).ReadAsync([1], Cancel));
        Assert.Null(await Reader(new FakeService(null, "")).ReadAsync([1], Cancel));
        var unused = new FakeService(HttpStatusCode.OK, Good);
        Assert.Null(await Reader(unused, key: null).ReadAsync([1], Cancel));
        Assert.Null(unused.Last); // without a key nothing is sent at all
    }

    [Theory]
    [InlineData("https://ai.example")]
    [InlineData("http://0.0.0.0:8072")]
    [InlineData("http://localhost.attacker.example:8072")]
    [InlineData("")]
    public void Documents_can_only_be_sent_to_this_computer(string address) =>
        Assert.True(new IntelligenceOptionsValidator().Validate(null, new IntelligenceOptions { Url = address }).Failed);

    [Fact]
    public async Task Score_outside_its_range_or_with_unknown_reasons_is_not_used()
    {
        var features = new HintFeatures(1, 0.1, 0, 0, 0, 90, 0, 1, 1);
        const string answer = """{"modelVersion":"m1","score":0.9,"standsOut":true,"contributions":[{"feature":"priceRatio","share":2.0},{"feature":"<script>","share":3.0},{"feature":"lines","share":-1.0}],"warnings":[]}""";
        var good = await Reader(new FakeService(HttpStatusCode.OK, answer)).ScoreAsync(features, Cancel);
        Assert.Equal(["priceRatio"], good!.MainReasons);
        Assert.Null(await Reader(new FakeService(HttpStatusCode.OK, answer.Replace("0.9", "9", StringComparison.Ordinal))).ScoreAsync(features, Cancel));
    }

    private static HttpDocumentReader Reader(FakeService service, string? key = "a-test-key") => new(new HttpClient(service),
        Options.Create(new IntelligenceOptions { Url = "http://127.0.0.1:8072", Key = key }), NullLogger<HttpDocumentReader>.Instance);

    private sealed class FakeService(HttpStatusCode? status, string text) : HttpMessageHandler
    {
        public HttpRequestMessage? Last { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Last = request;
            return status is { } code
                ? Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent(text, Encoding.UTF8, "application/json") })
                : throw new HttpRequestException("off");
        }
    }
}
