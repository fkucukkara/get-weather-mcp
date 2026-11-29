# Deploy to Azure

The server runs on Azure Container Apps. `azd` provisions the infrastructure from [infra/](../infra) and builds the image
remotely in Azure Container Registry.

## Prerequisites

- Azure subscription where you can create resources and role assignments
- [Azure Developer CLI](https://learn.microsoft.com/azure/developer/azure-developer-cli/install-azd) and
  [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli)
- Permission to create an Entra app registration
- An OpenWeatherMap API key

## 1. Entra app registration

This app registration represents the MCP server. Its client ID is the token audience.

```powershell
az login
$appId = az ad app create --display-name "weather-mcp-server" --sign-in-audience AzureADMyOrg --query appId -o tsv
az ad app update --id $appId --identifier-uris "api://$appId" --set api.requestedAccessTokenVersion=2
az ad sp create --id $appId
```

Add the app role that callers must hold. Create `roles.json`:

```json
[
  {
    "id": "5f0c2a64-9f64-4c43-8d1c-0c3b9a7a1e11",
    "allowedMemberTypes": ["Application"],
    "displayName": "Mcp.Invoke",
    "description": "Call tools on the weather MCP server.",
    "value": "Mcp.Invoke",
    "isEnabled": true
  }
]
```

```powershell
az ad app update --id $appId --app-roles "@roles.json"
```

Granting the role to the Foundry project identity is covered in [foundry-integration.md](foundry-integration.md#2-grant-the-project-identity-access).

## 2. Provision and deploy

```powershell
azd auth login
azd env new weather-mcp
azd env set AZURE_LOCATION <region>
azd env set OPENWEATHER_API_KEY <your-key>
azd env set MCP_SERVER_CLIENT_ID $appId
azd up
```

`azd up` creates:

| Resource | Purpose |
|---|---|
| Resource group `rg-<env>` | Container for everything |
| Log Analytics workspace | Container logs |
| Container Registry (Basic) | Image storage, no admin user |
| User-assigned managed identity | `AcrPull` on the registry, `Key Vault Secrets User` on the vault |
| Key Vault (RBAC mode) | Holds the OpenWeatherMap key |
| Container Apps environment and app | External HTTPS ingress on 8080, 1 to 3 replicas, `/healthz` probes |

The first provision starts the app with a placeholder image; `azd deploy` (part of `azd up`) replaces it with the built image.
On completion `azd env get-values` prints `MCP_SERVER_URL`, which is the endpoint to register in Foundry
(`https://<app>.<region>.azurecontainerapps.io/mcp`).

## 3. Verify

```powershell
$url = (azd env get-value MCP_SERVER_URL) -replace '/mcp$',''
Invoke-WebRequest "$url/healthz"                # 200 Healthy
Invoke-WebRequest "$url/mcp" -Method Post -Body '{}' -ContentType 'application/json'   # 401 without a token
```

View logs:

```powershell
az containerapp logs show -g rg-weather-mcp -n (az containerapp list -g rg-weather-mcp --query "[0].name" -o tsv) --follow
```

## Operations

- **Rotate the API key:** update the Key Vault secret `openweathermap-api-key`, then restart the revision
  (`az containerapp revision restart`).
- **Redeploy code:** `azd deploy`.
- **Tear down:** `azd down --purge`.
- **Preview changes:** `azd provision --preview`.

## CI

[.github/workflows/ci.yml](../.github/workflows/ci.yml) builds, tests, builds the Docker image, and compiles the Bicep on
every push and pull request. Deployment is manual through `azd`; adding a CD workflow with GitHub OIDC federation is a
natural follow-up.
