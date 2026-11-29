using System.Net;
using GetWeatherMCP.Weather;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GetWeatherMCP.Tests;

public sealed class WeatherServiceTests
{
    private const string ApiKey = "super-secret-key";

    private readonly CapturingLogger<WeatherService> _logger = new();

    private WeatherService CreateService(StubHttpMessageHandler handler) =>
        new(
            new HttpClient(handler) { BaseAddress = new Uri("https://api.openweathermap.org") },
            Options.Create(new WeatherOptions { ApiKey = ApiKey }),
            _logger);

    [Fact]
    public async Task Maps_provider_payload_to_report()
    {
        var handler = new StubHttpMessageHandler(_ => StubHttpMessageHandler.Json(StubHttpMessageHandler.LondonPayload));

        var report = await CreateService(handler).GetCurrentWeatherAsync("London", CancellationToken.None);

        Assert.Equal(new WeatherReport("London", "GB", 14.2, 13.1, 72, "light rain", 5.1), report);
    }

    [Fact]
    public async Task Requests_metric_units_and_escapes_the_city()
    {
        var handler = new StubHttpMessageHandler(_ => StubHttpMessageHandler.Json(StubHttpMessageHandler.LondonPayload));

        await CreateService(handler).GetCurrentWeatherAsync("  São Paulo,BR ", CancellationToken.None);

        var uri = Assert.Single(handler.Requests);
        Assert.Equal("/data/2.5/weather", uri.AbsolutePath);
        Assert.Contains("q=S%C3%A3o%20Paulo%2CBR", uri.Query);
        Assert.Contains("units=metric", uri.Query);
        Assert.Contains($"appid={ApiKey}", uri.Query);
    }

    [Fact]
    public async Task Unknown_city_is_reported_as_not_found()
    {
        var handler = new StubHttpMessageHandler(_ => StubHttpMessageHandler.Status(HttpStatusCode.NotFound));

        var ex = await Assert.ThrowsAsync<WeatherException>(
            () => CreateService(handler).GetCurrentWeatherAsync("Atlantis", CancellationToken.None));

        Assert.Equal(WeatherFailure.CityNotFound, ex.Failure);
        Assert.Contains("Atlantis", ex.Message);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task Provider_errors_are_masked_and_never_leak_the_api_key(HttpStatusCode status)
    {
        var handler = new StubHttpMessageHandler(_ => StubHttpMessageHandler.Status(status));

        var ex = await Assert.ThrowsAsync<WeatherException>(
            () => CreateService(handler).GetCurrentWeatherAsync("London", CancellationToken.None));

        Assert.Equal(WeatherFailure.ProviderUnavailable, ex.Failure);
        Assert.DoesNotContain(ApiKey, ex.Message);
        Assert.DoesNotContain(_logger.Messages, m => m.Contains(ApiKey));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"name":"London"}""")]
    [InlineData("""{"main":{"temp":1,"feels_like":1,"humidity":1},"weather":[]}""")]
    public async Task Malformed_or_incomplete_payload_is_a_provider_failure(string body)
    {
        var handler = new StubHttpMessageHandler(_ => StubHttpMessageHandler.Json(body));

        var ex = await Assert.ThrowsAsync<WeatherException>(
            () => CreateService(handler).GetCurrentWeatherAsync("London", CancellationToken.None));

        Assert.Equal(WeatherFailure.ProviderUnavailable, ex.Failure);
    }

    [Fact]
    public async Task Network_failure_is_masked_and_never_leaks_the_api_key()
    {
        var handler = new StubHttpMessageHandler(_ => throw new HttpRequestException($"boom https://x?appid={ApiKey}"));

        var ex = await Assert.ThrowsAsync<WeatherException>(
            () => CreateService(handler).GetCurrentWeatherAsync("London", CancellationToken.None));

        Assert.Equal(WeatherFailure.ProviderUnavailable, ex.Failure);
        Assert.DoesNotContain(ApiKey, ex.Message);
        Assert.DoesNotContain(_logger.Messages, m => m.Contains(ApiKey));
    }

    [Fact]
    public async Task Caller_cancellation_propagates()
    {
        var handler = new StubHttpMessageHandler(_ => StubHttpMessageHandler.Json(StubHttpMessageHandler.LondonPayload));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CreateService(handler).GetCurrentWeatherAsync("London", cts.Token));
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Messages.Add(formatter(state, exception));
            if (exception is not null)
            {
                Messages.Add(exception.ToString());
            }
        }
    }
}
