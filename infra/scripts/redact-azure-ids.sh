#!/usr/bin/env bash
# Filter (stdin → stdout) that replaces the subscription and tenant ids with "<subscription>" and "<tenant>".
# Use it for everything written to $GITHUB_STEP_SUMMARY: the repository is public, and ::add-mask:: hides values
# only in the log, not in job summaries. Also strips ANSI colour codes (az what-if output).
#   az deployment group what-if ... | bash infra/scripts/redact-azure-ids.sh >> "$GITHUB_STEP_SUMMARY"
# Reads AZURE_SUBSCRIPTION_ID and AZURE_TENANT_ID; an unset id is left as is (nothing to replace).
set -euo pipefail

# GUIDs contain only hex digits and "-", so they are safe in a sed pattern. "I": ARM ids are not always lowercase.
for id in "${AZURE_SUBSCRIPTION_ID:-}" "${AZURE_TENANT_ID:-}"; do
  if [[ -n $id && ! $id =~ ^[0-9A-Fa-f-]+$ ]]; then
    echo '::error::AZURE_SUBSCRIPTION_ID / AZURE_TENANT_ID must be GUIDs.' >&2
    exit 1
  fi
done

expressions=(-e 's/\x1b\[[0-9;]*m//g')
if [[ -n ${AZURE_SUBSCRIPTION_ID:-} ]]; then
  expressions+=(-e "s/${AZURE_SUBSCRIPTION_ID}/<subscription>/Ig")
fi
if [[ -n ${AZURE_TENANT_ID:-} ]]; then
  expressions+=(-e "s/${AZURE_TENANT_ID}/<tenant>/Ig")
fi

sed "${expressions[@]}"
