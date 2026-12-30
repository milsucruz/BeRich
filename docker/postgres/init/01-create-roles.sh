#!/usr/bin/env bash
# Creates the database users of BeRich (spec 01, B5 and B7).
# berich_migrator owns the objects and applies migrations.
# berich_app is used by the API and only gets the grants each migration gives it.
set -euo pipefail

: "${BERICH_MIGRATOR_PASSWORD:?BERICH_MIGRATOR_PASSWORD is required}"
: "${BERICH_APP_PASSWORD:?BERICH_APP_PASSWORD is required}"

psql --set ON_ERROR_STOP=1 \
  --username "$POSTGRES_USER" \
  --dbname "$POSTGRES_DB" \
  --set db="$POSTGRES_DB" \
  --set migrator_password="$BERICH_MIGRATOR_PASSWORD" \
  --set app_password="$BERICH_APP_PASSWORD" <<'SQL'
CREATE ROLE berich_migrator LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE PASSWORD :'migrator_password';
CREATE ROLE berich_app LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE PASSWORD :'app_password';

-- Nobody gets anything by default: no connection, no schemas, no temporary tables.
REVOKE ALL ON DATABASE :"db" FROM PUBLIC;
REVOKE ALL ON SCHEMA public FROM PUBLIC;

GRANT CONNECT, CREATE ON DATABASE :"db" TO berich_migrator;
GRANT CONNECT ON DATABASE :"db" TO berich_app;
SQL
