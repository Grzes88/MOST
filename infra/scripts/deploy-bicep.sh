#!/usr/bin/env bash
# Starts `az deployment group create` without waiting and polls the deployment until it finishes, refreshing the
# OIDC login on the way. Shared by .github/workflows/deploy.yml ("Apply Bicep") and infra.yml ("Deploy").
#   . infra/scripts/prepare-deployment.sh   # exports the bicepparam inputs (password, images, certificates)
#   bash infra/scripts/deploy-bicep.sh
# Requires: az (logged in by azure/login), curl, RESOURCE_GROUP, PARAMETERS_FILE, DEPLOYMENT_NAME,
#   AZURE_CLIENT_ID, AZURE_TENANT_ID, AZURE_SUBSCRIPTION_ID; for the login refresh also the job permission
#   "id-token: write" (GitHub then sets ACTIONS_ID_TOKEN_REQUEST_URL and ACTIONS_ID_TOKEN_REQUEST_TOKEN).
# Optional: DEPLOYMENT_TIMEOUT_SECONDS (2700 = 45 min), DEPLOYMENT_POLL_SECONDS (30),
#   AZURE_LOGIN_REFRESH_SECONDS (240), DEPLOYMENT_OUTPUTS_FILE (outputs.json).
# Writes the deployment outputs (JSON) to DEPLOYMENT_OUTPUTS_FILE and "state" to $GITHUB_OUTPUT (when set).
# On failure lists the deployment operations that did not succeed, in the log and in $GITHUB_STEP_SUMMARY
# (through redact-azure-ids.sh). Exit code: 0 only when the deployment succeeded.
#
# Why (infra/README.md, "Lekcje z v0.3.0"):
# - azure/login exchanges a GitHub OIDC token (valid for minutes) for an Azure token (about an hour) and never
#   repeats it. A synchronous `az deployment group create` that runs longer fails with AADSTS700024 ("Client
#   assertion is not within its valid time range") when az needs a new Azure token. Here every poll is a short
#   call, and the login is repeated with a fresh GitHub token every AZURE_LOGIN_REFRESH_SECONDS and after an
#   authentication error. The steps after this script (migrations, API image) then start with a fresh login too.
# - A deployment that hangs (v0.3.0: Static Web App domain, 3 h 27 min) stops the workflow after
#   DEPLOYMENT_TIMEOUT_SECONDS instead of the 6 h job limit; the log shows which operations are still running.
#   The deployment itself is NOT cancelled (a half-cancelled domain or certificate is worse than a finished one).
set -euo pipefail

: "${RESOURCE_GROUP:?RESOURCE_GROUP is required}"
: "${PARAMETERS_FILE:?PARAMETERS_FILE is required}"
: "${DEPLOYMENT_NAME:?DEPLOYMENT_NAME is required}"
timeout="${DEPLOYMENT_TIMEOUT_SECONDS:-2700}"
poll_interval="${DEPLOYMENT_POLL_SECONDS:-30}"
login_interval="${AZURE_LOGIN_REFRESH_SECONDS:-240}"
outputs_file="${DEPLOYMENT_OUTPUTS_FILE:-outputs.json}"
# Consecutive failed status reads (network, throttling, expired login) tolerated before giving up.
max_read_errors=5
# Every Nth poll also lists the operations that are not finished yet.
operations_every=4

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
error_file="$(mktemp)"
trap 'rm -f "$error_file"' EXIT

write_output() {
  if [[ -n ${GITHUB_OUTPUT:-} ]]; then
    echo "$1=$2" >> "$GITHUB_OUTPUT"
  fi
}

elapsed() {
  printf '%dm%02ds' $((SECONDS / 60)) $((SECONDS % 60))
}

# --- OIDC login refresh ------------------------------------------------------------------------------

can_refresh_login=false
if [[ -n ${ACTIONS_ID_TOKEN_REQUEST_URL:-} && -n ${ACTIONS_ID_TOKEN_REQUEST_TOKEN:-} ]]; then
  : "${AZURE_CLIENT_ID:?AZURE_CLIENT_ID is required}"
  : "${AZURE_TENANT_ID:?AZURE_TENANT_ID is required}"
  : "${AZURE_SUBSCRIPTION_ID:?AZURE_SUBSCRIPTION_ID is required}"
  can_refresh_login=true
else
  echo '::warning::No GitHub OIDC request token (job permission "id-token: write"): the Azure login is not refreshed.'
fi
last_login=$SECONDS

# Requests a new GitHub OIDC token (audience of the federated credential, docs/deploy.md step 3) and logs in
# with it again. Returns non-zero on failure; the caller decides whether that is fatal.
refresh_login() {
  [[ $can_refresh_login == true ]] || return 1
  local response token
  if ! response="$(curl --silent --show-error --fail --max-time 30 \
      --header "Authorization: Bearer $ACTIONS_ID_TOKEN_REQUEST_TOKEN" \
      "${ACTIONS_ID_TOKEN_REQUEST_URL}&audience=api%3A%2F%2FAzureADTokenExchange")"; then
    echo '::warning::Cannot get a GitHub OIDC token.'
    return 1
  fi
  # {"count":…,"value":"<jwt>"}: a JWT contains no quotes, so sed is enough (no jq needed).
  token="$(printf '%s' "$response" | sed -n 's/.*"value"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p')"
  if [[ -z $token ]]; then
    echo '::warning::Unexpected response for the GitHub OIDC token.'
    return 1
  fi
  echo "::add-mask::$token"
  if ! az login --service-principal --username "$AZURE_CLIENT_ID" --tenant "$AZURE_TENANT_ID" \
      --federated-token "$token" --output none 2>"$error_file"; then
    echo '::warning::az login with a fresh GitHub OIDC token failed.'
    sed 's/^/  /' "$error_file"
    return 1
  fi
  az account set --subscription "$AZURE_SUBSCRIPTION_ID" --output none || return 1
  last_login=$SECONDS
  echo "Azure login refreshed ($(elapsed))."
}

is_auth_error() {
  grep -Eq 'AADSTS|InvalidAuthenticationToken|ExpiredAuthenticationToken|az login' "$error_file"
}

# --- Failure report ----------------------------------------------------------------------------------

# Operations whose state is not "Succeeded", one per line: state | resource type | name | code | message.
# Resource type and name only, never the resource id (it contains the subscription id).
list_unfinished_operations() {
  local query="[?properties.provisioningState!='Succeeded'].join(' | ', ["
  query+="properties.provisioningState,"
  query+=" properties.targetResource.resourceType || '-',"
  query+=" properties.targetResource.resourceName || '-',"
  query+=" properties.statusMessage.error.code || '-',"
  query+=" properties.statusMessage.error.details[0].message || properties.statusMessage.error.message || '-'"
  query+="])"
  az deployment operation group list --resource-group "$RESOURCE_GROUP" --name "$DEPLOYMENT_NAME" \
    --query "$query" --output tsv
}

report_failure() {
  local state="$1" operations top_error
  operations="$(list_unfinished_operations 2>&1 || true)"
  top_error="$(az deployment group show --resource-group "$RESOURCE_GROUP" --name "$DEPLOYMENT_NAME" \
    --query "join(': ', [properties.error.code || '-', properties.error.message || '-'])" --output tsv 2>&1 || true)"
  echo "::error::Deployment $DEPLOYMENT_NAME: $state after $(elapsed)."
  echo "Deployment error: $top_error"
  echo 'Operations that did not succeed (state | type | name | code | message):'
  printf '%s\n' "${operations:-(none)}" | sed 's/^/  /'
  if [[ -n ${GITHUB_STEP_SUMMARY:-} ]]; then
    {
      echo "## Bicep deployment \`$DEPLOYMENT_NAME\`: $state"
      echo
      echo "After $(elapsed). Deployment error: ${top_error:-none}"
      echo
      echo 'Operations that did not succeed (state | type | name | code | message):'
      echo
      echo '```text'
      printf '%s\n' "${operations:-(none)}"
      echo '```'
    } | bash "$script_dir/redact-azure-ids.sh" >> "$GITHUB_STEP_SUMMARY"
  fi
}

# --- Start -------------------------------------------------------------------------------------------

echo "Starting deployment $DEPLOYMENT_NAME in $RESOURCE_GROUP (timeout ${timeout} s)."
# Template validation errors are returned here, synchronously; az prints them.
if ! az deployment group create \
    --resource-group "$RESOURCE_GROUP" \
    --name "$DEPLOYMENT_NAME" \
    --parameters "$PARAMETERS_FILE" \
    --no-wait; then
  echo "::error::Deployment $DEPLOYMENT_NAME was not accepted (see the az error above)."
  write_output state NotStarted
  exit 1
fi

# --- Wait --------------------------------------------------------------------------------------------

state='Unknown'
read_errors=0
polls=0
deadline=$((SECONDS + timeout))
while :; do
  if ((SECONDS - last_login >= login_interval)); then
    refresh_login || true
  fi

  if state_read="$(az deployment group show --resource-group "$RESOURCE_GROUP" --name "$DEPLOYMENT_NAME" \
      --query properties.provisioningState --output tsv 2>"$error_file")"; then
    state="$state_read"
    read_errors=0
  else
    read_errors=$((read_errors + 1))
    echo "::warning::Cannot read the deployment state (${read_errors}/${max_read_errors}):"
    sed 's/^/  /' "$error_file"
    if is_auth_error; then
      refresh_login || true
    fi
    if ((read_errors >= max_read_errors)); then
      echo "::error::Gave up reading the state of deployment $DEPLOYMENT_NAME; it may still be running in Azure."
      write_output state Unknown
      exit 1
    fi
  fi

  case "$state" in
    Succeeded | Failed | Canceled) break ;;
  esac

  if ((SECONDS >= deadline)); then
    state='TimedOut'
    break
  fi

  polls=$((polls + 1))
  echo "State: $state ($(elapsed)), next check in ${poll_interval} s."
  if ((polls % operations_every == 0)); then
    echo 'Not finished yet (state | type | name | code | message):'
    list_unfinished_operations 2>/dev/null | sed 's/^/  /' || true
  fi
  sleep "$poll_interval"
done

write_output state "$state"

if [[ $state != 'Succeeded' ]]; then
  report_failure "$state"
  if [[ $state == 'TimedOut' ]]; then
    echo "The deployment was not cancelled and may still finish. Check it with:"
    echo "  az deployment group show --resource-group $RESOURCE_GROUP --name $DEPLOYMENT_NAME --query properties.provisioningState"
    echo 'Most likely cause of a hang: missing role, see docs/deploy.md step 4 (Reader on the subscription).'
  fi
  exit 1
fi

az deployment group show --resource-group "$RESOURCE_GROUP" --name "$DEPLOYMENT_NAME" \
  --query properties.outputs --output json > "$outputs_file"
echo "Deployment $DEPLOYMENT_NAME succeeded after $(elapsed)."
