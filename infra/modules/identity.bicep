// User-assigned managed identity of the API (Key Vault secrets, backup storage).

@description('Azure region for the resource.')
param location string

@description('Tags applied to every resource.')
param tags object

@description('Name of the managed identity.')
param name string

resource identity 'Microsoft.ManagedIdentity/userAssignedIdentities@2024-11-30' = {
  name: name
  location: location
  tags: tags
}

output id string = identity.id
output principalId string = identity.properties.principalId
output clientId string = identity.properties.clientId
