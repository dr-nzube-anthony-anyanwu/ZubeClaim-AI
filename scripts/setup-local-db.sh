#!/usr/bin/env bash
# Creates or updates the local ZubeClaim database. Safe to run again; it never deletes data.
# Passwords are random, are never shown, and stay outside the repository.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."

umask 077
set -a
source config/local-ports.env
set +a
export ZUBECLAIM_SECRETS_DIR="${ZUBECLAIM_SECRETS_DIR:-$HOME/.config/zubeclaim-ai}"
mkdir -p "$ZUBECLAIM_SECRETS_DIR"
chmod 700 "$ZUBECLAIM_SECRETS_DIR"

new_password() {
  local file="$ZUBECLAIM_SECRETS_DIR/$1"
  [ -s "$file" ] || openssl rand -hex 24 | tr -d '\n' > "$file"
  chmod 600 "$file"
}
new_password postgres-admin.password
new_password postgres-app.password

if [ -z "$(docker ps -q --filter name='^zubeclaim-postgres$')" ] && ss -ltnH "sport = :$ZUBECLAIM_DB_PORT" | grep -q .; then
  echo "Port $ZUBECLAIM_DB_PORT is already used by another program. Nothing was changed." >&2
  exit 1
fi

docker compose -f infrastructure/compose.yaml up --detach --wait postgres

app_password=$(<"$ZUBECLAIM_SECRETS_DIR/postgres-app.password")

# The SQL goes through standard input, so the password never appears in the process list.
docker exec -i --user postgres zubeclaim-postgres \
  psql --quiet --no-psqlrc --set ON_ERROR_STOP=1 -U zubeclaim_admin -d postgres >/dev/null <<SQL
SET log_min_error_statement = panic; -- keep the password out of the server log if this fails
SELECT 'CREATE ROLE zubeclaim_app' WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'zubeclaim_app') \gexec
ALTER ROLE zubeclaim_app WITH LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS NOINHERIT
  CONNECTION LIMIT 20 PASSWORD '$app_password';
SELECT 'CREATE DATABASE zubeclaim_test' WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'zubeclaim_test') \gexec
REVOKE ALL ON DATABASE postgres, template1, zubeclaim, zubeclaim_test FROM PUBLIC;
GRANT CONNECT ON DATABASE zubeclaim, zubeclaim_test TO zubeclaim_app;
\connect zubeclaim
REVOKE ALL ON SCHEMA public FROM PUBLIC;
\connect zubeclaim_test
REVOKE ALL ON SCHEMA public FROM PUBLIC;
SQL

save_setting() { # user-secrets ID, database
  printf '{"ConnectionStrings:ZubeClaim":"Host=127.0.0.1;Port=%s;Database=%s;Username=zubeclaim_app;Password=%s"}' \
    "$ZUBECLAIM_DB_PORT" "$2" "$app_password" | dotnet user-secrets set --id "$1" >/dev/null
}
save_setting ZubeClaim-AI-Local-Development zubeclaim
save_setting ZubeClaim-AI-Local-Tests zubeclaim_test

echo "Local database is ready on 127.0.0.1:$ZUBECLAIM_DB_PORT. No password was displayed."
