targetScope = 'subscription'

@minLength(1)
@maxLength(32)
@description('Name of the azd environment; used to derive resource names.')
param environmentName string

@minLength(1)
@description('Azure region for all resources.')
param location string

@secure()
@description('OpenWeatherMap API key. Stored in Key Vault and surfaced to the app as a secret reference.')
param openWeatherApiKey string

@description('Entra tenant ID that issues tokens to the Foundry project.')
param entraTenantId string

@description('Application (client) ID of the MCP server app registration (the token audience).')
param entraClientId string

@description('Image deployed by `azd deploy`. Empty on first provision, which uses a placeholder image.')
param imageName string = ''

var tags = { 'azd-env-name': environmentName }

resource rg 'Microsoft.Resources/resourceGroups@2024-03-01' = {
  name: 'rg-${environmentName}'
  location: location
  tags: tags
}

module resources 'resources.bicep' = {
  name: 'resources'
  scope: rg
  params: {
    location: location
    tags: tags
    resourceToken: toLower(uniqueString(subscription().id, environmentName, location))
    openWeatherApiKey: openWeatherApiKey
    entraTenantId: entraTenantId
    entraClientId: entraClientId
    imageName: imageName
  }
}

output AZURE_LOCATION string = location
output AZURE_RESOURCE_GROUP string = rg.name
output AZURE_CONTAINER_REGISTRY_ENDPOINT string = resources.outputs.registryEndpoint
output MCP_SERVER_URL string = resources.outputs.mcpServerUrl
