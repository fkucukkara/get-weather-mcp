# Connect a Microsoft Foundry agent

Foundry Agent Service calls the server as a **remote MCP server**. It authenticates with a **project connection** that uses
the Foundry project's managed identity, so there is no key to store or rotate.

> The Foundry .NET SDK and the `azd ai` extension are in preview. Verify commands against the current
> [MCP tool](https://learn.microsoft.com/azure/foundry/agents/how-to/tools/model-context-protocol) and
> [MCP authentication](https://learn.microsoft.com/azure/foundry/agents/how-to/mcp-authentication) documentation.

## Requirements

| Item | Detail |
|---|---|
| Endpoint | Public HTTPS URL ending in `/mcp` (`MCP_SERVER_URL` from `azd up`) |
| Roles on the Foundry project | **Foundry User** to build agents; **Foundry Project Manager** to create the connection |
| Server app registration | Created in [deployment.md](deployment.md#1-entra-app-registration) |
| Timeout | Non-streaming MCP calls time out after 100 seconds; this tool responds in well under a second |

## 1. Authentication configuration

| Setting | Value |
|---|---|
| Auth type | `project-managed-identity` |
| Audience | `api://<server-app-client-id>` |
| Server check | Token issued by your tenant, audience matches the app, `roles` contains `Mcp.Invoke` |

## 2. Grant the project identity access

Find the project's system-assigned managed identity and assign it the `Mcp.Invoke` role on the server's service principal.

```powershell
$appId = '<server-app-client-id>'
$projectMi = '<foundry-project-managed-identity-object-id>'      # Foundry project resource > Identity
$serverSp = az ad sp show --id $appId --query id -o tsv
$roleId = '5f0c2a64-9f64-4c43-8d1c-0c3b9a7a1e11'                  # id from roles.json

az rest --method POST `
  --uri "https://graph.microsoft.com/v1.0/servicePrincipals/$projectMi/appRoleAssignments" `
  --body "{\"principalId\":\"$projectMi\",\"resourceId\":\"$serverSp\",\"appRoleId\":\"$roleId\"}"
```

## 3. Create the project connection

With the Azure Developer CLI `ai` extension:

```powershell
$project = 'https://<account>.services.ai.azure.com/api/projects/<project>'
azd ai project set $project
azd ai connection create weather-mcp-conn `
  --kind remote-tool `
  --target (azd env get-value MCP_SERVER_URL) `
  --auth-type project-managed-identity `
  --audience "api://$appId"
```

Alternatively, in the Foundry portal choose **Tools > Connect a tool > Custom > MCP**, enter the endpoint, and select
Microsoft Entra authentication with the project managed identity and the same audience.

Foundry caches connection details for about two minutes; wait before retesting after changes.

## 4. Add the tool to an agent

Tool definition (REST / SDK shape):

```json
{
  "type": "mcp",
  "server_label": "weather",
  "server_url": "https://<app>.<region>.azurecontainerapps.io/mcp",
  "project_connection_id": "weather-mcp-conn",
  "allowed_tools": ["GetCurrentWeather"],
  "require_approval": "always"
}
```

- `allowed_tools` restricts the agent to the one tool. An empty list would allow everything the server exposes.
- Start with `require_approval: "always"` to review the first calls. Because `GetCurrentWeather` is read-only, you can
  switch to `"never"` once validated.
- `server_label` must be unique within the agent.

The agent creation and approval flow in C#, Python, TypeScript and REST is shown in the
[Foundry MCP guide](https://learn.microsoft.com/azure/foundry/agents/how-to/tools/model-context-protocol). Replace its
`server_url`, `server_label` and `project_connection_id` with the values above.

## 5. Example agent instructions

```text
You are a weather assistant. Use the GetCurrentWeather tool whenever the user asks about current
weather or conditions in a place.

- If the user does not name a city, ask which city they mean before calling the tool.
- Pass the city as given; add a country code only when the user supplies one (for example "Paris,FR").
- Report temperature and feels-like in Celsius, plus humidity, conditions and wind speed in m/s.
  Offer a Fahrenheit conversion only if the user asks for it.
- If the tool returns an error, say what went wrong in plain language (city not found, or service
  unavailable) and suggest checking the spelling or trying again later. Never guess or invent weather data.
- You only provide current conditions. Say so if asked for forecasts or history.
```

## 6. Verify end to end

1. Ask: "What's the weather in London right now?"
2. Approve the `GetCurrentWeather` call if approval is required.
3. Confirm the answer matches the tool output (city, temperature, humidity, wind).
4. Check Container Apps logs for the request.

## Troubleshooting

| Symptom | Likely cause |
|---|---|
| `401 Unauthorized` from the server | Audience mismatch, wrong tenant, or the token is for a different app. The connection audience must be `api://<client-id>`. |
| `403 Forbidden` | The project identity does not hold the `Mcp.Invoke` role, or the assignment targets the wrong service principal. |
| 401 despite correct setup | App registration issues v1 tokens; confirm `api.requestedAccessTokenVersion=2`. The server accepts both issuers, but the audience must still match. |
| Changes not picked up | Connection cache (about 2 minutes). |
| Tool never called | Instructions do not encourage tool use, or `allowed_tools` does not match the tool name `GetCurrentWeather` exactly. |
| `Invalid tool schema` | Foundry rejects `anyOf`/`allOf` schemas; this server's schema is a plain object with one `city` string. |
