using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace GetWeatherMCP.Weather;

internal sealed class WeatherService(
    HttpClient httpClient,
    IOptions<WeatherOptions> options,
    ILogger<WeatherService> logger) : IWeatherService
{
    internal const int MaxCityLength = 100;

    public async Task<WeatherReport> GetCurrentWeatherAsync(string? city, CancellationToken cancellationToken)
    {
        var normalizedCity = NormalizeCity(city);
        var apiKey = options.Value.ApiKey;
        var requestUri = $"data/2.5/weather?q={Uri.EscapeDataString(normalizedCity)}&units=metric&appid={Uri.EscapeDataString(apiKey)}";

        HttpResponseMessage response;
        try
        {
            response = await httpClient.GetAsync(requestUri, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Log the type only: never the request URI, which carries the API key.
            logger.LogWarning("OpenWeatherMap request failed: {ExceptionType}", ex.GetType().Name);
            throw ProviderUnavailable();
        }

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                throw new WeatherException(WeatherFailure.CityNotFound, $"City '{normalizedCity}' was not found.");
            }

            if (!response.IsSuccessStatusCode)
            {
                if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                {
                    logger.LogError("OpenWeatherMap rejected the configured API key ({StatusCode})", (int)response.StatusCode);
                }
                else
                {
                    logger.LogWarning("OpenWeatherMap returned {StatusCode}", (int)response.StatusCode);
                }

                throw ProviderUnavailable();
            }

            return await ReadReportAsync(response, normalizedCity, cancellationToken);
        }
    }

    internal static string NormalizeCity(string? city)
    {
        var trimmed = city?.Trim();

        if (string.IsNullOrEmpty(trimmed))
        {
            throw new WeatherException(WeatherFailure.InvalidInput, "City is required.");
        }

        if (trimmed.Length > MaxCityLength)
        {
            throw new WeatherException(WeatherFailure.InvalidInput, $"City must be at most {MaxCityLength} characters.");
        }

        if (trimmed.Any(char.IsControl))
        {
            throw new WeatherException(WeatherFailure.InvalidInput, "City contains invalid characters.");
        }

        return trimmed;
    }

    private async Task<WeatherReport> ReadReportAsync(HttpResponseMessage response, string requestedCity, CancellationToken cancellationToken)
    {
        OpenWeatherMapResponse? dto;
        try
        {
            dto = await response.Content.ReadFromJsonAsync<OpenWeatherMapResponse>(cancellationToken);
        }
        catch (JsonException)
        {
            logger.LogWarning("OpenWeatherMap returned a malformed payload");
            throw ProviderUnavailable();
        }

        if (dto?.Main is not { Temp: { } temp, FeelsLike: { } feelsLike, Humidity: { } humidity }
            || dto.Weather is not [{ } condition, ..])
        {
            logger.LogWarning("OpenWeatherMap payload is missing required fields");
            throw ProviderUnavailable();
        }

        return new WeatherReport(
            City: dto.Name ?? requestedCity,
            Country: dto.Sys?.Country ?? string.Empty,
            TemperatureCelsius: temp,
            FeelsLikeCelsius: feelsLike,
            HumidityPercent: humidity,
            Description: condition.Description ?? string.Empty,
            WindSpeedMetersPerSecond: dto.Wind?.Speed ?? 0);
    }

    private static WeatherException ProviderUnavailable() =>
        new(WeatherFailure.ProviderUnavailable, "The weather provider is currently unavailable. Try again later.");
}
