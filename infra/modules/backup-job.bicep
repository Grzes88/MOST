// Container Apps Job that makes a logical backup of the database (pg_dump -Fc) and uploads it to Blob Storage
// with the managed identity (image built from infra/backup/Dockerfile). Runs on a schedule and can be started by
// hand (`az containerapp job start`). Like the other images, the image is owned by the application deployment.

@description('Azure region for the resource.')
param location string

@description('Tags applied to every resource.')
param tags object

@description('Name of the job.')
param name string

@description('Resource id of the Container Apps environment.')
param environmentId string

@description('Resource id of the user-assigned managed identity (Key Vault Secrets User, Storage Blob Data Contributor).')
param identityId string

@description('Client id of the same identity (selects it when the job asks the identity endpoint for a token).')
param identityClientId string

@description('Backup image, e.g. ghcr.io/grzes88/most-backup:<sha>.')
param image string

@description('Schedule in UTC (Container Apps cron, 5 fields).')
param cronExpression string

@description('PostgreSQL server FQDN.')
param postgresHost string

@description('Database to back up.')
param databaseName string

@description('PostgreSQL login.')
param postgresUser string

@description('Key Vault secret URL of the PostgreSQL password.')
param passwordSecretUrl string

@description('Storage account for the dumps.')
param storageAccountName string

@description('Blob container for the dumps.')
param containerName string

@description('Seconds a single run may take before it is stopped.')
param replicaTimeout int = 1800

@description('Retries of a failed run.')
param replicaRetryLimit int = 1

var passwordSecretName = 'postgres-admin-password'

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
      triggerType: 'Schedule'
      replicaTimeout: replicaTimeout
      replicaRetryLimit: replicaRetryLimit
      scheduleTriggerConfig: {
        cronExpression: cronExpression
        parallelism: 1
        replicaCompletionCount: 1
      }
      secrets: [
        {
          name: passwordSecretName
          keyVaultUrl: passwordSecretUrl
          identity: identityId
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'backup'
          image: image
          // libpq variables (pg_dump) and the upload target (infra/backup/backup.sh).
          env: [
            { name: 'PGHOST', value: postgresHost }
            { name: 'PGPORT', value: '5432' }
            { name: 'PGDATABASE', value: databaseName }
            { name: 'PGUSER', value: postgresUser }
            { name: 'PGPASSWORD', secretRef: passwordSecretName }
            { name: 'PGSSLMODE', value: 'require' }
            { name: 'AZURE_CLIENT_ID', value: identityClientId }
            { name: 'STORAGE_ACCOUNT', value: storageAccountName }
            { name: 'BACKUP_CONTAINER', value: containerName }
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
