# Local containers
Used only by ZubeClaim AI, defined in `compose.yaml`. Each listens only on `127.0.0.1`.

| Container | Purpose | Start | Stop |
|---|---|---|---|
| `zubeclaim-postgres`, port 5433 | Database | `scripts/setup-local-db.sh`, later `docker start zubeclaim-postgres` | `docker stop zubeclaim-postgres` |
| `zubeclaim-scanner`, port 8073 | Virus scanner, about 1 GB of memory | `scripts/scanner.sh start` | `scripts/scanner.sh stop` |
| `zubeclaim-ai-service` | Reads documents. No internet, no database | `scripts/ai-service.sh start` | `scripts/ai-service.sh stop` |
| `zubeclaim-ai-door`, port 8072 | The only way into the reader | Together with the reader | Together with the reader |

Run the commands from the project folder. `scripts/setup-local-db.sh` also updates the tables and is safe to run again.

## Database
- Random passwords are stored in `~/.config/zubeclaim-ai`, readable only by you. The API's connection settings are in .NET user-secrets, which are **not encrypted**. Use synthetic data only.
- There are four accounts: `zubeclaim_admin` (setup only; the API refuses to start with it), `zubeclaim_migrator` (owns the tables), `zubeclaim_app` (the API) and `zubeclaim_worker` (background work, without rights on tables).
- `zubeclaim_test` is a separate database for automatic tests.
- If a password file is lost, do not delete the volume. Reset the account's password as administrator inside the container instead.

## Never run
`docker compose down -v`, `docker system prune --volumes` and `docker volume prune` delete stored data. The last two could also destroy other projects' data.
