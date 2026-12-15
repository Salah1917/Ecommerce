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
| Notification | internal only (`5009` in dev override) | SMTP email, preferences, delivery log |

## Quickstart — running locally without Docker Compose orchestration

Infrastructure (SQL Server, Redis, RabbitMQ, Elasticsearch, MinIO) still runs
in containers; the services themselves run on the host via `dotnet run`.
Connection strings in `appsettings.json` use Compose hostnames, so override
them with `Section__Key` environment variables pointing at `localhost`.

```bash
# 0. Prerequisites: .NET 10 SDK, Docker (for infra only)
dotnet --version            # 10.x

# 1. Start infrastructure only
docker run -d --name sqlserver -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD='Your_password123' \
  -p 1434:1433 mcr.microsoft.com/mssql/server:2022-latest
docker run -d --name redis   -p 6379:6379 redis:7
docker run -d --name rabbitmq -p 5672:5672 -p 15672:15672 rabbitmq:3-management
docker run -d --name elasticsearch -p 9200:9200 \
  -e discovery.type=single-node -e xpack.security.enabled=false \
  docker.elastic.co/elasticsearch/elasticsearch:8.x
docker run -d --name minio -p 9000:9000 -p 9001:9001 \
  -e MINIO_ROOT_USER=minioadmin -e MINIO_ROOT_PASSWORD=minioadmin \
  minio/minio server /data --console-address ":9001"

# 2. Create the per-service databases, apply EF migrations, seed demos
sqlcmd -S localhost,1434 -U sa -P 'Your_password123' -i scripts/init-databases.sql
bash scripts/migrate-databases.sh
sqlcmd -S localhost,1434 -U sa -P 'Your_password123' -d AuthDb -i scripts/seed.sql

# 3. Run a service (example: Auth on host port 5001)
cd src/Services/AuthService/src
ConnectionStrings__DefaultConnection="Server=localhost,1434;Database=AuthDb;User Id=sa;Password=Your_password123;TrustServerCertificate=True;Encrypt=False" \
Redis__Url="localhost:6379" RabbitMq__Host=localhost \
ASPNETCORE_URLS="http://localhost:5001" dotnet run

# 4. Run the remaining services the same way, then the gateway on :3000
cd src/ApiGateway
ASPNETCORE_URLS="http://localhost:3000" dotnet run
curl http://localhost:3000/health
```

Without overriding, `dotnet run` uses the development secrets in each
`appsettings.json`. Seed the catalog (via the gateway admin API, so search
indexing is fed by events) with `bash scripts/seed.sh` once the gateway and
services are up.

> Full-stack container runs are owned by the DevOps hand-off in
> [docs/architecture.md](docs/architecture.md#devops-hand-off-guide) — this
> branch intentionally does not change any Compose/CI/monitoring files.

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
