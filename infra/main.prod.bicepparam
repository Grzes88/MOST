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

// Images of the migrations and backup jobs, kept the same way (infra/scripts/prepare-deployment.sh).
param migrationsImage = readEnvironmentVariable('MIGRATIONS_IMAGE', 'mcr.microsoft.com/k8se/quickstart-jobs:latest')
param backupImage = readEnvironmentVariable('BACKUP_IMAGE', 'mcr.microsoft.com/k8se/quickstart-jobs:latest')

// ASPNETCORE_HTTP_PORTS of the API image (src/Most.Api/Dockerfile).
param containerTargetPort = 8080
param containerEnvironmentVariables = []

// Custom domains (003d). DNS records must exist before a deployment with them (docs/deploy.md, step 11);
// an empty value deploys without the domain.
param apiCustomDomain = 'api.goodpages.eu'
param panelCustomDomain = 'panel.goodpages.eu'

// Issued managed certificates of the Container Apps environment (JSON from prepare-deployment.sh), so later
// deployments bind the existing certificate of apiCustomDomain directly.
param existingManagedCertificates = json(readEnvironmentVariable('EXISTING_MANAGED_CERTIFICATES', '[]'))

// Only the panel domain: the refresh cookie (SameSite=Strict) does not work on the Static Web App default host.
param panelOrigins = [
  'https://panel.goodpages.eu'
]

// The first operator exists (003c), so the Bootstrap--Operator--* secrets are no longer referenced
// (delete them from Key Vault after this deployment: docs/deploy.md, step 13).
param bootstrapOperatorEnabled = false

// Blog (spec 006b): true only after Delivery--BuildKey and SiteRebuild--GitHubToken exist in Key Vault
// (docs/deploy.md, "Blog: klucz budowania i token GitHuba").
param blogSecretsEnabled = false

param logAnalyticsDailyQuotaGb = '0.1'
param logAnalyticsRetentionInDays = 30

param postgresAdminLogin = 'mostadmin'
param postgresDatabaseName = 'most'
param postgresVersion = '17'
param postgresBackupRetentionDays = 7

param backupContainerName = 'pg-backups'
param backupRetentionDays = 84

// Public container of image variants (spec 005); single files readable anonymously, no listing.
param mediaContainerName = 'media'
// Monday 02:00 UTC = night from Sunday to Monday in Poland (03:00 CET / 04:00 CEST).
param backupCronExpression = '0 2 * * 1'

param staticWebAppLocation = 'eastus2'
