# Local database
PostgreSQL 17 for development, in a container used only by ZubeClaim AI.

| Task | Command (from the repository root) |
|---|---|
| Create, update or start | `scripts/setup-local-db.sh` |
| Stop | `docker stop zubeclaim-postgres` |
| Start again | `docker start zubeclaim-postgres` |
| Status | `docker ps --filter name=zubeclaim-postgres` |

- It listens only on `127.0.0.1:5433`.
- Two random passwords are stored in `~/.config/zubeclaim-ai`, readable only by you. The API's connection setting is stored in .NET user-secrets, which is **not encrypted**. Use synthetic data only.
- `zubeclaim_admin` is for setup. The API refuses to start with it and uses `zubeclaim_app`, which can connect but cannot create tables, roles or databases.
- `zubeclaim_test` is a separate database for automated tests.
- Data stays in the `zubeclaim_pgdata` volume. Never run `docker compose down -v`, `docker system prune --volumes` or `docker volume prune`; the last two could also destroy other projects' data.
- If a password file is lost, do not delete the volume. Reset the role password as administrator inside the container instead.
