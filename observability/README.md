# Local observability

Optional local Grafana stack for the containerized application. It uses Alloy for OTLP
traces and Docker stdout logs, Prometheus for backend metrics, Loki for logs, Tempo for
traces, and Grafana for dashboards.

## Start

From the repository root:

```bash
docker compose -f docker-compose.yml -f docker-compose.app.yml -f docker-compose.observability.yml --profile observability up -d --build
```

URLs:

| Service | URL |
| --- | --- |
| Grafana | http://localhost:3001 |
| Prometheus | http://localhost:9090 |
| Loki | http://localhost:3100/ready |
| Tempo | http://localhost:3200/ready |
| Backend | http://localhost:5000 |

Defaults are the documented host ports above. Override `GRAFANA_PORT`, `PROMETHEUS_PORT`,
`LOKI_PORT`, `TEMPO_PORT`, `ALLOY_OTLP_GRPC_PORT`, or `ALLOY_OTLP_HTTP_PORT` if another
local stack already owns a port.

## Container log collection contract

Alloy discovers Docker containers through `/var/run/docker.sock` and collects only containers
with the explicit label `com.mvptemplate.observability=true`. The base, application, and
observability Compose files apply this label to PostgreSQL, Redis, backend, frontend, Alloy,
Prometheus, Loki, Tempo, and Grafana. This label-based rule is portable across Compose project
names; no fixed project name or service allow-list is required.

Any additional service whose stdout should be collected must set the same label and run where
Alloy can access the Docker socket. Keep `trace_id` and `span_id` as parsed structured metadata,
not Loki stream labels. Runtime images are pinned by tag plus immutable digest; update both
together after verifying the replacement manifest.

Grafana starts with local anonymous Viewer access. No cloud account, password, token, or
remote endpoint is required. The `MVPTemplate Overview`, `MVPTemplate Dependencies & Runtime`,
and `MVPTemplate Logs & Traces` dashboards and Prometheus/Loki/Tempo data sources are
provisioned from versioned files.

## Smoke test

```bash
curl http://localhost:5000/api/hello
curl http://localhost:9090/api/v1/targets
curl http://localhost:3100/ready
curl http://localhost:3200/ready
```

After a request, use Grafana Explore or the logs dashboard. Backend request logs retain the
JSON line and expose `trace_id`/`span_id` as structured metadata; they are intentionally not
Loki stream labels. This avoids a stream per request while keeping trace correlation queryable.
The dependencies dashboard exposes `mvp_health_status{check,status}` for `readiness`,
`postgresql`, and `redis`; status series are `healthy`, `degraded`, and `unhealthy`, with the
current status represented by value `1`. Dashboard matchers also include `failed` so that a
backend/exporter emitting that explicit failure state remains visible; the current backend
normalizes failed checks to `unhealthy`.

## Stop and reset

```bash
docker compose -f docker-compose.yml -f docker-compose.app.yml -f docker-compose.observability.yml --profile observability down
```

The named observability volumes are retained by `down`. Remove them only when intentionally
resetting local data:

```bash
docker compose -f docker-compose.yml -f docker-compose.app.yml -f docker-compose.observability.yml --profile observability down -v
```

Local retention is limited to 7 days for Prometheus and Loki, and 24 hours for Tempo trace
blocks. These limits are for development, not production durability; filesystem storage is
single-node and disk-full conditions still require operator cleanup.

## Failure behavior and troubleshooting

- The base and application Compose commands do not activate the `observability` profile.
  Grafana, storage, and collector containers are therefore optional.
- The backend does not depend on Alloy readiness. If Alloy is stopped, `/api/hello` and
  `/health/live` continue to serve; telemetry export retries/fails asynchronously.
- The collector reads container logs through `/var/run/docker.sock`, so containerized log
  collection requires Docker Desktop/Linux Docker socket access.
- Check startup errors with `docker compose ... logs alloy prometheus loki tempo grafana`.
- If a data source is unavailable, check service DNS names (`alloy`, `prometheus`, `loki`,
  and `tempo`) rather than `localhost`; `localhost` means the current container.
