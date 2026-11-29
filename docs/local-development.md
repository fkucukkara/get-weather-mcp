# Local development and testing

## Run the server

```powershell
dotnet user-secrets set "OpenWeatherMap:ApiKey" "<your-key>" --project src/GetWeatherMCP
dotnet run --project src/GetWeatherMCP
```

The `http` launch profile uses `ASPNETCORE_ENVIRONMENT=Development` on `http://localhost:5080`. `appsettings.Development.json`
sets `Auth:Enabled=false`, so no token is needed. User-secrets live outside the repository.

Without the Development profile (for example `--no-launch-profile`) the app runs as Production, auth is enforced, and it
refuses to start unless `Auth:TenantId` and `Auth:ClientId` are set. That is intentional.

Health check: `GET http://localhost:5080/healthz`.

## Test with MCP Inspector

```powershell
npx @modelcontextprotocol/inspector
```

1. Transport type: **Streamable HTTP**. URL: `http://localhost:5080/mcp`. Connect.
2. **Tools > List Tools** shows `GetCurrentWeather` with its input and output schema.
3. Run it with `London` (success), `Zzzxqwv` (city not found), and an empty value (validation error).

## Test with VS Code

[.vscode/mcp.json](../.vscode/mcp.json) registers the local server. Start it, then use Copilot Chat in agent mode and ask
"What is the weather in Paris?".

## Test with raw JSON-RPC

```powershell
$h = @{ Accept = 'application/json, text/event-stream' }
Invoke-WebRequest http://localhost:5080/mcp -Method Post -ContentType 'application/json' -Headers $h `
  -Body '{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"GetCurrentWeather","arguments":{"city":"London"}}}'
```

## Test Entra authentication locally

Enforce auth against a real app registration (see [deployment.md](deployment.md#1-entra-app-registration)):

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:Auth__Enabled = 'true'
$env:Auth__TenantId = '<tenant-id>'
$env:Auth__ClientId = '<server-app-client-id>'
dotnet run --project src/GetWeatherMCP
```

Get a token for a principal holding the `Mcp.Invoke` role (for example a service principal granted the role) and send it as
`Authorization: Bearer <token>`. Inspector supports custom headers under **Authentication**. Expected results: no token `401`,
token without the role `403`, token with the role `200`.

## Automated tests

```powershell
dotnet test
```

| Suite | Covers |
|---|---|
| `WeatherServiceTests` | Response mapping, URL escaping and `units=metric`, 404 handling, masked 401/429/5xx, malformed payloads, network failure, cancellation, no key in errors or logs |
| `InputValidationTests` | Blank, overlong and control-character input; trimming |
| `McpEndpointTests` | In-memory server driven by the real MCP client: tool listing, success, validation and provider errors, and the `401`/`403`/`200` auth matrix with locally signed tokens |

OpenWeatherMap is replaced with a stub `HttpMessageHandler`, so tests are deterministic and offline.

## Troubleshooting

| Symptom | Cause |
|---|---|
| `provider is currently unavailable` and `OpenWeatherMap rejected the configured API key (401)` in logs | Key is wrong or not yet activated (new keys can take up to a couple of hours) |
| Start-up error `ApiKey field is required` | Secret not set for this project; use the command above |
| Start-up error about `Auth:TenantId` | Running as Production without tenant/client IDs |
| `400` from `/mcp` | Missing `Accept: application/json, text/event-stream` header |
