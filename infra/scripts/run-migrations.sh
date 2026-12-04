#!/usr/bin/env bash
# Starts the migrations job (caj-most-migrate) and waits for the result. Used by .github/workflows/deploy.yml after
# the Bicep deployment has set the job's image to the new migrations bundle, and before the API image changes.
#   bash infra/scripts/run-migrations.sh
# Requires: az (logged in), jq, RESOURCE_GROUP.
# Optional: MIGRATIONS_JOB_NAME (caj-most-migrate), LOG_ANALYTICS_NAME (log-most-prod),
#   MIGRATIONS_TIMEOUT_SECONDS (1500: two attempts of the job's 600 s replicaTimeout plus start-up),
#   MIGRATIONS_LOG_WAIT_SECONDS (180: Log Analytics ingestion delay), MIGRATIONS_LOG_FILE (migrations.log).
# Writes "execution" and "status" to $GITHUB_OUTPUT (when set) and the job's console log to MIGRATIONS_LOG_FILE.
# Exit code: 0 only when the execution succeeded.
#
# The log comes from Log Analytics (ContainerAppConsoleLogs_CL): replicas of a finished execution are gone, so
# `az containerapp job logs show` has nothing to stream. The bundle never prints the connection string
# (src/Most.Api/Dockerfile.migrations); fetching the log is best effort and never fails the script.
set -euo pipefail

: "${RESOURCE_GROUP:?RESOURCE_GROUP is required}"
job="${MIGRATIONS_JOB_NAME:-caj-most-migrate}"
workspace_name="${LOG_ANALYTICS_NAME:-log-most-prod}"
timeout="${MIGRATIONS_TIMEOUT_SECONDS:-1500}"
log_wait="${MIGRATIONS_LOG_WAIT_SECONDS:-180}"
log_file="${MIGRATIONS_LOG_FILE:-migrations.log}"
poll_interval=15

write_output() {
  if [[ -n ${GITHUB_OUTPUT:-} ]]; then
    echo "$1=$2" >> "$GITHUB_OUTPUT"
  fi
}

# --- Start and wait ----------------------------------------------------------------------------------

image="$(az containerapp job show --name "$job" --resource-group "$RESOURCE_GROUP" \
  --query 'properties.template.containers[0].image' --output tsv)"
echo "Starting $job ($image)."

execution="$(az containerapp job start --name "$job" --resource-group "$RESOURCE_GROUP" \
  --query name --output tsv)"
write_output execution "$execution"
echo "Execution: $execution"

status='Unknown'
deadline=$((SECONDS + timeout))
while :; do
  status="$(az containerapp job execution show --name "$job" --resource-group "$RESOURCE_GROUP" \
    --job-execution-name "$execution" --query properties.status --output tsv)"
  case "$status" in
    Succeeded | Failed | Stopped | Degraded) break ;;
  esac
  if ((SECONDS >= deadline)); then
    echo "::error::Execution $execution did not finish within ${timeout} s (status: $status)."
    status="TimedOut"
    break
  fi
  echo "Status: $status, waiting ${poll_interval} s."
  sleep "$poll_interval"
done
echo "Execution $execution: $status."
write_output status "$status"

# --- Console log from Log Analytics (best effort) ----------------------------------------------------

fetch_log() {
  local workspace_id="$1" query body
  # The execution's replicas are named "<execution>-<suffix>".
  query="ContainerAppConsoleLogs_CL
| where tostring(column_ifexists('ContainerGroupName_s', '')) startswith '${execution}'
| project TimeGenerated, Log_s
| order by TimeGenerated asc
| take 1000"
  body="$(jq --null-input --arg query "$query" '{query: $query}')"
  # A workspace without any console log yet has no such table: treat the error as "no rows".
  az rest --method post --only-show-errors \
    --url "https://api.loganalytics.io/v1/workspaces/${workspace_id}/query" \
    --resource 'https://api.loganalytics.io' \
    --body "$body" 2>/dev/null \
    | jq --raw-output '.tables[0].rows[]? | "\(.[0]) \(.[1])"' || true
}

: > "$log_file"
if workspace_id="$(az monitor log-analytics workspace show --resource-group "$RESOURCE_GROUP" \
    --workspace-name "$workspace_name" --query customerId --output tsv 2>/dev/null)" && [[ -n $workspace_id ]]; then
  log_deadline=$((SECONDS + log_wait))
  previous_count=-1
  while :; do
    fetch_log "$workspace_id" > "$log_file.tmp"
    count="$(wc -l < "$log_file.tmp")"
    mv "$log_file.tmp" "$log_file"
    # Done when lines arrived and two reads in a row return the same number of lines.
    if ((count > 0 && count == previous_count)) || ((SECONDS >= log_deadline)); then
      break
    fi
    previous_count="$count"
    sleep 20
  done
else
  echo "::warning::Log Analytics workspace $workspace_name not found; no migrations log."
fi

if [[ -s $log_file ]]; then
  echo "::group::Migrations log ($execution)"
  cat "$log_file"
  echo '::endgroup::'
else
  echo "::warning::No console log of $execution in Log Analytics yet (ingestion can take a few minutes)."
fi

[[ $status == 'Succeeded' ]]
