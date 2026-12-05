// Container Apps Job that applies EF Core migrations (bundle image built from src/Most.Api/Dockerfile.migrations).
// Started manually: by the application deployment before a new API revision (003c), or by hand
// (`az containerapp job start`). Like the API, the image is owned by the application deployment after the first run.

@description('Azure region for the resource.')
param location string

@description('Tags applied to every resource.')
param tags object

@description('Name of the job.')
param name string

@description('Resource id of the Container Apps environment.')
param environmentId string

@description('Resource id of the user-assigned managed identity (reads the connection string from Key Vault).')
param identityId string

@description('Migrations bundle image, e.g. ghcr.io/grzes88/most-migrate:<sha>.')
param image string

@description('Key Vault secret URL of the database connection string.')
param connectionStringSecretUrl string

@description('Seconds a single run may take before it is stopped.')
param replicaTimeout int = 600

@description('Retries of a failed run.')
param replicaRetryLimit int = 1

var connectionStringSecretName = 'postgres-connection-string'

resource job 'Microsoft.App/jobs@2026-01-01' = {
  name: name
  location: location
  tags: tags
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${identityId}': {}
    }
  }
  properties: {
    environmentId: environmentId
    configuration: {
      triggerType: 'Manual'
      replicaTimeout: replicaTimeout
      replicaRetryLimit: replicaRetryLimit
      manualTriggerConfig: {
        parallelism: 1
        replicaCompletionCount: 1
      }
      secrets: [
        {
          name: connectionStringSecretName
          keyVaultUrl: connectionStringSecretUrl
          identity: identityId
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'migrate'
          image: image
          env: [
            {
              name: 'Postgres__ConnectionString'
              secretRef: connectionStringSecretName
            }
          ]
          resources: {
            cpu: json('0.25')
            memory: '0.5Gi'
          }
        }
      ]
    }
  }
}

output name string = job.name
