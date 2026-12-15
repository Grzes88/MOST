// Static Web App (Free plan), optionally with a custom domain: the admin panel (code deployed by deploy.yml) and the
// blogs (one per entry of infra/blogs.json, code deployed by blog.yml).

@description('Azure region (Static Web Apps supports only a few regions; the resource itself is global).')
param location string

@description('Tags applied to every resource.')
param tags object

@description('Name of the Static Web App.')
param name string

@description('Custom domain, e.g. panel.goodpages.eu (empty = none). DNS must have CNAME <subdomain> pointing to the default host first.')
param customDomain string = ''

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

// Validated by the CNAME record itself; the TLS certificate is issued and renewed by Static Web Apps (free).
resource domain 'Microsoft.Web/staticSites/customDomains@2025-03-01' = if (!empty(customDomain)) {
  parent: staticWebApp
  name: empty(customDomain) ? 'none' : customDomain
  properties: {
    validationMethod: 'cname-delegation'
  }
}

output defaultHostname string = staticWebApp.properties.defaultHostname
