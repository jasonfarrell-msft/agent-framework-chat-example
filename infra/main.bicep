targetScope = 'resourceGroup'

@minLength(1)
@description('AZD environment name; used as the seed for resource naming.')
param environmentName string

@minLength(1)
@description('Azure region for all resources.')
param location string = resourceGroup().location

@description('Microsoft Foundry model deployment name.')
param modelName string = 'gpt-5.2'

@description('Microsoft Foundry model version.')
param modelVersion string = '2025-08-07'

@description('Capacity (TPM units, in thousands) for the model deployment.')
param modelCapacity int = 20

var abbrs = loadJsonContent('./abbreviations.json')
var resourceToken = toLower(uniqueString(subscription().id, resourceGroup().id, environmentName))

var tags = {
  'azd-env-name': environmentName
  app: 'chatagent-poc'
  env: 'poc'
}

// ---------------------------------------------------------------------------
// Cross-cutting: logging, identities, registry, storage
// ---------------------------------------------------------------------------

module logging 'modules/logging.bicep' = {
  name: 'logging'
  params: {
    location: location
    tags: tags
    logAnalyticsName: '${abbrs.analyticsWorkspaces}${resourceToken}'
    appInsightsName: '${abbrs.applicationInsights}${resourceToken}'
  }
}

module apiIdentity 'modules/identity.bicep' = {
  name: 'identity-api'
  params: {
    location: location
    tags: tags
    name: '${abbrs.managedIdentityUserAssignedIdentities}api-${resourceToken}'
  }
}

module acr 'modules/acr.bicep' = {
  name: 'acr'
  params: {
    location: location
    tags: tags
    name: '${abbrs.containerRegistries}${resourceToken}'
    apiPrincipalId: apiIdentity.outputs.principalId
  }
}

// ---------------------------------------------------------------------------
// Data + AI
// ---------------------------------------------------------------------------

module cosmos 'modules/cosmos.bicep' = {
  name: 'cosmos'
  params: {
    location: location
    tags: tags
    name: '${abbrs.documentDbDatabaseAccounts}${resourceToken}'
    apiPrincipalId: apiIdentity.outputs.principalId
  }
}

module foundry'modules/foundry.bicep' = {
  name: 'foundry'
  params: {
    location: location
    tags: tags
    name: '${abbrs.cognitiveServicesAccounts}${resourceToken}'
    projectName: 'chatagent-poc'
    modelName: modelName
    modelVersion: modelVersion
    modelCapacity: modelCapacity
    apiPrincipalId: apiIdentity.outputs.principalId
  }
}

// ---------------------------------------------------------------------------
// Compute
// ---------------------------------------------------------------------------

module acaEnv 'modules/containerAppsEnv.bicep' = {
  name: 'aca-env'
  params: {
    location: location
    tags: tags
    name: '${abbrs.containerAppsEnvironments}${resourceToken}'
    logAnalyticsCustomerId: logging.outputs.logAnalyticsCustomerId
    logAnalyticsSharedKey: logging.outputs.logAnalyticsSharedKey
  }
}

module api 'modules/containerApp.bicep' = {
  name: 'aca-api'
  params: {
    location: location
    tags: union(tags, { 'azd-service-name': 'api' })
    name: '${abbrs.containerApps}api-${resourceToken}'
    environmentId: acaEnv.outputs.id
    registryLoginServer: acr.outputs.loginServer
    identityId: apiIdentity.outputs.id
    identityClientId: apiIdentity.outputs.clientId
    appInsightsConnectionString: logging.outputs.appInsightsConnectionString
    foundryProjectEndpoint: foundry.outputs.projectEndpoint
    foundryModelDeployment: modelName
    cosmosEndpoint: cosmos.outputs.endpoint
    cosmosDatabase: cosmos.outputs.databaseName
    cosmosContainer: cosmos.outputs.threadsContainerName
  }
}

module web'modules/appService.bicep' = {
  name: 'web'
  params: {
    location: location
    tags: union(tags, { 'azd-service-name': 'web' })
    name: '${abbrs.appServices}web-${resourceToken}'
    planName: '${abbrs.appServicePlans}web-${resourceToken}'
    appInsightsConnectionString: logging.outputs.appInsightsConnectionString
    apiBaseUrl: 'https://${api.outputs.fqdn}'
  }
}

// ---------------------------------------------------------------------------
// Outputs (consumed by azd hooks and azd env)
// ---------------------------------------------------------------------------

output AZURE_LOCATION string = location
output AZURE_RESOURCE_GROUP string = resourceGroup().name

output AZURE_CONTAINER_REGISTRY_ENDPOINT string = acr.outputs.loginServer
output AZURE_CONTAINER_REGISTRY_NAME string = acr.outputs.name

output API_FQDN string = api.outputs.fqdn
output API_NAME string = api.outputs.name

output WEB_NAME string = web.outputs.name
output WEB_URL string = 'https://${web.outputs.defaultHostname}'

output FOUNDRY_PROJECT_ENDPOINT string = foundry.outputs.projectEndpoint
output FOUNDRY_MODEL_DEPLOYMENT string = modelName

output COSMOS_ENDPOINT string = cosmos.outputs.endpoint
output COSMOS_DATABASE string = cosmos.outputs.databaseName
output COSMOS_CONTAINER string = cosmos.outputs.threadsContainerName

output APPLICATIONINSIGHTS_CONNECTION_STRING string = logging.outputs.appInsightsConnectionString
