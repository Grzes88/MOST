// Storage account for workspace media (spec 005, "Zdjęcia"): image variants served to browsers straight from
// the "media" container. Separate from the backup account (backup-storage.bicep), which stays private.
//
// Public access is enabled on the account only so that this one container can allow anonymous reads of single
// blobs (publicAccess 'Blob'): listing the container stays forbidden, and blob names hold random ids.
// Writes need Entra ID (the API identity); account keys and SAS based on them are disabled.

@description('Azure region for the resource.')
param location string

@description('Tags applied to every resource.')
param tags object

@description('Globally unique account name (3-24 lowercase letters and digits).')
@minLength(3)
@maxLength(24)
param name string

@description('Name of the public blob container for media.')
param containerName string

@description('Principal id of the API managed identity (gets Storage Blob Data Contributor on the account).')
param apiPrincipalId string

var storageBlobDataContributorRoleId = 'ba92f5b4-2d11-453d-a403-e96b0029c9fe'

resource account 'Microsoft.Storage/storageAccounts@2026-06-01' = {
  name: name
  location: location
  tags: tags
  kind: 'StorageV2'
  sku: {
    name: 'Standard_LRS'
  }
  properties: {
    accessTier: 'Hot'
    minimumTlsVersion: 'TLS1_2'
    supportsHttpsTrafficOnly: true
    // Required for the container below to allow anonymous reads; no other container may be public.
    allowBlobPublicAccess: true
    allowSharedKeyAccess: false
    defaultToOAuthAuthentication: true
  }
}

resource blobService 'Microsoft.Storage/storageAccounts/blobServices@2026-06-01' = {
  parent: account
  name: 'default'
}

resource container 'Microsoft.Storage/storageAccounts/blobServices/containers@2026-06-01' = {
  parent: blobService
  name: containerName
  properties: {
    // Anonymous read of single blobs only; 'Container' would also allow listing.
    publicAccess: 'Blob'
  }
}

resource apiBlobContributor 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(account.id, apiPrincipalId, storageBlobDataContributorRoleId)
  scope: account
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', storageBlobDataContributorRoleId)
    principalId: apiPrincipalId
    principalType: 'ServicePrincipal'
  }
}

output name string = account.name

@description('Blob service endpoint the API writes to, e.g. https://stmedia….blob.core.windows.net/.')
output blobServiceUri string = account.properties.primaryEndpoints.blob

@description('Public base address of media files (container URL, no trailing slash).')
output publicBaseUrl string = '${account.properties.primaryEndpoints.blob}${containerName}'
