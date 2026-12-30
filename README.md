# BeRich

Personal finance tracker with an AI assistant. Built for personal use and as a portfolio project.

| Area | What it answers |
|---|---|
| **Spending** | How much came in, how much went out, on what, and where to save |
| **Investments** | What I own, what it cost and how much it returned |
| **Lending** | Who owes me, what I owe and when it is due |

**Stack:** .NET 10, ASP.NET Core, EF Core, PostgreSQL. The React frontend comes after the backend.

## Getting started

Requires the .NET SDK 10.0.4xx, 10.0.404 or later.

```bash
dotnet build
```

```bash
dotnet test
```

```bash
dotnet run --project src/BeRich.Api
```

The API has no endpoints yet. PostgreSQL, through Docker, becomes a requirement in the next step.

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
