using GetWeatherMCP.Security;
using GetWeatherMCP.Tools;
using GetWeatherMCP.Weather;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using ModelContextProtocol.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

if (!builder.Environment.IsDevelopment())
{
    // One JSON document per log line for Log Analytics.
    builder.Logging.ClearProviders().AddJsonConsole();
}

builder.Services
    .AddOptions<WeatherOptions>()
    .BindConfiguration(WeatherOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services
    .AddHttpClient<IWeatherService, WeatherService>((sp, client) =>
        client.BaseAddress = new Uri(sp.GetRequiredService<IOptions<WeatherOptions>>().Value.BaseUrl))
    .AddStandardResilienceHandler();

builder.Services
    .AddMcpServer()
    .WithHttpTransport(options => options.SessionMode = HttpServerSessionMode.Stateless)
    .WithTools<WeatherTools>();

builder.Services.AddHealthChecks();

var auth = builder.Configuration.GetSection(AuthOptions.SectionName).Get<AuthOptions>() ?? new AuthOptions();
if (auth.Enabled)
{
    auth.EnsureValid();
    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(auth.Configure);
    builder.Services.AddAuthorizationBuilder().AddPolicy(AuthOptions.PolicyName, policy => policy
        .RequireAuthenticatedUser()
        .RequireClaim("roles", auth.RequiredRole));
}

var app = builder.Build();

app.MapHealthChecks("/healthz");

var mcp = app.MapMcp("/mcp");
if (auth.Enabled)
{
    app.UseAuthentication();
    app.UseAuthorization();
    mcp.RequireAuthorization(AuthOptions.PolicyName);
}
else
{
    app.Logger.LogWarning("Authentication is DISABLED. Use this only for local development.");
}

app.Run();

public partial class Program;
