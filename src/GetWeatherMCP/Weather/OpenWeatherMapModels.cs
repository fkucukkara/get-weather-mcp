using System.Text.Json.Serialization;

namespace GetWeatherMCP.Weather;

// Subset of the OpenWeatherMap "Current weather data" response (units=metric).
internal sealed record OpenWeatherMapResponse(
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("sys")] OpenWeatherMapSys? Sys,
    [property: JsonPropertyName("main")] OpenWeatherMapMain? Main,
    [property: JsonPropertyName("weather")] IReadOnlyList<OpenWeatherMapCondition>? Weather,
    [property: JsonPropertyName("wind")] OpenWeatherMapWind? Wind);

internal sealed record OpenWeatherMapSys([property: JsonPropertyName("country")] string? Country);

internal sealed record OpenWeatherMapMain(
    [property: JsonPropertyName("temp")] double? Temp,
    [property: JsonPropertyName("feels_like")] double? FeelsLike,
    [property: JsonPropertyName("humidity")] int? Humidity);

internal sealed record OpenWeatherMapCondition([property: JsonPropertyName("description")] string? Description);

internal sealed record OpenWeatherMapWind([property: JsonPropertyName("speed")] double? Speed);
