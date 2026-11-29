using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace GetWeatherMCP.Tests;

public sealed class McpEndpointTests
{
    private static async Task<McpClient> ConnectAsync(HttpClient httpClient)
    {
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri("http://localhost/mcp"),
                TransportMode = HttpTransportMode.StreamableHttp,
            },
            httpClient,
            ownsHttpClient: false);

        return await McpClient.CreateAsync(transport);
    }

    private static string Text(CallToolResult result) =>
        Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;

    [Fact]
    public async Task Lists_the_GetCurrentWeather_tool()
    {
        await using var factory = new WeatherServerFactory();
        await using var client = await ConnectAsync(factory.CreateClient());

        var tools = await client.ListToolsAsync();

        var tool = Assert.Single(tools);
        Assert.Equal("GetCurrentWeather", tool.Name);
        Assert.Contains("city", tool.JsonSchema.GetRawText());
    }

    [Fact]
    public async Task Returns_structured_weather_for_a_city()
    {
        await using var factory = new WeatherServerFactory();
        await using var client = await ConnectAsync(factory.CreateClient());

        var result = await client.CallToolAsync("GetCurrentWeather", new Dictionary<string, object?> { ["city"] = "London" });

        Assert.NotEqual(true, result.IsError);
        using var json = JsonDocument.Parse(Text(result));
        var root = json.RootElement;
        Assert.Equal("London", root.GetProperty("city").GetString());
        Assert.Equal("GB", root.GetProperty("country").GetString());
        Assert.Equal(14.2, root.GetProperty("temperatureCelsius").GetDouble());
        Assert.Equal(13.1, root.GetProperty("feelsLikeCelsius").GetDouble());
        Assert.Equal(72, root.GetProperty("humidityPercent").GetInt32());
        Assert.Equal("light rain", root.GetProperty("description").GetString());
        Assert.Equal(5.1, root.GetProperty("windSpeedMetersPerSecond").GetDouble());
    }

    [Fact]
    public async Task Blank_city_returns_a_tool_error()
    {
        await using var factory = new WeatherServerFactory();
        await using var client = await ConnectAsync(factory.CreateClient());

        var result = await client.CallToolAsync("GetCurrentWeather", new Dictionary<string, object?> { ["city"] = "   " });

        Assert.True(result.IsError);
        Assert.Contains("City is required", Text(result));
    }

    [Fact]
    public async Task Unknown_city_returns_a_tool_error()
    {
        await using var factory = new WeatherServerFactory
        {
            OpenWeatherMap = _ => StubHttpMessageHandler.Status(HttpStatusCode.NotFound),
        };
        await using var client = await ConnectAsync(factory.CreateClient());

        var result = await client.CallToolAsync("GetCurrentWeather", new Dictionary<string, object?> { ["city"] = "Atlantis" });

        Assert.True(result.IsError);
        Assert.Contains("Atlantis", Text(result));
    }

    [Fact]
    public async Task Provider_outage_returns_a_masked_tool_error()
    {
        await using var factory = new WeatherServerFactory
        {
            OpenWeatherMap = _ => StubHttpMessageHandler.Status(HttpStatusCode.Unauthorized),
        };
        await using var client = await ConnectAsync(factory.CreateClient());

        var result = await client.CallToolAsync("GetCurrentWeather", new Dictionary<string, object?> { ["city"] = "London" });

        Assert.True(result.IsError);
        var text = Text(result);
        Assert.Contains("unavailable", text);
        Assert.DoesNotContain("test-key", text);
    }

    [Fact]
    public async Task Health_endpoint_is_anonymous()
    {
        await using var factory = new WeatherServerFactory { AuthEnabled = true };

        var response = await factory.CreateClient().GetAsync("/healthz");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Mcp_endpoint_rejects_requests_without_a_token()
    {
        await using var factory = new WeatherServerFactory { AuthEnabled = true };

        var response = await factory.CreateClient().PostAsJsonAsync("/mcp", new { jsonrpc = "2.0", id = 1, method = "tools/list" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Mcp_endpoint_rejects_tokens_without_the_required_role()
    {
        await using var factory = new WeatherServerFactory { AuthEnabled = true };
        var http = factory.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", WeatherServerFactory.CreateToken("Other.Role"));

        var response = await http.PostAsJsonAsync("/mcp", new { jsonrpc = "2.0", id = 1, method = "tools/list" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Mcp_endpoint_accepts_tokens_with_the_required_role()
    {
        await using var factory = new WeatherServerFactory { AuthEnabled = true };
        var http = factory.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", WeatherServerFactory.CreateToken("Mcp.Invoke"));
        await using var client = await ConnectAsync(http);

        var result = await client.CallToolAsync("GetCurrentWeather", new Dictionary<string, object?> { ["city"] = "London" });

        Assert.NotEqual(true, result.IsError);
    }
}
