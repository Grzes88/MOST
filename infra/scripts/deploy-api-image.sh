#!/usr/bin/env bash
# Switches the API Container App to a new image, waits for the new revision and runs the smoke test
# (GET https://<fqdn>/health/ready = 200). On failure it puts the previous image back and exits with an error.
# Used by .github/workflows/deploy.yml after the migrations job succeeded.
#   NEW_IMAGE=ghcr.io/grzes88/most-api:<sha> bash infra/scripts/deploy-api-image.sh
# Requires: az (logged in), curl, RESOURCE_GROUP, CONTAINER_APP_NAME, NEW_IMAGE.
# Optional: REVISION_TIMEOUT_SECONDS (300), SMOKE_TIMEOUT_SECONDS (180: cold start with minReplicas 0).
# Writes previous_image, revision, fqdn, smoke (passed/failed) and rolled_back (true/false) to $GITHUB_OUTPUT.
#
# activeRevisionsMode is Single: the previous revision keeps the traffic until the new one is ready, so the smoke
# test runs only after latestReadyRevisionName is the new revision (otherwise it could hit the old one).
set -euo pipefail

: "${RESOURCE_GROUP:?RESOURCE_GROUP is required}"
: "${CONTAINER_APP_NAME:?CONTAINER_APP_NAME is required}"
: "${NEW_IMAGE:?NEW_IMAGE is required}"
revision_timeout="${REVISION_TIMEOUT_SECONDS:-300}"
smoke_timeout="${SMOKE_TIMEOUT_SECONDS:-180}"

write_output() {
  if [[ -n ${GITHUB_OUTPUT:-} ]]; then
    echo "$1=$2" >> "$GITHUB_OUTPUT"
  fi
}

app_query() {
  az containerapp show --name "$CONTAINER_APP_NAME" --resource-group "$RESOURCE_GROUP" --query "$1" --output tsv
}

previous_image="$(app_query 'properties.template.containers[0].image')"
fqdn="$(app_query 'properties.configuration.ingress.fqdn')"
write_output previous_image "$previous_image"
write_output fqdn "$fqdn"
write_output rolled_back false
echo "Previous image: $previous_image"
echo "New image:      $NEW_IMAGE"

health_url="https://${fqdn}/health/ready"

# HTTP status of /health/ready, "000" when there is no response. Also wakes a replica scaled to zero.
health_status() {
  curl --silent --output /dev/null --write-out '%{http_code}' --max-time 30 "$health_url" || true
}

# Waits until the new revision is the latest ready one. Returns 1 on failure or timeout.
wait_for_revision() {
  local revision="$1" deadline=$((SECONDS + revision_timeout)) ready state
  while :; do
    ready="$(app_query 'properties.latestReadyRevisionName')"
    if [[ $ready == "$revision" ]]; then
      echo "Revision $revision is ready."
      return 0
    fi
    state="$(az containerapp revision show --name "$CONTAINER_APP_NAME" --resource-group "$RESOURCE_GROUP" \
      --revision "$revision" --query '[properties.provisioningState, properties.runningState, properties.healthState]' \
      --output tsv | tr '\t' ' ')"
    if [[ $state == Failed* || $state == *' Failed '* ]]; then
      echo "::error::Revision $revision failed (provisioning, running, health: $state)."
      return 1
    fi
    if ((SECONDS >= deadline)); then
      echo "::error::Revision $revision not ready within ${revision_timeout} s (provisioning, running, health: $state)."
      return 1
    fi
    echo "Revision $revision: $state, latest ready: ${ready:-none}; waiting."
    health_status > /dev/null
    sleep 15
  done
}

smoke_test() {
  local deadline=$((SECONDS + smoke_timeout)) code
  while :; do
    code="$(health_status)"
    if [[ $code == '200' ]]; then
      echo "Smoke test: GET $health_url = 200."
      return 0
    fi
    if ((SECONDS >= deadline)); then
      echo "::error::Smoke test failed: GET $health_url = $code (limit ${smoke_timeout} s)."
      return 1
    fi
    echo "GET $health_url = $code, retrying in 10 s."
    sleep 10
  done
}

revision="$(az containerapp update --name "$CONTAINER_APP_NAME" --resource-group "$RESOURCE_GROUP" \
  --image "$NEW_IMAGE" --query properties.latestRevisionName --output tsv)"
write_output revision "$revision"
echo "New revision: $revision"

if wait_for_revision "$revision" && smoke_test; then
  write_output smoke passed
  exit 0
fi

write_output smoke failed
echo "::error::Rolling back to $previous_image."
az containerapp update --name "$CONTAINER_APP_NAME" --resource-group "$RESOURCE_GROUP" \
  --image "$previous_image" --query properties.latestRevisionName --output tsv
write_output rolled_back true
exit 1
