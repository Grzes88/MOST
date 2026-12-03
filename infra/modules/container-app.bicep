// API Container App. Image, target port and environment variables come from parameters;
// the image is owned by the application deployment after the first run (see infra/README.md).

@description('Azure region for the resource.')
param location string

@description('Tags applied to every resource.')
param tags object

@description('Name of the Container App.')
param name string

@description('Resource id of the Container Apps environment.')
param environmentId string

@description('Resource id of the user-assigned managed identity.')
param identityId string

@description('Container image, e.g. ghcr.io/grzes88/most-api:<sha>.')
param image string

@description('Port the container listens on.')
param targetPort int

@description('Plain environment variables: [{ name: string, value: string }].')
param environmentVariables array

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
