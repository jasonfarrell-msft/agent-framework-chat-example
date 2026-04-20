param location string
param tags object
param name string
param apiPrincipalId string

@description('Database name for chat threads.')
param databaseName string = 'chat'

@description('Container name for thread documents.')
param threadsContainerName string = 'threads'

resource cosmos 'Microsoft.DocumentDB/databaseAccounts@2024-08-15' = {
  name: name
  location: location
  tags: tags
  kind: 'GlobalDocumentDB'
  properties: {
    databaseAccountOfferType: 'Standard'
    consistencyPolicy: {
      defaultConsistencyLevel: 'Session'
    }
    locations: [
      {
        locationName: location
        failoverPriority: 0
        isZoneRedundant: false
      }
    ]
    capabilities: [
      {
        name: 'EnableServerless'
      }
    ]
    disableLocalAuth: true
    publicNetworkAccess: 'Enabled'
    minimalTlsVersion: 'Tls12'
  }
}

resource db 'Microsoft.DocumentDB/databaseAccounts/sqlDatabases@2024-08-15' = {
  parent: cosmos
  name: databaseName
  properties: {
    resource: {
      id: databaseName
    }
  }
}

resource threads 'Microsoft.DocumentDB/databaseAccounts/sqlDatabases/containers@2024-08-15' = {
  parent: db
  name: threadsContainerName
  properties: {
    resource: {
      id: threadsContainerName
      partitionKey: {
        paths: [
          '/threadId'
        ]
        kind: 'Hash'
      }
      indexingPolicy: {
        indexingMode: 'consistent'
        automatic: true
      }
    }
  }
}

// Built-in Cosmos DB Data Contributor role (data plane)
resource dataContrib 'Microsoft.DocumentDB/databaseAccounts/sqlRoleDefinitions@2024-08-15' existing = {
  parent: cosmos
  name: '00000000-0000-0000-0000-000000000002'
}

resource apiAssign 'Microsoft.DocumentDB/databaseAccounts/sqlRoleAssignments@2024-08-15' = {
  parent: cosmos
  name: guid(cosmos.id, apiPrincipalId, dataContrib.id)
  properties: {
    principalId: apiPrincipalId
    roleDefinitionId: dataContrib.id
    scope: cosmos.id
  }
}

output id string = cosmos.id
output name string = cosmos.name
output endpoint string = cosmos.properties.documentEndpoint
output databaseName string = db.name
output threadsContainerName string = threads.name
