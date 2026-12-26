# E-Commerce Platform — Backend

A unified **.NET 10 LTS** microservices e-commerce backend: nine ASP.NET Core
services behind a **YARP API gateway**, communicating synchronously over HTTP
(internal API key) and asynchronously over **MassTransit + RabbitMQ** with an
EF Core transactional outbox. All services expose identical observability
endpoints (`/health`, `/ready`, `/metrics`) and speak `snake_case` JSON with
RFC 7807 `ProblemDetails` errors.

> The previous Node.js services live, frozen, under `legacy/node-services/`.
> They are reference only — nothing in the solution builds or runs them.

## Solution layout

| Path | Contents |
|---|---|
| `src/ApiGateway/` | YARP reverse proxy: JWT policies, header-trust boundary, Redis rate limiting, CORS, downstream-health aggregation (`/health`, `/ready`, `/metrics`) |
| `src/Services/*Service/` | The nine services: Auth, User, Product, Cart, Order, Payment, Notification, Search, Media |
| `src/BuildingBlocks/Ecommerce.Contracts/` | Shared integration events, stock commands, enums |
| `src/BuildingBlocks/Ecommerce.ServiceDefaults/` | Shared JWT/internal-key auth, MassTransit/outbox setup, health checks, metrics |
| `tests/` | One xUnit test project per service plus `ApiGateway.Tests` |
| `scripts/` | `init-databases.sql`, `migrate-databases.sh`, `seed.sql`, `seed.sh` |
| `docker-compose*.yml` | Local full stack (base), monitoring overlay, and production overlay |
| `monitoring/` | Prometheus, Alertmanager, Grafana, Loki/Promtail, Jaeger configs |
| `infra/`, `k8s/`, `gitops/` | Terraform/Ansible, Helm charts, ArgoCD manifests (work in progress) |
| `DEVOPS/PLAN.md` | DevOps roadmap, status, and known fixes |
| `docs/` | Requirements, architecture, API reference, database schemas, UML diagrams |
| `legacy/node-services/` | Retired Node.js implementations (reference only) |

## Services and ports

Every container listens on **8080 internally**. The gateway is published on
host port **3000**; services keep their established host ports for direct
debugging. Data stores: SQL Server (host `1434`), Redis `6379`,
RabbitMQ `5672`/`15672`, Elasticsearch `9200`, MinIO `9000`/`9001`,
MailHog `1025`/`8025`.

| Service | Host → container | Owns |
|---|---|---|
| API Gateway | `3000 → 8080` | Routing, JWT validation, rate limiting, tenant header trust |
| Auth | `5001 → 8080` | Registration, OTP, login lockout, refresh-token rotation |
| User | `5002 → 8080` | Profiles, addresses, admin user status |
| Product | `5003 → 8080` | Categories, products, variants, stock reservations |
| Order | `5004 → 8080` | Checkout saga, idempotency, order state machine |
| Payment | `5005 → 8080` | Stripe PaymentIntents, signed webhooks, refunds |
| Cart | `5006 → 8080` | Redis-backed carts (no SQL database) |
| Search | `5007 → 8080` | Elasticsearch product index (no SQL database) |
| Media | `5008 → 8080` | MinIO uploads, image renditions, signed URLs (no SQL database) |
| Notification | internal only (no published host port) | SMTP email, preferences, delivery log |

## Quickstart — full stack with Docker Compose

Prerequisites: Docker with Compose v2 (Docker Desktop, or Docker Engine + Compose
plugin). The stack builds all 10 service images locally and starts the backing
stores (SQL Server, Redis, RabbitMQ, Elasticsearch, MinIO, MailHog).

```bash
cp .env.example .env
docker compose up -d --build                             # services + infra; db-init creates the six databases
docker compose --profile tools run --rm migrate          # EF Core migrations (6 SQL-backed services)
docker compose --profile tools run --rm seed-db          # demo identities (admin@example.com, customer@example.com)
bash scripts/seed.sh                                     # demo catalog via the gateway admin API
curl http://localhost:3000/health
```

The same flow is wrapped in `make up`, `make migrate`, `make seed-db`, and
`make seed` (GNU make or Git Bash on Windows). Services do not auto-migrate;
`db-init` runs `scripts/init-databases.sql` before the services start. The
seeded catalog is created through the admin API so `ProductCreated` events feed
the Search Service index.

### Monitoring and tooling URLs

Start the monitoring overlay with
`docker compose -f docker-compose.yml -f docker-compose.monitoring.yml up -d`
(or `make up-monitoring`). See [monitoring/README.md](monitoring/README.md).

| Tool | URL | Default credentials / notes |
|---|---|---|
| API Gateway | http://localhost:3000 | Only public edge; `/health`, `/ready`, `/metrics` |
| Prometheus | http://localhost:9090 | Scrapes all services on `:8080` + exporters |
| Alertmanager | http://localhost:9093 | Routes dev alerts to MailHog |
| Grafana | http://localhost:3001 | `admin` / `admin` (`GRAFANA_ADMIN_USER` / `GRAFANA_ADMIN_PASSWORD`) |
| Jaeger UI | http://localhost:16686 | OTLP `4317`/`4318`; app OTel wiring is a P4 item |
| Loki | http://localhost:3100 | Query logs collected by Promtail |
| RabbitMQ UI | http://localhost:15672 | `guest` / `guest` in dev (AMQP `5672`) |
| MinIO Console | http://localhost:9001 | `minioadmin` / `minioadmin` (API `9000`) |
| MailHog UI | http://localhost:8025 | Captures notification + alert emails (SMTP `1025`) |
| Elasticsearch | http://localhost:9200 | Single-node, security disabled for dev |

Production overlay: `docker-compose.prod.yml` pulls
`ghcr.io/<owner>/ecommerce/<service>:<tag>` images, publishes only the gateway
on port `80`, and fails fast when required secrets are missing. Usage:
`docker compose -f docker-compose.yml -f docker-compose.prod.yml up -d` after
setting real values in `.env` (see `.env.example`).

## Quickstart — run services on host

The services can also run on the host via `dotnet run` while infrastructure
runs in Compose. `appsettings.json` uses Compose hostnames, so override them
with `Section__Key` environment variables pointing at `localhost`.

```bash
# 0. Prerequisites: .NET 10 SDK + Docker
dotnet --version            # 10.x
cp .env.example .env

# 1. Start infrastructure only, create databases, apply migrations, seed identities
docker compose up -d sqlserver redis rabbitmq elasticsearch minio mailhog
docker compose run --rm db-init
bash scripts/migrate-databases.sh
docker compose --profile tools run --rm seed-db

# 2. Run a service (example: Auth on host port 5001)
cd src/Services/AuthService/src
ConnectionStrings__DefaultConnection="Server=localhost,1434;Database=AuthDb;User Id=sa;Password=Your_password123;TrustServerCertificate=True;Encrypt=False" \
Redis__Url="localhost:6379" RabbitMq__Host=localhost \
ASPNETCORE_URLS="http://localhost:5001" dotnet run

# 3. Run the remaining services the same way, then the gateway on :3000
cd src/ApiGateway
ASPNETCORE_URLS="http://localhost:3000" dotnet run
curl http://localhost:3000/health
```

Without overriding, `dotnet run` uses the development secrets in each
`appsettings.json`. Once the gateway and services are up, seed the catalog with
`bash scripts/seed.sh`.

> Infrastructure, CI, Helm, Terraform, and GitOps work — including known issues
> and the hand-off contract — is tracked in [DEVOPS/PLAN.md](DEVOPS/PLAN.md) and
> [docs/architecture.md](docs/architecture.md#devops-hand-off-guide).

## Build and test

```bash
dotnet build Ecommerce.sln -c Release
dotnet test  Ecommerce.sln
```

## Documentation

- [Requirements](docs/requirements.md) — FR-1…FR-10 + non-functional requirements
- [Architecture](docs/architecture.md) — boundaries, sync/async topology, DevOps hand-off
- [API reference](docs/api-reference.md) — every public/internal endpoint, auth, tiers, status codes
- [Database schemas](docs/database-schemas.md) — per-service tables, Redis keys, ES index, MinIO buckets
- [Diagrams](docs/diagrams/) — use-case, activity, class, object, sequence, ER/state, C4/topology

Demo accounts (from `scripts/seed.sql`): `admin@example.com` / `Admin123!`,
`customer@example.com` / `Customer123!`.
