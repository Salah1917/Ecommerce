# Monitoring Stack (dev Compose)

Single source of truth for local observability. Started as an overlay on top of
the base stack so everything shares the same default Compose network:

```bash
cp .env.example .env
docker compose -f docker-compose.yml -f docker-compose.monitoring.yml up -d --build
# or: make up-monitoring
```

| Component | URL | Notes |
|---|---|---|
| Prometheus | http://localhost:9090 | Scrapes all 10 services at `:8080/metrics`, Loki, RabbitMQ (`:15692`), Redis/Elasticsearch exporters |
| Alertmanager | http://localhost:9093 | Routes alert emails to MailHog (`mailhog:1025`) |
| Grafana | http://localhost:3001 | `admin` / `admin` by default (`GRAFANA_ADMIN_USER` / `GRAFANA_ADMIN_PASSWORD`) |
| Jaeger | http://localhost:16686 | OTLP gRPC `:4317`, HTTP `:4318`; application OTel wiring lands in P4 |
| Loki | http://localhost:3100 | Log store queried by Grafana |
| MailHog | http://localhost:8025 | Captures notification emails and Alertmanager alerts |
| RabbitMQ UI | http://localhost:15672 | `guest` / `guest` in dev |

## Layout

```
monitoring/
├── prometheus/
│   ├── prometheus.yml       # scrape jobs (services + exporters) + Alertmanager wiring
│   ├── alert-rules.yml      # rules using actual prometheus-net / exporter metric names
│   └── alertmanager.yml     # dev routing -> MailHog
├── loki/
│   ├── loki.yml             # single-binary Loki 2.9, filesystem TSDB/v13
│   └── promtail.yml         # Docker socket service discovery + docker log parser
├── grafana/
│   ├── datasources/datasource.yml   # Prometheus (uid prometheus), Loki (uid loki), Jaeger (uid jaeger)
│   ├── provisioning/dashboards/dashboards.yaml
│   └── dashboards/ecommerce-services.json
└── rabbitmq/
    ├── enabled_plugins      # [rabbitmq_management,rabbitmq_prometheus].
    └── rabbitmq.conf        # dev-only: allow guest from containers
```

## Notes / limitations

- **Metric names** are prometheus-net defaults: `http_requests_received_total{code,method}`,
  `http_request_duration_seconds_bucket`, `process_working_set_bytes`,
  `process_cpu_seconds_total`, plus gateway `gateway_rate_limit_rejected_total{tier}`.
  RabbitMQ metrics come from `rabbitmq_prometheus` (`rabbitmq_queue_messages_ready{queue}`);
  Redis from `redis_exporter`; Elasticsearch from `elasticsearch_exporter`.
- **Kubernetes alerts** (`PodRestarts`, container memory) are intentionally commented
  out until kube-state-metrics and cAdvisor/node-exporter are scraped.
- **Promtail on Docker Desktop** (Windows/macOS): the Docker engine runs in a VM, so the
  `/var/lib/docker/containers` bind mount can be empty. Run on Linux or add a file-based
  scrape target for host runs; the Loki config itself is platform-independent.
- **Secrets**: Alertmanager dev config has no real tokens; production wiring must inject
  credentials from a secret store. Grafana admin password should be overridden via `.env`.
- **Production placement**: do not run this whole stack on the same small VPS as the
  application in production; use managed Prometheus/Grafana or
  `kube-prometheus-stack` in-cluster (see `DEVOPS/PLAN.md`).
