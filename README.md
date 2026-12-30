# BeRich

Personal finance tracker with an AI assistant. Built for personal use and as a portfolio project.

| Area | What it answers |
|---|---|
| **Spending** | How much came in, how much went out, on what, and where to save |
| **Investments** | What I own, what it cost and how much it returned |
| **Lending** | Who owes me, what I owe and when it is due |

**Stack:** .NET 10, ASP.NET Core, EF Core, PostgreSQL. The React frontend comes after the backend.

## Getting started

Requires the .NET SDK 10.0.4xx, 10.0.404 or later, and Docker (Docker Desktop or OrbStack) running.

```bash
dotnet tool restore
dotnet build
```

### Database

PostgreSQL 18 runs in Docker, listening only on `127.0.0.1:5432`. It has two users: `berich_migrator` owns the tables and applies migrations; `berich_app` is what the API uses, with fewer permissions.

1. Copy the template and replace every password:

   ```bash
   cp .env.example .env
   ```

2. Start PostgreSQL. The users are created the first time, when the volume is empty; after changing a password in `.env`, recreate it with `docker compose down -v` (this erases the data).

   ```bash
   docker compose up -d
   ```

3. Give the API the same passwords through user-secrets, which stay outside the repository:

   ```bash
   dotnet user-secrets set --project src/BeRich.Api "ConnectionStrings:Migrator" "Host=127.0.0.1;Port=5432;Database=berich;Username=berich_migrator;Password=<BERICH_MIGRATOR_PASSWORD>"
   dotnet user-secrets set --project src/BeRich.Api "ConnectionStrings:App" "Host=127.0.0.1;Port=5432;Database=berich;Username=berich_app;Password=<BERICH_APP_PASSWORD>"
   ```

4. Apply the migrations. The API never does it on startup; run this again after pulling new migrations.

   ```bash
   dotnet run --project src/BeRich.Api -- db migrate
   ```

### Run and test

```bash
dotnet run --project src/BeRich.Api
```

```bash
dotnet test
```

The integration tests start their own PostgreSQL containers through Testcontainers, so they only need Docker running, not the database above.

`GET /health` answers `200` when the API reaches the database and `503` when it does not. Logs are written to the console as JSON, one object per line.

## Documentation

**Start with the [project context](docs/context.md).**

1. [Architecture and standards](docs/architecture.md)
2. [Business rules](docs/business-rules.md)
3. [Database](docs/database.md)
4. [Endpoints](docs/api.md)
5. [Security](docs/security.md)
6. [AI assistant](docs/ai-assistant.md)
7. [AI security](docs/ai-security.md)
8. [Roadmap and specs](docs/roadmap.md)
