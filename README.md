# MVPTemplate

A full-stack MVP template with an ASP.NET Core 10 backend, Next.js 16 frontend, and PostgreSQL database running in Docker.

## Prerequisites

| Tool | Minimum Version |
|------|----------------|
| .NET SDK | 10.0 |
| Node.js | 20.9 (required by Next.js 16) |
| Docker Desktop | any recent |

## Getting Started

1. **Clone the repository**

   ```bash
   git clone <repo-url> && cd MVPTemplate
   ```

2. **Start the database**

   ```bash
   docker-compose up -d
   ```

3. **Apply database migrations**

   ```bash
   cd src/backend
   dotnet ef database update --project MvpTemplate.Infrastructure/MvpTemplate.Infrastructure.csproj --startup-project MvpTemplate.Web/MvpTemplate.Web.csproj
   ```

4. **Start the backend** (from repo root)

   ```bash
   dotnet run --project src/backend/MvpTemplate.Web
   ```

5. **Start the frontend** (new terminal, from repo root)

   ```bash
   cd src/frontend && npm install && npm run dev
   ```

No extra configuration is needed: `appsettings.json` ships with a connection string matching the
docker-compose defaults, so steps 2–5 work on a fresh clone.

## Accessing the App

| Service | URL |
|---------|-----|
| Frontend | http://localhost:3000 |
| Backend API | http://localhost:5000 |
| Swagger UI | http://localhost:5000/swagger |

The index page at `localhost:3000` displays the message returned by `GET /api/hello`.

### How the frontend reaches the backend

There are two independent paths to the API, and the template wires up both:

| Caller | Path |
|--------|------|
| Server Components (`app/page.tsx`) | fetches `$BACKEND_URL/api/hello` directly, server-to-server. `BACKEND_URL` defaults to `http://localhost:5000`. |
| Browser / Client Components | fetches the relative `/api/hello`; the `rewrites()` rule in `next.config.ts` proxies `/api/*` to the backend, so no CORS configuration is required. |

The index page is a Server Component, so it takes the first path — Server Component `fetch` cannot
use relative URLs. The rewrite is there for the client-side calls you add later.

## Project Structure

```
MVPTemplate/
├── docker-compose.yml          # PostgreSQL 15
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
│   │   ├── next.config.ts              # API rewrite rules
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

With the backend and frontend running, execute the browser tests:

```bash
dotnet test src/testing/MvpTemplate.E2E.sln --settings src/testing/MvpTemplate.E2E.Tests/playwright.runsettings
```

The E2E base URL defaults to `http://localhost:3000`; override it with `E2E_BASE_URL` when needed.

## Environment Variables

**Docker Compose** — copy `.env.example` to `.env` to override defaults:

```
POSTGRES_DB=mvptemplate
POSTGRES_USER=postgres
POSTGRES_PASSWORD=postgres
```

**Backend** — the default connection string lives in `src/backend/MvpTemplate.Web/appsettings.json`
and matches the docker-compose defaults. Override it per environment without touching that file by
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

Use one of these for any real deployment — the committed default carries throwaway local credentials
and is not meant to reach production.

**Frontend** — `BACKEND_URL` (defaults to `http://localhost:5000`) is the base URL used by Server
Components to reach the API.
