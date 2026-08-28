# MVPTemplate

[![CI](https://github.com/lucas-llb/MVPTemplate/actions/workflows/ci.yml/badge.svg)](https://github.com/lucas-llb/MVPTemplate/actions/workflows/ci.yml)
[![CodeQL](https://github.com/lucas-llb/MVPTemplate/actions/workflows/codeql.yml/badge.svg)](https://github.com/lucas-llb/MVPTemplate/actions/workflows/codeql.yml)

A full-stack MVP template with an ASP.NET Core 10 backend, Next.js 16 frontend, PostgreSQL and Redis.

## Prerequisites

| Tool | Minimum Version |
|------|----------------|
| .NET SDK | 10.0.302; `global.json` allows latest patch only |
| Node.js | 22.x; see `.nvmrc` |
| Docker Desktop | Current release with Compose v2 |

## Quickstart

1. **Clone the repository**

   ```bash
   git clone <repo-url> && cd MVPTemplate
   ```

2. **Configure local Compose values (optional)**

   ```bash
   cp .env.example .env
   ```

   `.env` is ignored by Git. Use real credentials only through environment-specific secret
   management; committed defaults are for local development.

3. **Start the complete application**

   ```bash
   docker compose -f docker-compose.yml -f docker-compose.app.yml up -d --build --wait
   ```

   Check startup and health:

   ```bash
   docker compose -f docker-compose.yml -f docker-compose.app.yml ps
   curl http://localhost:5000/health/live
   curl http://localhost:5000/health/ready
   curl http://localhost:5000/api/hello
   ```

   Stop containers without deleting volumes:

   ```bash
   docker compose -f docker-compose.yml -f docker-compose.app.yml down
   ```

4. **Or start only PostgreSQL and Redis for host development**

   ```bash
   docker compose up -d --wait postgres redis
   ```

5. **Apply database migrations**

   For host development, first provide `ConnectionStrings__DefaultConnection` or create the
   gitignored `src/backend/MvpTemplate.Web/appsettings.Development.json` described below.

   ```bash
   cd src/backend
   dotnet ef database update --project MvpTemplate.Infrastructure/MvpTemplate.Infrastructure.csproj --startup-project MvpTemplate.Web/MvpTemplate.Web.csproj
   ```

6. **Start the backend** (from repo root)

   ```bash
   dotnet run --project src/backend/MvpTemplate.Web
   ```

7. **Start the frontend** (new terminal, from repo root)

   ```bash
   cd src/frontend && npm ci && npm run dev
   ```

The complete Compose stack uses service DNS names (`postgres`, `redis`, `backend`) internally. Host
development uses `localhost` and the ports in the table below.

## Accessing the App

| Service | URL |
|---------|-----|
| Frontend | http://localhost:3000 |
| Backend API | http://localhost:5000 |
| Swagger UI | http://localhost:5000/swagger |
| PostgreSQL (host development only) | localhost:5432 |
| Redis (host development only) | localhost:6379 |

The index page at `localhost:3000` displays the message returned by `GET /api/hello`.

### How the frontend reaches the backend

There are two independent paths to the API:

| Caller | Path |
|--------|------|
| Server Components (`app/page.tsx`) | fetches `$BACKEND_URL/api/hello` directly, server-to-server. Compose sets it to `http://backend:8080`; host development defaults to `http://localhost:5000`. |
| Browser / Client Components | fetches the relative `/api/hello`; the runtime route handler proxies it to the backend, so no CORS configuration is required. |

The index page is a Server Component, so it takes the first path — Server Component `fetch` cannot
use relative URLs. The runtime route handler supports client-side calls without exposing the
internal backend URL to the browser.

## Project Structure

```
MVPTemplate/
├── docker-compose.yml          # PostgreSQL 15 + Redis 7 dependencies
├── docker-compose.app.yml      # Backend + frontend application stack
├── .env.example                # Docker environment variable defaults
├── src/
│   ├── backend/
│   │   ├── MvpTemplate.sln
│   │   ├── MvpTemplate.Domain/         # Domain interfaces (IRepository<T>)
│   │   ├── MvpTemplate.Infrastructure/ # EF Core, AppDbContext, Migrations
│   │   ├── MvpTemplate.Web/            # ASP.NET Core 10 API, Serilog, Swagger
│   │   └── MvpTemplate.Web.Tests/      # xUnit tests
│   ├── frontend/
│   │   ├── app/page.tsx                # Server Component, fetches /api/hello
│   │   ├── app/api/hello/route.ts       # Runtime API proxy
│   │   ├── next.config.ts              # Security headers
│   │   └── __tests__/                  # Jest tests
│   └── testing/
│       ├── MvpTemplate.E2E.sln         # Playwright E2E solution
│       └── MvpTemplate.E2E.Tests/      # Playwright + xUnit browser tests
└── docs/
    └── tasks/                          # PRD and task documentation
```

## Running Tests

**Backend**

```bash
dotnet test src/backend/MvpTemplate.sln
```

**Frontend**

```bash
cd src/frontend && npm test
```

**E2E (Playwright .NET)**

Install the Playwright Chromium browser once after restoring/building the E2E project:

```bash
dotnet build src/testing/MvpTemplate.E2E.Tests/MvpTemplate.E2E.Tests.csproj
pwsh src/testing/MvpTemplate.E2E.Tests/bin/Debug/net10.0/playwright.ps1 install chromium
```

For the complete browser suite, including the backend-offline fallback scenario, run the application
under the isolated Compose project used by the tests:

```bash
docker compose --project-name mvptemplate-e2e -f docker-compose.yml -f docker-compose.app.yml up -d --build --wait
E2E_COMPOSE_PROJECT=mvptemplate-e2e E2E_BASE_URL=http://localhost:3000 dotnet test src/testing/MvpTemplate.E2E.sln --settings src/testing/MvpTemplate.E2E.Tests/playwright.runsettings
docker compose --project-name mvptemplate-e2e -f docker-compose.yml -f docker-compose.app.yml down --remove-orphans
```

The E2E base URL defaults to `http://localhost:3000`; override it with `E2E_BASE_URL` when needed.
`E2E_COMPOSE_PROJECT` must match the isolated project that the test is allowed to stop and restore.

## Continuous Integration

Pull requests and pushes to `main` run five required checks in workflow `CI`:

| Required check | Scope |
|----------------|-------|
| `CI / backend` | .NET Release build, tests, TRX and coverage |
| `CI / frontend` | npm lockfile install, lint, typecheck, Jest and build |
| `CI / integration` | PostgreSQL/Redis Compose health and Testcontainers tests |
| `CI / e2e` | Compose application, Chromium and Playwright evidence |
| `CI / security` | NuGet and npm dependency audits |

Configure branch protection for `main` to require these exact check names. CodeQL runs separately as
`CodeQL / codeql-csharp` and `CodeQL / codeql-javascript-typescript` on pull requests, pushes to `main`,
weekly schedule, and manual dispatch. CI publishes `backend-test-results`, `backend-coverage`,
`frontend-coverage`, `e2e-results`, and `compose-logs`; security reports are published as
`security-reports`.

Equivalent local checks:

```bash
dotnet test src/backend/MvpTemplate.sln --configuration Release
npm --prefix src/frontend run lint
npm --prefix src/frontend run typecheck
npm --prefix src/frontend test -- --ci
npm --prefix src/frontend run build
docker compose -f docker-compose.yml -f docker-compose.app.yml config
```

Dependency audits fail on high or critical vulnerabilities. Moderate findings produce warnings and
remain visible in the security report. CI requires no runtime secrets and does not publish images or
deploy environments.

## Environment Variables

**Docker Compose** — copy `.env.example` to `.env` to override local defaults:

```
POSTGRES_DB=mvptemplate
POSTGRES_USER=postgres
POSTGRES_PASSWORD=postgres
REDIS_CONFIGURATION=redis:6379
REDIS_INSTANCE_NAME=MvpTemplate:
REDIS_CONNECT_TIMEOUT_MS=5000
REDIS_SYNC_TIMEOUT_MS=5000
ASPNETCORE_ENVIRONMENT=Production
TELEMETRY_ENABLED=false
BACKEND_URL=http://backend:8080
ALLOY_OTLP_GRPC_PORT=4317
ALLOY_OTLP_HTTP_PORT=4318
PROMETHEUS_PORT=9090
LOKI_PORT=3100
TEMPO_PORT=3200
GRAFANA_PORT=3001
```

In the complete stack, backend uses `postgres:5432` and `redis:6379`; these ports are not published
to the host. The base Compose file publishes `5432` and `6379` for host development. Backend and
frontend publish `5000:8080` and `3000:3000` in the application stack.

**Backend** — `src/backend/MvpTemplate.Web/appsettings.json` contains no connection string or
credentials. Configure the connection externally per environment, without touching that file, by
either creating `appsettings.Development.json` (gitignored):

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=mvptemplate;Username=postgres;Password=postgres"
  }
}
```

or setting an environment variable, which takes precedence:

```
ConnectionStrings__DefaultConnection=Host=...;Port=5432;Database=...;Username=...;Password=...
```

Use an environment variable or external secret provider for shared and production environments.
Compose already supplies `ConnectionStrings__DefaultConnection` from `.env`.

**Frontend** — `BACKEND_URL` (defaults to `http://localhost:5000`) is the server-side base URL used
by Server Components and the runtime `/api/hello` route handler to reach the API. Trailing
slashes are normalized. `APP_NAME`, `APP_DESCRIPTION`, and `APP_LOCALE` configure page metadata and
document language, defaulting to `MvpTemplate`, `MvpTemplate frontend`, and `en`.

Frontend environment values are read by the Next.js server/config at build or server startup;
provide them in the environment used for the relevant command/container. `BACKEND_URL` is never
exposed as a `NEXT_PUBLIC_` browser variable.

## Health, Redis and observability

`GET /health/live` checks only that the process is running and remains successful when dependencies
are unavailable. `GET /health/ready` checks PostgreSQL and Redis when Redis is enabled and required;
an unavailable required dependency returns HTTP 503 without exposing connection details. `GET /metrics`
is enabled when telemetry metrics are enabled.

Redis is enabled and required in the complete application Compose stack. The reference `/api/hello`
flow uses distributed cache with a 30-second TTL. Optional Redis configuration fails open for cache
operations; required Redis still controls readiness.

Start the optional local Grafana profile from the repository root:

```bash
docker compose -f docker-compose.yml -f docker-compose.app.yml -f docker-compose.observability.yml --profile observability up -d --build --wait
curl http://localhost:9090/-/ready
curl http://localhost:3100/ready
curl http://localhost:3200/ready
curl http://localhost:3001/api/health
```

Grafana is available at `http://localhost:3001` with local anonymous Viewer access. Dashboards cover
traffic/errors, latency, dependencies/runtime and correlated logs/traces. The profile is optional
and does not block application traffic when Alloy or another telemetry backend is unavailable. See
[`docs/runbooks/observability.md`](docs/runbooks/observability.md).

## Release

The separate `Release` workflow runs only for tags matching `v*.*.*` and validates full SemVer before
building. For example:

```bash
git tag v1.2.3
git push origin v1.2.3
```

It builds `src/backend/Dockerfile` with context `src/backend` and `src/frontend/Dockerfile` with
context `src/frontend`, then publishes both images to GHCR:

```text
ghcr.io/<owner>/<repository>/backend:1.2.3
ghcr.io/<owner>/<repository>/backend:1.2.3-<commit-sha>
ghcr.io/<owner>/<repository>/frontend:1.2.3
ghcr.io/<owner>/<repository>/frontend:1.2.3-<commit-sha>
```

The workflow uses only `contents: read` and `packages: write`, logs into GHCR only inside the release
job, and performs no deployment or migration. Do not use `latest` as a release identifier. A failed
push can leave an earlier image tag published; inspect the workflow run and registry before retrying.

## Troubleshooting

| Symptom | Check |
|---------|-------|
| Backend does not start | `docker compose -f docker-compose.yml -f docker-compose.app.yml logs backend postgres redis` |
| Readiness is 503 | Call `/health/ready`; inspect PostgreSQL/Redis health and configuration |
| Frontend shows backend unavailable | Confirm `BACKEND_URL`, backend health and frontend logs |
| Port already in use | Change the relevant observability port in `.env`, or use a Compose override for application ports before startup |
| Swagger is missing | Set `ASPNETCORE_ENVIRONMENT=Development` and recreate the backend |
| Grafana has no data | Confirm the observability profile and Alloy, Prometheus, Loki and Tempo health |
| Host migration fails | Start PostgreSQL, check `ConnectionStrings__DefaultConnection`, then rerun `dotnet ef database update` |

Collect logs without exposing secrets:

```bash
docker compose -f docker-compose.yml -f docker-compose.app.yml logs --no-color backend frontend
```

Migrations are explicit. The repository does not run database migrations during container startup or
release; production migrations require a separately reviewed operational step using the target
environment's secret provider.

See [`docs/architecture.md`](docs/architecture.md) for system boundaries, [`CONTRIBUTING.md`](CONTRIBUTING.md)
for the development workflow and [`SECURITY.md`](SECURITY.md) for responsible vulnerability reporting.
