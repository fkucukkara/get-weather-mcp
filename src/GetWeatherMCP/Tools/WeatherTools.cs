using System.ComponentModel;
using GetWeatherMCP.Weather;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace GetWeatherMCP.Tools;

[McpServerToolType]
internal sealed class WeatherTools(IWeatherService weatherService)
{
    [McpServerTool(Name = "GetCurrentWeather", ReadOnly = true, Idempotent = true, OpenWorld = true, UseStructuredContent = true)]
    [Description("Gets the current weather for a city: temperature and feels-like in Celsius, humidity, conditions and wind speed.")]
    public async Task<WeatherReport> GetCurrentWeather(
        [Description("City name, optionally followed by a country code, for example 'London' or 'Paris,FR'.")] string city,
        CancellationToken cancellationToken)
    {
        try
        {
            return await weatherService.GetCurrentWeatherAsync(city, cancellationToken);
        }
        catch (WeatherException ex)
        {
            // McpException messages are returned to the client as a tool error; other exceptions are masked.
            throw new McpException(ex.Message, ex);
        }
    }
}
