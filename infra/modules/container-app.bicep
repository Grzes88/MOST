// API Container App. Everything except the image comes from parameters (Bicep owns port, environment variables,
// secrets, probes, scaling and custom domains); the image is owned by the application deployment after the first
// run (infra/README.md).
//
// All settings except the custom domains are one object: main.bicep deploys this module twice when a custom domain
// gets its first certificate, and both deployments pass the same object, so the second never changes the image or
// the configuration applied by the first.

@export()
@description('Settings of the API Container App (everything except custom domains).')
type ContainerAppSettings = {
  @description('Azure region for the resource.')
  location: string

  @description('Tags applied to every resource.')
  tags: object

  @description('Name of the Container App.')
  name: string

  @description('Resource id of the Container Apps environment.')
  environmentId: string

  @description('Resource id of the user-assigned managed identity (also used to read Key Vault secrets).')
  identityId: string

  @description('Container image, e.g. ghcr.io/grzes88/most-api:<sha>.')
  image: string

  @description('Port the container listens on (also used by the health probes).')
  targetPort: int

  @description('Environment variables: [{ name: string, value: string }] or [{ name: string, secretRef: string }].')
  environmentVariables: array

  @description('Key Vault references: [{ name: string, keyVaultUrl: string }]. Names: lowercase letters, digits and "-".')
  keyVaultSecrets: array

  @description('Path of the liveness and startup probes (no dependencies).')
  livenessPath: string

  @description('Path of the readiness probe (checks the database).')
  readinessPath: string

  @description('Minimum number of replicas (0 = scale to zero).')
  @minValue(0)
  minReplicas: int

  @description('Maximum number of replicas.')
  @minValue(1)
  maxReplicas: int

  @description('CPU cores per replica, as a decimal string, e.g. "0.25".')
  cpu: string

  @description('Memory per replica, e.g. "0.5Gi" (must match the CPU size).')
  memory: string
}

@description('Settings of the Container App.')
param settings ContainerAppSettings

@description('Custom domains of the ingress: [{ name: string, bindingType: "Disabled" | "SniEnabled", certificateId?: string }].')
param customDomains array = []

resource containerApp 'Microsoft.App/containerApps@2026-01-01' = {
  name: settings.name
  location: settings.location
  tags: settings.tags
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${settings.identityId}': {}
    }
  }
  properties: {
    environmentId: settings.environmentId
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: true
        targetPort: settings.targetPort
        transport: 'auto'
        allowInsecure: false
        customDomains: customDomains
      }
      // Values stay in Key Vault; the revision reads them with the managed identity (latest version).
      secrets: [
        for secret in settings.keyVaultSecrets: {
          name: secret.name
          keyVaultUrl: secret.keyVaultUrl
          identity: settings.identityId
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'api'
          image: settings.image
          env: settings.environmentVariables
          resources: {
            cpu: json(settings.cpu)
            memory: settings.memory
          }
          // Probes call the container directly over HTTP (the app never redirects /health/* to HTTPS).
          probes: [
            {
              // Cold start (scale from zero): up to 60 s before the other probes begin.
              type: 'Startup'
              httpGet: {
                path: settings.livenessPath
                port: settings.targetPort
              }
              initialDelaySeconds: 1
              periodSeconds: 3
              timeoutSeconds: 3
              failureThreshold: 20
            }
            {
              type: 'Liveness'
              httpGet: {
                path: settings.livenessPath
                port: settings.targetPort
              }
              periodSeconds: 30
              timeoutSeconds: 3
              failureThreshold: 3
            }
            {
              type: 'Readiness'
              httpGet: {
                path: settings.readinessPath
                port: settings.targetPort
              }
              periodSeconds: 15
              timeoutSeconds: 5
              failureThreshold: 3
            }
          ]
        }
      ]
      scale: {
        minReplicas: settings.minReplicas
        maxReplicas: settings.maxReplicas
      }
    }
  }
}

output fqdn string = containerApp.properties.configuration.ingress.fqdn

// Value of the TXT record asuid.<subdomain> that proves ownership of a custom domain.
output customDomainVerificationId string = containerApp.properties.customDomainVerificationId
