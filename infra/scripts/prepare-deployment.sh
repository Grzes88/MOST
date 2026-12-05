#!/usr/bin/env bash
# Resolves the run-time inputs of infra/main.prod.bicepparam and exports them for the current shell.
# Source it (". infra/scripts/prepare-deployment.sh") in the same step that runs `az deployment group ...`,
# so the password never leaves that step. Relies on the caller's "set -eo pipefail" (infra.yml: "shell: bash").
# Requires: az (logged in), openssl, jq, RESOURCE_GROUP, CONTAINER_APP_NAME, DEPLOYER_PRINCIPAL_ID.
#
# POSTGRES_ADMIN_PASSWORD: read from Key Vault secret "postgres-admin-password" when the vault and secret exist,
#   otherwise (first deployment) generated with openssl. Always masked in the GitHub Actions log.
# CONTAINER_IMAGE: image of the current revision of the Container App, so this workflow never reverts the image
#   set by the application deployment. Unset on the first deployment (the bicepparam default is used).
# MIGRATIONS_IMAGE, BACKUP_IMAGE: the same for the migrations and backup jobs (MIGRATIONS_JOB_NAME, default
#   caj-most-migrate; BACKUP_JOB_NAME, default caj-most-backup).
# EXISTING_MANAGED_CERTIFICATES: JSON [{ name, subject }] of the issued managed certificates of the Container Apps
#   environment (CONTAINER_APPS_ENVIRONMENT_NAME, default cae-most-prod); "[]" before the first certificate.

: "${RESOURCE_GROUP:?RESOURCE_GROUP is required}"
MIGRATIONS_JOB_NAME="${MIGRATIONS_JOB_NAME:-caj-most-migrate}"
BACKUP_JOB_NAME="${BACKUP_JOB_NAME:-caj-most-backup}"
CONTAINER_APPS_ENVIRONMENT_NAME="${CONTAINER_APPS_ENVIRONMENT_NAME:-cae-most-prod}"
: "${CONTAINER_APP_NAME:?CONTAINER_APP_NAME is required}"
: "${DEPLOYER_PRINCIPAL_ID:?DEPLOYER_PRINCIPAL_ID is required (GitHub variable in the production environment)}"
export DEPLOYER_PRINCIPAL_ID

# --- PostgreSQL administrator password ---------------------------------------------------------------

generate_password() {
  # Base64 without "+/=" (safe in a connection string), at least one upper, lower and digit
  # (Azure requires 3 of 4 character classes).
  local candidate
  while :; do
    candidate="$(openssl rand -base64 48 | tr -d '+/=\n' | cut -c1-32)"
    if [[ ${#candidate} -eq 32 && $candidate =~ [A-Z] && $candidate =~ [a-z] && $candidate =~ [0-9] ]]; then
      printf '%s' "$candidate"
      return 0
    fi
  done
}

password_secret_name='postgres-admin-password'
kv_error_file="$(mktemp)"

vault_name="$(az keyvault list --resource-group "$RESOURCE_GROUP" \
  --query "[?starts_with(name, 'kv-most-')].name | [0]" --output tsv)"

password=''
if [[ -n $vault_name ]]; then
  # Only a missing secret may lead to a new password. Any other error (e.g. no access) stops the run:
  # a new password would be written to the server and Key Vault while the old one is still in use.
  if password="$(az keyvault secret show --vault-name "$vault_name" --name "$password_secret_name" \
      --query value --output tsv 2>"$kv_error_file")"; then
    echo "::add-mask::$password"
    echo "PostgreSQL administrator password: read from Key Vault $vault_name."
  elif grep -q 'SecretNotFound' "$kv_error_file"; then
    password=''
  else
    echo "::error::Cannot read secret $password_secret_name from Key Vault $vault_name." >&2
    cat "$kv_error_file" >&2
    rm -f "$kv_error_file"
    return 1
  fi
fi
rm -f "$kv_error_file"

if [[ -z $password ]]; then
  password="$(generate_password)"
  echo "::add-mask::$password"
  echo "PostgreSQL administrator password: not found in Key Vault, generated a new one (first deployment)."
fi

export POSTGRES_ADMIN_PASSWORD="$password"
unset password

# --- Container image ---------------------------------------------------------------------------------

current_image=''
if [[ "$(az resource list --resource-group "$RESOURCE_GROUP" --name "$CONTAINER_APP_NAME" \
    --resource-type Microsoft.App/containerApps --query 'length(@)' --output tsv)" == '1' ]]; then
  current_image="$(az resource show --resource-group "$RESOURCE_GROUP" --name "$CONTAINER_APP_NAME" \
    --resource-type Microsoft.App/containerApps \
    --query 'properties.template.containers[0].image' --output tsv)"
fi

if [[ -n $current_image ]]; then
  export CONTAINER_IMAGE="$current_image"
  echo "Container image: keeping the current revision image $current_image."
else
  unset CONTAINER_IMAGE
  echo "Container image: Container App not found, using the placeholder image from main.prod.bicepparam."
fi

# --- Job images (migrations, backup) -----------------------------------------------------------------

# Prints the image of an existing Container Apps job, or nothing when the job does not exist yet.
current_job_image() {
  if [[ "$(az resource list --resource-group "$RESOURCE_GROUP" --name "$1" \
      --resource-type Microsoft.App/jobs --query 'length(@)' --output tsv)" == '1' ]]; then
    az resource show --resource-group "$RESOURCE_GROUP" --name "$1" --resource-type Microsoft.App/jobs \
      --query 'properties.template.containers[0].image' --output tsv
  fi
}

current_job_image_value="$(current_job_image "$MIGRATIONS_JOB_NAME")"
if [[ -n $current_job_image_value ]]; then
  export MIGRATIONS_IMAGE="$current_job_image_value"
  echo "Migrations image: keeping the current job image $current_job_image_value."
else
  unset MIGRATIONS_IMAGE
  echo "Migrations image: job not found, using the placeholder image from main.prod.bicepparam."
fi

current_job_image_value="$(current_job_image "$BACKUP_JOB_NAME")"
if [[ -n $current_job_image_value ]]; then
  export BACKUP_IMAGE="$current_job_image_value"
  echo "Backup image: keeping the current job image $current_job_image_value."
else
  unset BACKUP_IMAGE
  echo "Backup image: job not found, using the placeholder image from main.prod.bicepparam."
fi
unset current_job_image_value

# --- Managed certificates ----------------------------------------------------------------------------

# Issued certificates of the environment, so main.bicep binds an existing certificate directly instead of
# creating it again (and never unbinds the domain). Only "Succeeded": a pending one is created/validated again.
EXISTING_MANAGED_CERTIFICATES='[]'
if [[ "$(az resource list --resource-group "$RESOURCE_GROUP" --name "$CONTAINER_APPS_ENVIRONMENT_NAME" \
    --resource-type Microsoft.App/managedEnvironments --query 'length(@)' --output tsv)" == '1' ]]; then
  managed_certificates_query="[?type=='Microsoft.App/managedEnvironments/managedCertificates'"
  managed_certificates_query+=" && properties.provisioningState=='Succeeded']"
  managed_certificates_query+=".{name: name, subject: properties.subjectName}"
  EXISTING_MANAGED_CERTIFICATES="$(az containerapp env certificate list \
    --resource-group "$RESOURCE_GROUP" --name "$CONTAINER_APPS_ENVIRONMENT_NAME" \
    --query "$managed_certificates_query" --output json | jq --compact-output '.')"
  unset managed_certificates_query
fi
export EXISTING_MANAGED_CERTIFICATES
echo "Managed certificates (issued): $EXISTING_MANAGED_CERTIFICATES"
