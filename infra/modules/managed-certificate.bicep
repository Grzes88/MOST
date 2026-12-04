// Free managed TLS certificate of the Container Apps environment for one custom domain (validated by CNAME).
// The domain must already be added to a Container App (bindingType "Disabled"), and DNS must have
// CNAME <subdomain> → app FQDN and TXT asuid.<subdomain> → customDomainVerificationId (docs/deploy.md).
// Deployed only when the certificate does not exist yet (main.bicep, "API custom domain").

@description('Azure region of the Container Apps environment.')
param location string

@description('Tags applied to every resource.')
param tags object

@description('Name of the existing Container Apps environment.')
param environmentName string

@description('Name of the certificate resource.')
param name string

@description('Domain the certificate is issued for, e.g. api.goodpages.eu.')
param subjectName string

resource environment 'Microsoft.App/managedEnvironments@2026-01-01' existing = {
  name: environmentName
}

resource certificate 'Microsoft.App/managedEnvironments/managedCertificates@2026-01-01' = {
  parent: environment
  name: name
  location: location
  tags: tags
  properties: {
    subjectName: subjectName
    domainControlValidation: 'CNAME'
  }
}

output id string = certificate.id
