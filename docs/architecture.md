# Architecture

MVPTemplate is a provider-neutral full-stack application foundation. Docker
Compose is the local execution path; GitHub Actions validates pull requests and
publishes versioned images without deploying them.

## Components

| Component | Responsibility | Boundary |
| --- | --- | --- |
| `MvpTemplate.Domain` | Domain contracts and abstractions | No infrastructure dependency |
| `MvpTemplate.Infrastructure` | EF Core, PostgreSQL, Redis cache and dependency health | Implements domain-facing infrastructure |
| `MvpTemplate.Web` | HTTP pipeline, controllers, errors, security, health, logs, metrics and traces | Composes Domain and Infrastructure |
| Next.js frontend | Server-rendered page, browser API proxy and accessible states | Uses `BACKEND_URL`; no backend secret in browser |
| PostgreSQL | Relational persistence | Required for readiness |
| Redis | Distributed cache and optional performance dependency | Required or optional by configuration |
| Observability profile | Alloy, Prometheus, Loki, Tempo and Grafana | Optional; never required for application traffic |

## Request flow

```text
Browser or server component
        |
        v
Next.js page or runtime /api/hello route handler
        |
        v
ASP.NET Core middleware
        |
        +--> correlation and security headers
        +--> Serilog request logging and OpenTelemetry Activity
        +--> rate limiting and CORS
        |
        v
Controller and application services
        |
        +--> PostgreSQL through Infrastructure
        +--> Redis through ICacheService
        |
        v
HTTP response with safe ProblemDetails on unexpected errors
```

The backend exposes `/health/live` for process liveness, `/health/ready` for
PostgreSQL and required Redis readiness, `/metrics` for Prometheus, and `/api/*`
for application endpoints. Swagger is available in Development. Health payloads
contain aggregate component status and do not contain connection strings or
exception details.

## Configuration and secrets

Configuration is supplied by `appsettings.json`, environment-specific settings
and environment variables. `ConnectionStrings__DefaultConnection` is the
production override. Redis and telemetry can be enabled or disabled without
changing application code. Secret providers belong to the environment; no token,
password or remote observability credential belongs in the repository.

## Reliability boundaries

Liveness does not query dependencies. Readiness fails when PostgreSQL or a Redis
dependency marked `Required` is unavailable. Optional Redis cache failures are
logged and the request continues without cache. Telemetry exporters run
asynchronously and cannot block the main HTTP path. Unexpected errors return safe
ProblemDetails with a trace identifier; implementation details remain in logs.

## Delivery boundary

The release workflow accepts only valid `vMAJOR.MINOR.PATCH` SemVer tags,
including valid prerelease or build metadata, and builds the existing backend and
frontend Dockerfiles from their own contexts. It publishes version and
version-SHA tags to GHCR with minimal package permissions. It does not run cloud
deployment, production migrations or provider-specific infrastructure.
