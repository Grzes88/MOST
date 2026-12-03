// Static Web App for the admin panel (Free plan). Code is deployed by 003c.

@description('Azure region (Static Web Apps supports only a few regions; the resource itself is global).')
param location string

@description('Tags applied to every resource.')
param tags object

@description('Name of the Static Web App.')
param name string

resource staticWebApp 'Microsoft.Web/staticSites@2025-03-01' = {
  name: name
  location: location
  tags: tags
  sku: {
    name: 'Free'
    tier: 'Free'
  }
  properties: {
    stagingEnvironmentPolicy: 'Disabled'
    allowConfigFileUpdates: true
  }
}

output defaultHostname string = staticWebApp.properties.defaultHostname
