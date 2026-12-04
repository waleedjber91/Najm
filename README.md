# Najm (نجم)

Scheduled mobile car-wash platform for Amman, Jordan. The product and architecture baseline is in
[docs/CAR_WASH_PLATFORM_ARCHITECTURE.md](docs/CAR_WASH_PLATFORM_ARCHITECTURE.md).

> "Najm" is a temporary product name. Admins change the name, colour and logo in the admin site
> (Administration → Branding); the admin site and both apps read it from `GET /api/v1/branding`.

## Repository layout

```text
backend/            ASP.NET Core modular monolith (Najm.sln)
  src/Najm.Api/       HTTP host: startup, Swagger, health checks
  src/Modules/        Business modules: Identity, Customers, Catalog, Coverage, Employees, Scheduling,
                      Bookings, Payments, Communications (notifications, Contact Us), Promotions (coupons),
                      Administration (audit log, branding)
  src/BuildingBlocks/ Shared Domain / Application / Infrastructure code
  tests/              Unit and integration tests
apps/admin/         React admin dashboard (Vite + TypeScript, Arabic/English)
apps/employee_flutter/  Flutter employee app (jobs, visit steps, photos, cash), Arabic/English
apps/customer_flutter/  Flutter customer app (booking, visit tracking, receipts, ratings), Arabic/English
docs/               Architecture blueprint, API notes (docs/api/) and the MVP acceptance checklist
infra/local/        Docker Compose for local PostgreSQL
```

## Prerequisites (macOS)

| Tool | Needed for | Status on this machine |
|------|------------|------------------------|
| .NET SDK 11 | Backend | installed |
| Docker Desktop | Local PostgreSQL | installed, daemon must be running |
| Flutter SDK + Xcode + Android Studio | Mobile apps | Flutter and Xcode installed |
| Node.js 22 LTS | React admin | installed (`brew install node@22`) |

## Run locally

```bash
# 1. Start PostgreSQL (start Docker Desktop first)
docker compose -f infra/local/docker-compose.yml up -d

# 2. Run the API
cd backend
dotnet run --project src/Najm.Api

# 3. Run the admin dashboard (second terminal)
cd apps/admin
npm install
npm run dev
```

The admin dashboard is at http://localhost:5173 (it proxies `/api` to the API on port 5191). Sign in with the
bootstrap admin number (see below). See [apps/admin/README.md](apps/admin/README.md).

The employee app runs on an iOS simulator or device with `flutter run` in `apps/employee_flutter`. See
[apps/employee_flutter/README.md](apps/employee_flutter/README.md).

Then open:

- Swagger UI: http://localhost:5191/swagger (use **Authorize** with an access token)
- OpenAPI JSON: `/openapi/v1.json`
- Liveness: `/health`
- Readiness (checks PostgreSQL): `/health/ready`

In Development the API applies database migrations on startup (`Database:MigrateOnStartup`).

### Signing in locally

Development uses the **Fake OTP provider**. No WhatsApp message is sent, and the code is always `123456`.

1. `POST /api/v1/auth/otp/request` with `{ "mobile": "0791234567" }`
2. `POST /api/v1/auth/otp/verify` with `{ "mobile": "0791234567", "code": "123456" }`
3. Paste `accessToken` into Swagger's **Authorize** dialog and call `GET /api/v1/me`.

To get an admin account, set a bootstrap admin number. It is created on the next start:

```bash
cd backend
dotnet user-secrets set "Identity:Bootstrap:AdminMobile" "0790000000" --project src/Najm.Api
```

Then sign in with `"app": "Admin"`. The admin API (catalog, vehicle lists, service areas, employees,
shifts, scheduling settings) is under `/api/v1/admin/...`. Employees you create sign in with `"app": "Employee"`.

API docs for app developers: [docs/api/identity.md](docs/api/identity.md) (sign-in, conventions) and
[docs/api/catalog-coverage-customers.md](docs/api/catalog-coverage-customers.md) (catalog, coverage, vehicles, addresses) and
[docs/api/employees-scheduling.md](docs/api/employees-scheduling.md) (employees, shifts, availability) and
[docs/api/bookings.md](docs/api/bookings.md) (booking lifecycle, admin bookings and customers) and
[docs/api/employee-and-payments.md](docs/api/employee-and-payments.md) (employee visits, photos, cash and receipts) and
[docs/api/admin-operations.md](docs/api/admin-operations.md) (attendance, reports, CSV exports, audit log, branding,
customer deactivation).

### Configuration and secrets

| Setting | Development | Other environments |
|---|---|---|
| `ConnectionStrings:Najm` | `appsettings.Development.json` (Docker defaults) | **required** |
| `Identity:Otp:Provider` | `Fake` | **required**. `Fake` is refused in Production; Hivouch adapter pending |
| `Identity:Otp:HashKey` | random per process if unset | **required**, ≥ 32 chars |
| `Identity:Jwt:SigningKey` | random per process if unset (tokens reset on restart) | **required**, ≥ 32 chars |
| `Business:TimeZone` | `Asia/Amman` | optional (`Asia/Amman`) |
| `Business:Currency` | `JOD` | optional (`JOD`) |
| `Storage:Local:RootPath` | `App_Data/files` under the API (git-ignored) | a persistent volume path |
| `Storage:UrlSigningKey` | random per process if unset (photo links reset on restart) | **required**, ≥ 32 chars |
| `Notifications:Push:Provider` | `Fake` (logs only) | `None` until the FCM adapter and credentials exist |
| `Notifications:WhatsApp:Provider` / `Notifications:Sms:Provider` | `Fake` / `None` | `None` until a provider adapter exists. `Fake` is refused in Production |

Notification channels, reminders, templates, coupons, ratings and Contact Us are described in
[docs/api/notifications-promotions-ratings.md](docs/api/notifications-promotions-ratings.md).

To keep sessions across local restarts, set a signing key in user secrets:
`dotnet user-secrets set "Identity:Jwt:SigningKey" "<32+ random chars>" --project src/Najm.Api`.
Environment variables use `__` (for example `Identity__Jwt__SigningKey`). Never commit real secrets.

### Database migrations

One EF Core context (`NajmDbContext`) is shared by all modules, and each module maps its tables into its own
PostgreSQL schema (`identity`, `customers`, `catalog`, `coverage`, `bookings`, `payments`, `communications`, `promotions`, `administration`, …). Migrations live in `src/Najm.Api/Persistence/Migrations`.

```bash
cd backend
dotnet tool restore
dotnet ef migrations add <Name> --project src/Najm.Api --output-dir Persistence/Migrations
dotnet ef database update --project src/Najm.Api   # or just run the API in Development
```

## Tests

```bash
cd backend
dotnet test
```

Integration tests start a throwaway PostgreSQL container via Testcontainers, so Docker must be running.

Admin dashboard: `npm run lint && npm run build` in `apps/admin`. Employee and customer apps: `flutter analyze && flutter test`
in `apps/employee_flutter` and `apps/customer_flutter`.

Before a release, go through [docs/ACCEPTANCE_CHECKLIST.md](docs/ACCEPTANCE_CHECKLIST.md).

CI runs on every push/PR that touches each part: `backend.yml`, `admin.yml`, `employee-app.yml` and `customer-app.yml` in `.github/workflows/`.
