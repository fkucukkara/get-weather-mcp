using System.ComponentModel.DataAnnotations;

namespace GetWeatherMCP.Weather;

public sealed class WeatherOptions
{
    public const string SectionName = "OpenWeatherMap";

    [Required, Url]
    public string BaseUrl { get; set; } = "https://api.openweathermap.org";

    // Supplied via user-secrets locally and a Key Vault-backed secret in Azure; never committed.
    [Required]
    public string ApiKey { get; set; } = string.Empty;
}
