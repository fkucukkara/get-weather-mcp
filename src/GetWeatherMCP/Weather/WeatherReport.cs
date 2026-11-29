namespace GetWeatherMCP.Weather;

/// <summary>Weather snapshot returned to MCP clients.</summary>
public sealed record WeatherReport(
    string City,
    string Country,
    double TemperatureCelsius,
    double FeelsLikeCelsius,
    int HumidityPercent,
    string Description,
    double WindSpeedMetersPerSecond);
