# MvpTemplate E2E tests

This project contains the browser-level end-to-end tests for the frontend and
backend integration. It uses Playwright for .NET with xUnit and runs against
the locally running application.

## First-time setup

From the repository root:

```powershell
dotnet build src/testing/MvpTemplate.E2E.Tests/MvpTemplate.E2E.Tests.csproj
pwsh src/testing/MvpTemplate.E2E.Tests/bin/Debug/net10.0/playwright.ps1 install chromium
```

## Run the E2E suite

Start the backend and frontend in separate terminals first:

```powershell
dotnet run --project src/backend/MvpTemplate.Web
cd src/frontend
npm run dev
```

Then, from the repository root, run:

```powershell
dotnet test src/testing/MvpTemplate.E2E.sln --settings src/testing/MvpTemplate.E2E.Tests/playwright.runsettings
```

The frontend URL defaults to `http://localhost:3000`. To test another URL,
set `E2E_BASE_URL` before running the tests:

```powershell
$Env:E2E_BASE_URL = "http://localhost:3100"
dotnet test src/testing/MvpTemplate.E2E.sln --settings src/testing/MvpTemplate.E2E.Tests/playwright.runsettings
```

The test expects the backend to be available at `http://localhost:5000`, which
is the default configured by the frontend and backend projects.
