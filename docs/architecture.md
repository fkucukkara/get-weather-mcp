# Architecture and security

## Overview

```mermaid
flowchart LR
    Agent["Foundry agent"] -->|"MCP tool call"| Conn["Project connection<br/>(project managed identity)"]
    Conn -->|"HTTPS + Entra token<br/>role: Mcp.Invoke"| App["Container App<br/>/mcp (Streamable HTTP, stateless)"]
    App -->|"typed HttpClient + resilience"| OWM["OpenWeatherMap API"]
    App -.->|"secret reference<br/>(user-assigned identity)"| KV["Key Vault"]
    App -.->|"console JSON logs"| LA["Log Analytics"]
```

## Components

| Component | Responsibility |
|---|---|
| `Tools/WeatherTools` | MCP layer. Declares `GetCurrentWeather`, delegates to `IWeatherService`, converts `WeatherException` into a client-safe tool error. |
| `Weather/WeatherService` | The only code that talks to OpenWeatherMap. Validates and normalizes the city, calls the API with `units=metric`, maps the response to `WeatherReport`, and masks provider failures. |
| `Weather/*` DTOs | Typed OpenWeatherMap payload and the public `WeatherReport` contract. |
| `Security/AuthOptions` | Entra JWT validation settings (issuers, audiences, role claim). |
| `Program.cs` | Composition root: options with start-up validation, `IHttpClientFactory` + standard resilience handler, MCP transport, auth, health check. |

The MCP layer never sees HTTP details, and the weather client never references the MCP SDK.

## Design decisions

- **Streamable HTTP, stateless.** No session affinity, so replicas scale freely. The tool needs no server-to-client requests.
- **Standard resilience handler** on the provider client: attempt timeout, retries on transient errors, circuit breaker. Total time stays well under Foundry's 100 s limit for non-streaming MCP calls.
- **Fail fast.** Missing API key or, when auth is enabled, missing tenant/client IDs stop the app at start-up.
- **One warm replica** (`minReplicas: 1`) avoids cold starts on interactive calls.

## Security model

| Concern | Control |
|---|---|
| Caller authentication | JWT bearer validation against `login.microsoftonline.com/{tenant}/v2.0`. Audience is the server's client ID or `api://{clientId}`; both v1 and v2 issuers are accepted. |
| Caller authorization | The token must carry the app role `Mcp.Invoke` (`roles` claim). Only the Foundry project's managed identity is assigned this role. |
| Provider secret | The OpenWeatherMap key is stored in Key Vault and injected as a Container App secret reference through a user-assigned managed identity (`Key Vault Secrets User`). It is never in source, images, or logs. |
| Secret leakage | The provider API takes the key as a query parameter, so the `System.Net.Http.HttpClient` log category is raised to `Warning` and exceptions are logged by type only. Tests assert the key never appears in errors or logs. |
| Error disclosure | Clients receive generic provider errors; details go to server logs only. |
| Host header attacks | `AllowedHosts` is pinned to the public FQDN (not `*`); health probes send that `Host` header. |
| Transport | HTTPS only at the ingress (`allowInsecure: false`); the container runs as a non-root user. |
| Image pull | ACR admin user disabled; pulls use the managed identity (`AcrPull`). |

Auth can be turned off with `Auth:Enabled=false` for local runs; the server logs a warning when it is.

## Observability

Outside Development the app writes one JSON log record per line to the console. Container Apps forwards it to Log Analytics:

```kusto
ContainerAppConsoleLogs_CL
| where ContainerAppName_s startswith "ca-mcp-"
| order by TimeGenerated desc
```

The MCP SDK, Polly (retries, circuit breaker) and ASP.NET Core all emit structured events. Application Insights/OpenTelemetry is
a natural next step but is intentionally out of scope for this PoC.

## Known hardening gaps

- Key Vault purge protection is not enabled (it complicates `azd down` for a PoC). Enable it for production.
- No rate limiting or response caching in front of the free OpenWeatherMap tier.
- Public ingress with no WAF or IP restrictions; add Front Door/APIM or Container Apps IP rules as needed.
- The API key is passed to Bicep through an azd environment value (local, plaintext). Prefer seeding the Key Vault secret out of band for shared environments.
