#!/bin/sh
# Logical backup of one PostgreSQL database to Azure Blob Storage (spec 003d, infra/README.md "Kopie logiczne").
#
#   pg_dump -Fc → most-<UTC timestamp>.dump → PUT Blob to <STORAGE_ACCOUNT>/<BACKUP_CONTAINER>
#
# Authentication: the user-assigned managed identity of the Container Apps Job. Container Apps exposes a token
# endpoint (IDENTITY_ENDPOINT, header X-IDENTITY-HEADER); AZURE_CLIENT_ID selects the identity. The storage account
# accepts no shared keys, so there is no other way in.
#
# Inputs (environment): PGHOST, PGPORT, PGDATABASE, PGUSER, PGPASSWORD, PGSSLMODE (libpq), AZURE_CLIENT_ID,
# STORAGE_ACCOUNT, BACKUP_CONTAINER, IDENTITY_ENDPOINT and IDENTITY_HEADER (set by Container Apps).
#
# Never prints the password or the token. Exits non-zero on every failure (dump, empty or unreadable file,
# token, upload other than 201), so the job execution is marked as failed.

set -eu

fail() {
  echo "ERROR: $*" >&2
  exit 1
}

for name in PGHOST PGDATABASE PGUSER PGPASSWORD AZURE_CLIENT_ID STORAGE_ACCOUNT BACKUP_CONTAINER \
  IDENTITY_ENDPOINT IDENTITY_HEADER; do
  eval "value=\${$name:-}"
  [ -n "$value" ] || fail "$name is not set."
done
unset value

timestamp="$(date -u +%Y%m%dT%H%M%SZ)"
blob="${PGDATABASE}-${timestamp}.dump"
file="/tmp/${blob}"
response="/tmp/upload-response.xml"
trap 'rm -f "$file" "$response"' EXIT

echo "Dumping database $PGDATABASE from $PGHOST ($(pg_dump --version))."
pg_dump --format=custom --no-password --file="$file" || fail "pg_dump failed."

size="$(wc -c < "$file" | tr -d ' ')"
[ "$size" -gt 0 ] || fail "The dump is empty."
# The archive must be readable (table of contents), otherwise it is useless for a restore.
pg_restore --list "$file" > /dev/null || fail "The dump cannot be read by pg_restore."
echo "Dump: $blob, $size bytes."

# Access token for Azure Storage from the Container Apps identity endpoint.
token_response="$(curl --silent --show-error --fail --max-time 30 \
  --header "X-IDENTITY-HEADER: $IDENTITY_HEADER" \
  --get "$IDENTITY_ENDPOINT" \
  --data-urlencode 'resource=https://storage.azure.com/' \
  --data-urlencode 'api-version=2019-08-01' \
  --data-urlencode "client_id=$AZURE_CLIENT_ID")" || fail "Cannot get an access token from the identity endpoint."
token="$(printf '%s' "$token_response" | jq --raw-output '.access_token // empty')"
unset token_response
[ -n "$token" ] || fail "The identity endpoint returned no access token."

# Put Blob in one request (up to 5000 MiB); --upload-file streams the file instead of loading it into memory.
url="https://${STORAGE_ACCOUNT}.blob.core.windows.net/${BACKUP_CONTAINER}/${blob}"
status="$(curl --silent --show-error --max-time 1500 \
  --request PUT --upload-file "$file" \
  --header "Authorization: Bearer $token" \
  --header 'x-ms-version: 2025-01-05' \
  --header 'x-ms-blob-type: BlockBlob' \
  --header 'Content-Type: application/octet-stream' \
  --output "$response" --write-out '%{http_code}' \
  "$url")" || fail "Upload request failed."
unset token

if [ "$status" != '201' ]; then
  # The error body (XML with an error code) contains no secrets.
  cat "$response" >&2 || true
  fail "Upload returned HTTP $status, expected 201."
fi

echo "Uploaded $blob ($size bytes) to ${STORAGE_ACCOUNT}/${BACKUP_CONTAINER}."
