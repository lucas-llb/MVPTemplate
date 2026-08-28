# Observability runbook

This runbook covers the optional local stack and the signals emitted by the
application. It uses Grafana Alloy for OTLP traces and Docker stdout logs,
Prometheus for metrics, Loki for logs, Tempo for traces and Grafana for views.

## Start and stop

From the repository root:

```bash
docker compose -f docker-compose.yml -f docker-compose.app.yml -f docker-compose.observability.yml --profile observability up -d --build --wait
```

Endpoints:

| Signal or service | URL |
| --- | --- |
| Backend liveness | `http://localhost:5000/health/live` |
| Backend readiness | `http://localhost:5000/health/ready` |
| Backend metrics | `http://localhost:5000/metrics` |
| Prometheus | `http://localhost:9090` |
| Loki readiness | `http://localhost:3100/ready` |
| Tempo readiness | `http://localhost:3200/ready` |
| Grafana | `http://localhost:3001` |

Smoke test the stack:

```bash
curl -i http://localhost:5000/health/live
curl -i http://localhost:5000/health/ready
curl http://localhost:5000/api/hello
curl http://localhost:9090/api/v1/targets
curl http://localhost:3100/ready
curl http://localhost:3200/ready
curl http://localhost:3001/api/health
```

Stop containers and retain named volumes:

```bash
docker compose -f docker-compose.yml -f docker-compose.app.yml -f docker-compose.observability.yml --profile observability down
```

Reset local signal data only when intentionally needed:

```bash
docker compose -f docker-compose.yml -f docker-compose.app.yml -f docker-compose.observability.yml --profile observability down -v
```

## Investigate one request

The correlation middleware returns `X-Trace-Id` and adds `trace_id` and `span_id`
to structured request logs when an Activity exists. Capture the identifier:

```bash
curl -i http://localhost:5000/api/hello
```

Use Grafana's `MVPTemplate Logs & Traces` dashboard or Explore. Query Loki with
the trace identifier in structured metadata, then open the related Tempo trace.
Prometheus contains request volume, duration, status, runtime and dependency
health metrics. Avoid adding request identifiers as high-cardinality metric or
Loki stream labels.

## Collection and dashboard contract

Alloy collects Docker stdout only from containers labeled
`com.mvptemplate.observability=true`. Compose applies this label to every service in the
application and local observability stacks. Custom services must add the same explicit label
and run with Alloy's read-only Docker socket available; Compose project names are not part of
the selection rule.

The `MVPTemplate Dependencies & Runtime` dashboard uses the stable metric
`mvp_health_status` with `check` and `status` labels. Panels cover `readiness`, `postgresql`,
and `redis` and intentionally retain `healthy`, `degraded`, and `unhealthy` series
so dependency failures remain visible instead of disappearing behind a healthy-only query.
Queries also accept `failed` for exporters that emit that explicit state; the current backend
normalizes failed checks to `unhealthy`.

### Health metric contract

The backend exposes one stable gauge for health dashboards:

| Metric | Type | Labels | Values |
| --- | --- | --- | --- |
| `mvp_health_status` | gauge | `check`, `status` | `1` for current status, `0` for other statuses |

`check` is `postgresql`, `redis` (when required Redis health is enabled), or
`readiness`. `status` is one of `healthy`, `degraded`, or `unhealthy`. The
dependency and aggregate readiness values are updated whenever `/health/ready`
is evaluated. Labels contain only fixed check/status names; they never contain
connection strings, exception text, request IDs, or user data.

## Health interpretation

`/health/live` returns success for a running process and intentionally does not
query PostgreSQL or Redis. `/health/ready` returns 200 only when required
dependencies are healthy; PostgreSQL failure or required Redis failure returns
503. A Redis-disabled or optional Redis configuration can remain ready while
cache operations fail open. Health responses do not reveal connection strings or
exception text.

## Common failures

| Failure | Diagnosis and action |
| --- | --- |
| `/health/ready` returns 503 | Run `docker compose -f docker-compose.yml -f docker-compose.app.yml logs backend postgres redis`; verify service health and connection variables |
| Metrics target is down | Check `curl http://localhost:5000/metrics`, backend logs and `curl http://localhost:9090/api/v1/targets` |
| No traces | Check `docker compose -f docker-compose.yml -f docker-compose.app.yml -f docker-compose.observability.yml --profile observability logs alloy tempo backend`; confirm the observability profile and OTLP endpoints |
| No logs in Loki | Confirm Docker socket access and run `docker compose -f docker-compose.yml -f docker-compose.app.yml -f docker-compose.observability.yml --profile observability logs alloy loki`; the collector needs `/var/run/docker.sock` |
| Grafana data source is unavailable | From Grafana's container, service names are `prometheus`, `loki` and `tempo`; `localhost` points to Grafana itself |
| Ports conflict | Set `ALLOY_OTLP_GRPC_PORT`, `ALLOY_OTLP_HTTP_PORT`, `PROMETHEUS_PORT`, `LOKI_PORT`, `TEMPO_PORT` or `GRAFANA_PORT` in `.env` |
| Collector is unavailable | Application traffic remains available; inspect exporter warnings and restore Alloy separately |

For a compact failure snapshot:

```bash
docker compose -f docker-compose.yml -f docker-compose.app.yml -f docker-compose.observability.yml --profile observability ps
docker compose -f docker-compose.yml -f docker-compose.app.yml -f docker-compose.observability.yml --profile observability logs --no-color alloy prometheus loki tempo grafana
```

Local retention is intentionally limited: Prometheus and Loki use seven days,
Tempo uses 24 hours, and all storage is single-node filesystem storage. This
profile is for development diagnosis, not production durability or an SLA.
