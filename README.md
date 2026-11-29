# Weather MCP Server

[![CI](https://github.com/OWNER/get-weather-mcp-server/actions/workflows/ci.yml/badge.svg)](https://github.com/OWNER/get-weather-mcp-server/actions/workflows/ci.yml)

A minimal, production-minded [Model Context Protocol](https://modelcontextprotocol.io/) server built with the
official C# SDK. It exposes one tool, `GetCurrentWeather`, backed by the
[OpenWeatherMap Current Weather API](https://openweathermap.org/current), and is designed to be called by a
[Microsoft Foundry](https://learn.microsoft.com/azure/foundry/) agent over Streamable HTTP.

| | |
|---|---|
| Runtime | .NET 11, ASP.NET Core |
| MCP SDK | `ModelContextProtocol.AspNetCore` 2.4.0, Streamable HTTP, stateless |
| Auth | Microsoft Entra ID bearer token with app role `Mcp.Invoke` (no shared secrets) |
| Hosting | Azure Container Apps, provisioned with `azd` and Bicep |
| Secrets | OpenWeatherMap key in Key Vault, read through a managed identity |

## The tool

`GetCurrentWeather(city)` returns structured content:

```json
{
  "city": "London",
  "country": "GB",
  "temperatureCelsius": 14.2,
  "feelsLikeCelsius": 13.1,
  "humidityPercent": 72,
  "description": "light rain",
  "windSpeedMetersPerSecond": 5.1
}
```

Invalid input, an unknown city, or a provider outage returns an MCP tool error (`isError: true`) with a safe message.

## Quick start (local)

Prerequisites: .NET SDK 11, an [OpenWeatherMap API key](https://home.openweathermap.org/api_keys) (new keys can take up
to a couple of hours to activate), and Node.js for MCP Inspector.

```powershell
dotnet user-secrets set "OpenWeatherMap:ApiKey" "<your-key>" --project src/GetWeatherMCP
dotnet run --project src/GetWeatherMCP        # http://localhost:5080/mcp, auth disabled in Development
npx @modelcontextprotocol/inspector           # transport: Streamable HTTP, URL: http://localhost:5080/mcp
```

Run the tests (no network or API key needed; OpenWeatherMap is stubbed):

```powershell
dotnet test
```

More options, including VS Code and testing with Entra tokens, are in [docs/local-development.md](docs/local-development.md).

## Configuration

| Setting (env var form) | Purpose | Notes |
|---|---|---|
| `OpenWeatherMap:ApiKey` (`OpenWeatherMap__ApiKey`) | Provider API key | Required; the app fails to start without it |
| `OpenWeatherMap:BaseUrl` | Provider base URL | Default `https://api.openweathermap.org` |
| `Auth:Enabled` | Enforce Entra bearer tokens | Default `true`; `false` only in Development |
| `Auth:TenantId` / `Auth:ClientId` | Tenant and app registration of this server | GUIDs; required when auth is enabled |
| `Auth:RequiredRole` | App role the caller must hold | Default `Mcp.Invoke` |
| `AllowedHosts` | Host header allow-list | Set to the public FQDN in Azure |

## Repository layout

```text
src/GetWeatherMCP/        ASP.NET Core MCP server (tools, weather client, auth)
tests/GetWeatherMCP.Tests unit and in-memory integration tests
infra/                    Bicep for Container Apps, ACR, Key Vault, Log Analytics
docs/                     architecture, local development, deployment, Foundry integration
Dockerfile, azure.yaml    container build and azd service definition
```

## Documentation

- [Architecture and security](docs/architecture.md)
- [Local development and testing](docs/local-development.md)
- [Deploy to Azure](docs/deployment.md)
- [Connect a Foundry agent](docs/foundry-integration.md)

## Status and limitations

This is a proof of concept. The Foundry .NET SDK and the `azd ai` extension are in preview, and the Foundry MCP
connection flow can change. Foundry reaches the server over a public HTTPS endpoint; private networking is out of scope.
See [SECURITY.md](SECURITY.md) for reporting vulnerabilities. Licensed under the [MIT License](LICENSE).
