namespace GetWeatherMCP.Weather;

public interface IWeatherService
{
    /// <exception cref="WeatherException">Input is invalid, the city is unknown, or the provider failed.</exception>
    Task<WeatherReport> GetCurrentWeatherAsync(string? city, CancellationToken cancellationToken);
}
