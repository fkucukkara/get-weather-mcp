using System.Security.Claims;
using GetWeatherMCP.Weather;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace GetWeatherMCP.Tests;

/// <summary>Boots the real app in memory with OpenWeatherMap stubbed and, optionally, JWT validation against a local key.</summary>
public sealed class WeatherServerFactory : WebApplicationFactory<Program>
{
    public const string TenantId = "11111111-1111-1111-1111-111111111111";
    public const string ClientId = "22222222-2222-2222-2222-222222222222";

    private static readonly SymmetricSecurityKey SigningKey = new("test-signing-key-test-signing-key-0123456789"u8.ToArray());

    public bool AuthEnabled { get; init; }

    internal Func<HttpRequestMessage, HttpResponseMessage> OpenWeatherMap { get; set; } =
        _ => StubHttpMessageHandler.Json(StubHttpMessageHandler.LondonPayload);

    public static string CreateToken(params string[] roles)
    {
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = $"https://login.microsoftonline.com/{TenantId}/v2.0",
            Audience = ClientId,
            Expires = DateTime.UtcNow.AddMinutes(5),
            SigningCredentials = new SigningCredentials(SigningKey, SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object> { ["roles"] = roles },
        };

        return new JsonWebTokenHandler().CreateToken(descriptor);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("OpenWeatherMap:ApiKey", "test-key");
        builder.UseSetting("Auth:Enabled", AuthEnabled.ToString());
        builder.UseSetting("Auth:TenantId", TenantId);
        builder.UseSetting("Auth:ClientId", ClientId);

        builder.ConfigureServices(services =>
        {
            services
                .AddHttpClient<IWeatherService, WeatherService>()
                .ConfigurePrimaryHttpMessageHandler(() => new StubHttpMessageHandler(request => OpenWeatherMap(request)));

            if (AuthEnabled)
            {
                // Validate against the local test key instead of fetching Entra metadata.
                services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
                {
                    options.Authority = null;
                    options.Configuration = new OpenIdConnectConfiguration();
                    options.TokenValidationParameters.IssuerSigningKey = SigningKey;
                });
            }
        });
    }
}
