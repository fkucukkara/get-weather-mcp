namespace GetWeatherMCP.Weather;

public enum WeatherFailure
{
    InvalidInput,
    CityNotFound,
    ProviderUnavailable,
}

/// <summary>Expected failure whose <see cref="Exception.Message"/> is safe to show to MCP clients.</summary>
public sealed class WeatherException(WeatherFailure failure, string message) : Exception(message)
{
    public WeatherFailure Failure { get; } = failure;
}
