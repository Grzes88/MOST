// API Container App. Everything except the image comes from parameters (Bicep owns port, environment variables,
// secrets, probes and scaling); the image is owned by the application deployment after the first run (infra/README.md).

@description('Azure region for the resource.')
param location string

@description('Tags applied to every resource.')
param tags object

@description('Name of the Container App.')
param name string

@description('Resource id of the Container Apps environment.')
param environmentId string

@description('Resource id of the user-assigned managed identity (also used to read Key Vault secrets).')
param identityId string

@description('Container image, e.g. ghcr.io/grzes88/most-api:<sha>.')
param image string

@description('Port the container listens on (also used by the health probes).')
param targetPort int

@description('Environment variables: [{ name: string, value: string }] or [{ name: string, secretRef: string }].')
param environmentVariables array

@description('Key Vault references: [{ name: string, keyVaultUrl: string }]. Names: lowercase letters, digits and "-".')
param keyVaultSecrets array

@description('Path of the liveness and startup probes (no dependencies).')
param livenessPath string = '/health/live'

@description('Path of the readiness probe (checks the database).')
param readinessPath string = '/health/ready'

@description('Minimum number of replicas (0 = scale to zero).')
@minValue(0)
param minReplicas int

@description('Maximum number of replicas.')
@minValue(1)
param maxReplicas int

@description('CPU cores per replica, as a decimal string, e.g. "0.25".')
param cpu string

@description('Memory per replica, e.g. "0.5Gi" (must match the CPU size).')
param memory string

resource containerApp 'Microsoft.App/containerApps@2026-01-01' = {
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
      activeRevisionsMode: 'Single'
      ingress: {
        external: true
        targetPort: targetPort
        transport: 'auto'
        allowInsecure: false
      }
      // Values stay in Key Vault; the revision reads them with the managed identity (latest version).
      secrets: [
        for secret in keyVaultSecrets: {
          name: secret.name
          keyVaultUrl: secret.keyVaultUrl
          identity: identityId
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'api'
          image: image
          env: environmentVariables
          resources: {
            cpu: json(cpu)
            memory: memory
          }
          // Probes call the container directly over HTTP (the app never redirects /health/* to HTTPS).
          probes: [
            {
              // Cold start (scale from zero): up to 60 s before the other probes begin.
              type: 'Startup'
              httpGet: {
                path: livenessPath
                port: targetPort
              }
              initialDelaySeconds: 1
              periodSeconds: 3
              timeoutSeconds: 3
              failureThreshold: 20
            }
            {
              type: 'Liveness'
              httpGet: {
                path: livenessPath
                port: targetPort
              }
              periodSeconds: 30
              timeoutSeconds: 3
              failureThreshold: 3
            }
            {
              type: 'Readiness'
              httpGet: {
                path: readinessPath
                port: targetPort
              }
              periodSeconds: 15
              timeoutSeconds: 5
              failureThreshold: 3
            }
          ]
        }
      ]
      scale: {
        minReplicas: minReplicas
        maxReplicas: maxReplicas
      }
    }
  }
}

output fqdn string = containerApp.properties.configuration.ingress.fqdn
