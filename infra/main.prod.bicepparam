// Production parameters. No secrets and no subscription/tenant ids here:
// values that differ per run are read from environment variables set by .github/workflows/infra.yml.
using './main.bicep'

// Object id of the GitHub service principal (GitHub variable DEPLOYER_PRINCIPAL_ID).
param deployerPrincipalId = readEnvironmentVariable('DEPLOYER_PRINCIPAL_ID')

// Read from Key Vault, or generated on the first run (never stored in the repository).
param postgresAdminPassword = readEnvironmentVariable('POSTGRES_ADMIN_PASSWORD')

// Image of the current revision, so this workflow never reverts an application deployment.
// Falls back to the placeholder image on the first run.
param containerImage = readEnvironmentVariable('CONTAINER_IMAGE', 'mcr.microsoft.com/k8se/quickstart:latest')

// Image of the migrations job, kept the same way (infra/scripts/prepare-deployment.sh).
param migrationsImage = readEnvironmentVariable('MIGRATIONS_IMAGE', 'mcr.microsoft.com/k8se/quickstart-jobs:latest')

// ASPNETCORE_HTTP_PORTS of the API image (src/Most.Api/Dockerfile).
param containerTargetPort = 8080
param containerEnvironmentVariables = []

// The Static Web App default host is added in main.bicep (until the domain is set up in 003d).
param panelOrigins = [
  'https://panel.goodpages.eu'
]

// Until the first operator has signed in (then: false, and delete the Bootstrap--Operator--* secrets).
param bootstrapOperatorEnabled = true

param logAnalyticsDailyQuotaGb = '0.1'
param logAnalyticsRetentionInDays = 30

param postgresAdminLogin = 'mostadmin'
param postgresDatabaseName = 'most'
param postgresVersion = '17'
param postgresBackupRetentionDays = 7

param backupContainerName = 'pg-backups'
param backupRetentionDays = 84

param staticWebAppLocation = 'eastus2'
