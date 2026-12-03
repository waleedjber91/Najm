# Najm (نجم)

Scheduled mobile car-wash platform for Amman, Jordan. The product and architecture baseline is in
[docs/CAR_WASH_PLATFORM_ARCHITECTURE.md](docs/CAR_WASH_PLATFORM_ARCHITECTURE.md).

> "Najm" is a temporary product name. Branding must stay configurable.

## Repository layout

```text
backend/            ASP.NET Core modular monolith (Najm.sln)
  src/Najm.Api/       HTTP host: startup, Swagger, health checks
  src/Modules/        Business modules (added from Phase 1 on)
  src/BuildingBlocks/ Shared Domain / Application / Infrastructure code
  tests/              Unit and integration tests
apps/               Flutter customer & employee apps, React admin (later phases)
docs/               Architecture blueprint and API notes
infra/local/        Docker Compose for local PostgreSQL
```

## Prerequisites (macOS)

| Tool | Needed for | Status on this machine |
|------|------------|------------------------|
| .NET SDK 11 | Backend | installed |
| Docker Desktop | Local PostgreSQL | installed, daemon must be running |
| Flutter SDK + Xcode + Android Studio | Mobile apps (later phases) | Flutter installed |
| Node.js LTS | React admin (later phases) | **not installed** (`brew install node@22`) |

## Run locally

```bash
# 1. Start PostgreSQL (start Docker Desktop first)
docker compose -f infra/local/docker-compose.yml up -d

# 2. Run the API
cd backend
dotnet run --project src/Najm.Api
```

Then open:

- Swagger UI: `http://localhost:<port>/swagger` (port is printed on startup; see `src/Najm.Api/Properties/launchSettings.json`)
- OpenAPI JSON: `/openapi/v1.json`
- Liveness: `/health`
- Readiness (checks PostgreSQL): `/health/ready`

The development connection string lives in `backend/src/Najm.Api/appsettings.Development.json` and matches
the Docker Compose defaults. Override it with user secrets or the `ConnectionStrings__Najm` environment
variable. Never commit real credentials.

## Tests

```bash
cd backend
dotnet test
```

CI runs build and tests on every push/PR touching `backend/` (`.github/workflows/backend.yml`).
