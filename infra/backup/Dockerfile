# Logical backup of the MOST database: pg_dump -Fc → Blob Storage with the managed identity (spec 003d).
# Built by deploy.yml as ghcr.io/grzes88/most-backup:<sha>, run by the Container Apps Job caj-most-backup.
# Build context: this directory (docker build -f infra/backup/Dockerfile infra/backup).

# pg_dump must be the same major version as the server or newer: the server is PostgreSQL 17.
FROM alpine:3.22

# postgresql17-client: pg_dump/pg_restore 17; curl: identity endpoint and Blob REST API; jq: token response.
RUN apk add --no-cache postgresql17-client curl jq ca-certificates \
    && adduser -D -H -u 10001 backup

COPY --chmod=755 backup.sh /usr/local/bin/backup.sh

# Non-root; the dump is written to /tmp (ephemeral storage of the replica) and removed after the upload.
USER 10001
WORKDIR /tmp

ENTRYPOINT ["/usr/local/bin/backup.sh"]
