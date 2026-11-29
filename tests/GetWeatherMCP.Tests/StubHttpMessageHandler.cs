using System.Net;
using System.Text;

namespace GetWeatherMCP.Tests;

/// <summary>Replaces the network: answers every request from a delegate and records the requests.</summary>
internal sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
{
    public List<Uri> Requests { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Requests.Add(request.RequestUri!);
        return Task.FromResult(responder(request));
    }

    public const string LondonPayload =
        """{"name":"London","sys":{"country":"GB"},"main":{"temp":14.2,"feels_like":13.1,"humidity":72},"weather":[{"description":"light rain"}],"wind":{"speed":5.1}}""";

    public static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    public static HttpResponseMessage Status(HttpStatusCode status) =>
        new(status) { Content = new StringContent("""{"cod":"x","message":"x"}""", Encoding.UTF8, "application/json") };
}
