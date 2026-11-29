param location string
param tags object
@minLength(5)
@maxLength(13)
param resourceToken string
@secure()
param openWeatherApiKey string
param entraTenantId string
param entraClientId string
param imageName string

var appName = 'ca-mcp-${resourceToken}'
var placeholderImage = 'mcr.microsoft.com/azuredocs/containerapps-helloworld:latest'
var apiKeySecretName = 'openweathermap-api-key'

// Built-in role definition IDs.
var acrPullRole = '7f951dda-4ed3-4680-a7ca-43fe172d538d'
var keyVaultSecretsUserRole = '4633458b-17de-408a-b874-0f2a20b6f6d1'

resource identity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: 'id-mcp-${resourceToken}'
  location: location
  tags: tags
}

resource logs 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: 'log-${resourceToken}'
  location: location
  tags: tags
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: 30
  }
}

resource registry 'Microsoft.ContainerRegistry/registries@2023-07-01' = {
  name: 'cr${resourceToken}'
  location: location
  tags: tags
  sku: { name: 'Basic' }
  properties: {
    adminUserEnabled: false
  }
}

resource vault 'Microsoft.KeyVault/vaults@2024-11-01' = {
  name: 'kv-${resourceToken}'
  location: location
  tags: tags
  properties: {
    sku: { family: 'A', name: 'standard' }
    tenantId: tenant().tenantId
    enableRbacAuthorization: true
    enableSoftDelete: true
  }
}

resource apiKeySecret 'Microsoft.KeyVault/vaults/secrets@2024-11-01' = {
  parent: vault
  name: apiKeySecretName
  properties: {
    value: openWeatherApiKey
  }
}

resource acrPull 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: registry
  name: guid(registry.id, identity.id, acrPullRole)
  properties: {
    principalId: identity.properties.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', acrPullRole)
  }
}

resource secretsUser 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: vault
  name: guid(vault.id, identity.id, keyVaultSecretsUserRole)
  properties: {
    principalId: identity.properties.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', keyVaultSecretsUserRole)
  }
}

resource environment 'Microsoft.App/managedEnvironments@2025-01-01' = {
  name: 'cae-${resourceToken}'
  location: location
  tags: tags
  properties: {
    appLogsConfiguration: {
      destination: 'log-analytics'
      logAnalyticsConfiguration: {
        customerId: logs.properties.customerId
        sharedKey: logs.listKeys().primarySharedKey
      }
    }
    workloadProfiles: [
      { name: 'Consumption', workloadProfileType: 'Consumption' }
    ]
  }
}

var fqdn = '${appName}.${environment.properties.defaultDomain}'
var deployed = !empty(imageName)

// The Host header must match AllowedHosts, which is pinned to the public FQDN.
var probeHeaders = [{ name: 'Host', value: fqdn }]

resource app 'Microsoft.App/containerApps@2025-01-01' = {
  name: appName
  location: location
  // azd locates the deploy target by this tag.
  tags: union(tags, { 'azd-service-name': 'mcp-server' })
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: { '${identity.id}': {} }
  }
  properties: {
    managedEnvironmentId: environment.id
    workloadProfileName: 'Consumption'
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: true
        targetPort: 8080
        transport: 'auto'
        allowInsecure: false
      }
      registries: [
        { server: registry.properties.loginServer, identity: identity.id }
      ]
      secrets: [
        {
          name: apiKeySecretName
          keyVaultUrl: apiKeySecret.properties.secretUri
          identity: identity.id
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'mcp-server'
          image: deployed ? imageName : placeholderImage
          resources: { cpu: json('0.25'), memory: '0.5Gi' }
          env: [
            { name: 'OpenWeatherMap__ApiKey', secretRef: apiKeySecretName }
            { name: 'Auth__TenantId', value: entraTenantId }
            { name: 'Auth__ClientId', value: entraClientId }
            { name: 'AllowedHosts', value: fqdn }
          ]
          // The placeholder image has no /healthz endpoint.
          probes: deployed
            ? [
                {
                  type: 'Startup'
                  httpGet: { path: '/healthz', port: 8080, httpHeaders: probeHeaders }
                  periodSeconds: 3
                  failureThreshold: 20
                }
                {
                  type: 'Liveness'
                  httpGet: { path: '/healthz', port: 8080, httpHeaders: probeHeaders }
                  periodSeconds: 30
                }
                {
                  type: 'Readiness'
                  httpGet: { path: '/healthz', port: 8080, httpHeaders: probeHeaders }
                  periodSeconds: 10
                }
              ]
            : []
        }
      ]
      scale: {
        // One warm replica: Foundry calls are interactive and cold starts hit its 100 s timeout budget.
        minReplicas: 1
        maxReplicas: 3
        rules: [
          { name: 'http', http: { metadata: { concurrentRequests: '50' } } }
        ]
      }
    }
  }
  dependsOn: [acrPull, secretsUser]
}

output registryEndpoint string = registry.properties.loginServer
output mcpServerUrl string = 'https://${fqdn}/mcp'
