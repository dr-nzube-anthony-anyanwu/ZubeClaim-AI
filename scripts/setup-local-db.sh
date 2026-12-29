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
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
secrets=$ZUBECLAIM_SECRETS_DIR
mkdir -p "$secrets"
chmod 700 "$secrets"

for name in postgres-admin postgres-app postgres-migrator postgres-worker key-protection; do
  file="$secrets/$name.password"
  [ -s "$file" ] || openssl rand -hex 24 | tr -d '\n' > "$file"
  chmod 600 "$file"
done

# Shared by the API and the document reading service (ADR-028).
[ -s "$secrets/ai-service.key" ] || openssl rand -hex 32 | tr -d '\n' > "$secrets/ai-service.key"
chmod 600 "$secrets/ai-service.key"

# Encrypts the keys that protect sign-in cookies (ADR-017).
if [ ! -s "$secrets/key-protection.pfx" ]; then
  work=$(mktemp -d)
  openssl req -x509 -newkey rsa:3072 -sha256 -days 730 -nodes -subj "/CN=ZubeClaim local key protection" \
    -keyout "$work/key.pem" -out "$work/cert.pem" 2>/dev/null
  openssl pkcs12 -export -inkey "$work/key.pem" -in "$work/cert.pem" \
    -passout "file:$secrets/key-protection.password" -out "$secrets/key-protection.pfx"
  rm -r "$work"
fi

if [ -z "$(docker ps -q --filter name='^zubeclaim-postgres$')" ] && ss -ltnH "sport = :$ZUBECLAIM_DB_PORT" | grep -q .; then
  echo "Port $ZUBECLAIM_DB_PORT is already used by another program. Nothing was changed." >&2
  exit 1
fi

docker compose -f infrastructure/compose.yaml up --detach --wait postgres

app_password=$(<"$secrets/postgres-app.password")
migrator_password=$(<"$secrets/postgres-migrator.password")
worker_password=$(<"$secrets/postgres-worker.password")

# The SQL goes through standard input, so passwords never appear in the process list.
docker exec -i --user postgres zubeclaim-postgres \
  psql --quiet --no-psqlrc --set ON_ERROR_STOP=1 -U zubeclaim_admin -d postgres >/dev/null <<SQL
SET log_min_error_statement = panic; -- keep passwords out of the server log if this fails
SELECT 'CREATE ROLE zubeclaim_app' WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'zubeclaim_app') \gexec
SELECT 'CREATE ROLE zubeclaim_migrator' WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'zubeclaim_migrator') \gexec
ALTER ROLE zubeclaim_app WITH LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS NOINHERIT
  CONNECTION LIMIT 60 PASSWORD '$app_password';
ALTER ROLE zubeclaim_migrator WITH LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS NOINHERIT
  CONNECTION LIMIT 10 PASSWORD '$migrator_password';
SELECT 'CREATE ROLE zubeclaim_worker' WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'zubeclaim_worker') \gexec
ALTER ROLE zubeclaim_worker WITH LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS NOINHERIT
  CONNECTION LIMIT 20 PASSWORD '$worker_password';
SELECT 'CREATE DATABASE zubeclaim_test' WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'zubeclaim_test') \gexec
REVOKE ALL ON DATABASE postgres, template1, zubeclaim, zubeclaim_test FROM PUBLIC;
GRANT CONNECT ON DATABASE zubeclaim, zubeclaim_test TO zubeclaim_app, zubeclaim_worker;
GRANT CONNECT, CREATE ON DATABASE zubeclaim, zubeclaim_test TO zubeclaim_migrator; -- may create schemas, and owns only those
\connect zubeclaim
REVOKE ALL ON SCHEMA public FROM PUBLIC;
\connect zubeclaim_test
REVOKE ALL ON SCHEMA public FROM PUBLIC;
SQL

connection() { # database, role, password
  printf 'Host=127.0.0.1;Port=%s;Database=%s;Username=%s;Password=%s' "$ZUBECLAIM_DB_PORT" "$1" "$2" "$3"
}

dotnet build backend/tools/ZubeClaim.DevTools --verbosity quiet
tools=(dotnet run --no-build --project backend/tools/ZubeClaim.DevTools --)
for database in zubeclaim zubeclaim_test; do
  ZUBECLAIM_MIGRATIONS_CONNECTION=$(connection "$database" zubeclaim_migrator "$migrator_password") "${tools[@]}" migrate
done
ZUBECLAIM_MIGRATIONS_CONNECTION=$(connection zubeclaim zubeclaim_migrator "$migrator_password") \
  "${tools[@]}" seed-demo "$secrets/outbox"

common=$(printf '"KeyProtection:CertificatePath":"%s","KeyProtection:CertificatePassword":"%s"' \
  "$secrets/key-protection.pfx" "$(<"$secrets/key-protection.password")")
printf '{"ConnectionStrings:ZubeClaim":"%s","ConnectionStrings:Worker":"%s","Intelligence:Key":"%s","Assistants:KeyFile":"%s","Invitations:OutboxDirectory":"%s","Documents:Directory":"%s",%s}' \
  "$(connection zubeclaim zubeclaim_app "$app_password")" "$(connection zubeclaim zubeclaim_worker "$worker_password")" \
  "$(<"$secrets/ai-service.key")" "$secrets/openrouter.key" "$secrets/outbox" "$secrets/documents" "$common" |
  dotnet user-secrets set --id ZubeClaim-AI-Local-Development >/dev/null
# Only the tests also get the migration account, and only for the test database.
printf '{"ConnectionStrings:ZubeClaim":"%s","ConnectionStrings:Worker":"%s","ConnectionStrings:Migrations":"%s",%s}' \
  "$(connection zubeclaim_test zubeclaim_app "$app_password")" "$(connection zubeclaim_test zubeclaim_worker "$worker_password")" \
  "$(connection zubeclaim_test zubeclaim_migrator "$migrator_password")" "$common" |
  dotnet user-secrets set --id ZubeClaim-AI-Local-Tests >/dev/null

echo "Local database is ready on 127.0.0.1:$ZUBECLAIM_DB_PORT. No password was displayed."
echo "New invitations, if any, are in $secrets/outbox"
