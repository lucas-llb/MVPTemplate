# MvpTemplate E2E tests

This project contains the browser-level end-to-end tests for the frontend and
backend integration. It uses Playwright for .NET with xUnit and runs against
the full application Compose stack.

## First-time setup

From the repository root:

```powershell
dotnet build src/testing/MvpTemplate.E2E.Tests/MvpTemplate.E2E.Tests.csproj
pwsh src/testing/MvpTemplate.E2E.Tests/bin/Debug/net10.0/playwright.ps1 install chromium
```

## Run the E2E suite

Start the isolated Compose project and wait for health checks:

```powershell
$Env:E2E_COMPOSE_PROJECT = "mvptemplate-e2e"
docker compose -p mvptemplate-e2e -f docker-compose.yml -f docker-compose.app.yml up -d --wait
```

`E2E_COMPOSE_PROJECT` defaults to `mvptemplate-e2e`; CI sets it to
`mvptemplate-ci-e2e`. The name must identify an isolated `mvptemplate-*-e2e`
project. The offline browser scenario uses this project, stops only its
`backend` service, and restores that service with `up -d --no-deps --wait
backend` in `finally`. Never point it at a shared Compose project and never use
`down -v`.

Then, from the repository root, run:

```powershell
dotnet test src/testing/MvpTemplate.E2E.sln --settings src/testing/MvpTemplate.E2E.Tests/playwright.runsettings
```

On failure, VSTest writes TRX results under `TestResults/`; Playwright writes
screenshots, traces, and videos under `TestResults/playwright/` (or the path
specified by `PLAYWRIGHT_ARTIFACTS_DIR`). Keep the isolated project available
for container logs, then clean only its resources:

```powershell
docker compose -p mvptemplate-e2e -f docker-compose.yml -f docker-compose.app.yml logs > TestResults/e2e-containers.log
docker compose -p mvptemplate-e2e -f docker-compose.yml -f docker-compose.app.yml down
```

The frontend URL defaults to `http://localhost:3000`. To test another URL,
set `E2E_BASE_URL` before running the tests:

```powershell
$Env:E2E_BASE_URL = "http://localhost:3100"
dotnet test src/testing/MvpTemplate.E2E.sln --settings src/testing/MvpTemplate.E2E.Tests/playwright.runsettings
```

The default Compose E2E project exposes the frontend at `http://localhost:3000`
and resolves the backend internally as `http://backend:8080`; standalone runs
can use `BACKEND_URL=http://localhost:5000`. The
`HomePage_ShowsUnavailableWhenComposeBackendIsStopped` scenario exercises the
safe backend-offline state against the isolated Compose project and verifies the
visible `Backend unavailable` fallback before restoring the backend. Frontend
unit tests also cover this state without Docker. Set `E2E_COMPOSE_PROJECT` and
`E2E_COMPOSE_OVERRIDE_FILE` only to an isolated project/override inside this
repository when custom ports are required.
