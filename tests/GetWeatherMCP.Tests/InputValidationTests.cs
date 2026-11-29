using GetWeatherMCP.Weather;

namespace GetWeatherMCP.Tests;

public sealed class InputValidationTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    public void Blank_city_is_rejected(string? city)
    {
        var ex = Assert.Throws<WeatherException>(() => WeatherService.NormalizeCity(city));

        Assert.Equal(WeatherFailure.InvalidInput, ex.Failure);
    }

    [Fact]
    public void Overlong_city_is_rejected()
    {
        var ex = Assert.Throws<WeatherException>(
            () => WeatherService.NormalizeCity(new string('a', WeatherService.MaxCityLength + 1)));

        Assert.Equal(WeatherFailure.InvalidInput, ex.Failure);
    }

    [Theory]
    [InlineData("Lon\ndon")]
    [InlineData("Lon\0don")]
    public void Control_characters_are_rejected(string city)
    {
        var ex = Assert.Throws<WeatherException>(() => WeatherService.NormalizeCity(city));

        Assert.Equal(WeatherFailure.InvalidInput, ex.Failure);
    }

    [Theory]
    [InlineData("London", "London")]
    [InlineData("  Paris,FR  ", "Paris,FR")]
    [InlineData("São Paulo", "São Paulo")]
    public void Valid_city_is_trimmed(string input, string expected)
    {
        Assert.Equal(expected, WeatherService.NormalizeCity(input));
    }
}
