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

3. Give the API the same passwords through user-secrets, which stay outside the repository. The first line loads `.env` into the shell, so the passwords are not copied by hand:

   ```bash
   set -a; source .env; set +a
   dotnet user-secrets set --project src/BeRich.Api "ConnectionStrings:Migrator" "Host=127.0.0.1;Port=5432;Database=berich;Username=berich_migrator;Password=$BERICH_MIGRATOR_PASSWORD"
   dotnet user-secrets set --project src/BeRich.Api "ConnectionStrings:App" "Host=127.0.0.1;Port=5432;Database=berich;Username=berich_app;Password=$BERICH_APP_PASSWORD"
   ```

4. Apply the migrations. The API never does it on startup; run this again after pulling new migrations.

   ```bash
   dotnet run --project src/BeRich.Api -- db migrate
   ```

### User

There is no sign-up: the single user is created on the server. Each command asks for what it needs; passwords are typed twice, without being shown, and have at least 12 characters.

```bash
dotnet run --project src/BeRich.Api -- user create          # email and password; refuses if a user exists
dotnet run --project src/BeRich.Api -- user enable-2fa      # shows a key for an authenticator app, then asks for a code
dotnet run --project src/BeRich.Api -- user reset-password  # new password; open sessions end within 5 minutes
```

2FA is optional in the local environment (`ASPNETCORE_ENVIRONMENT=Development`) and required everywhere else. Running `user enable-2fa` again replaces the key.

### Run and test

```bash
dotnet run --project src/BeRich.Api
```

The API listens on `https://localhost:7180`. If it does not start because there is no development certificate, create one with `dotnet dev-certs https`; add `--trust` for the browser to accept it. In the local environment, Swagger UI is at `/swagger` and the OpenAPI document at `/openapi/v1.json`. To call a route that changes data from Swagger UI, run `GET /api/v1/auth/csrf` first and paste the token into `X-CSRF-TOKEN`; after signing in, get a new one.

```bash
dotnet test
```

The integration tests start their own PostgreSQL containers through Testcontainers, so they only need Docker running, not the database above.

`GET /health` answers `200` when the API reaches the database and `503` when it does not. Logs are written to the console as JSON, one object per line.

Sign-in uses a cookie and a CSRF token: call `GET /api/v1/auth/csrf`, then send the token in the `X-CSRF-TOKEN` header of `POST /api/v1/auth/login`, and request a new one after signing in. Run the API with the `https` profile (the default of `dotnet run`), because the cookies are `Secure`.

### Continuous integration

GitHub Actions runs [`ci.yml`](.github/workflows/ci.yml) on every pull request and on every push to `main`. It fails if any of these fails:

- `dotnet build`, with warnings as errors;
- `dotnet format --verify-no-changes`;
- `dotnet list package --vulnerable --include-transitive`, on any advisory of any severity;
- `dotnet test`, integration tests included;
- [gitleaks](https://github.com/gitleaks/gitleaks) over the whole Git history.

The first four run locally as written. `dotnet list package --vulnerable` exits with `0` even when it finds something: it passes only if it reports no vulnerable packages. To scan for secrets before pushing, with Docker running:

```bash
# gitleaks v8.30.1, the same image as in CI
docker run --rm -v "$PWD:/repo:ro" ghcr.io/gitleaks/gitleaks@sha256:c00b6bd0aeb3071cbcb79009cb16a60dd9e0a7c60e2be9ab65d25e6bc8abbb7f git --redact --no-banner /repo
```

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
