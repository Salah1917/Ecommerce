# E-Commerce Platform

Microservices-based e-commerce backend built with **ASP.NET Core** and **Node.js**, containerized with **Docker Compose**, monitored with **Prometheus + Grafana**, and deployed via **GitHub Actions CI/CD**.

## Architecture

| Component | Stack | Database | Description |
|-----------|-------|----------|-------------|
| **API Gateway** | Node.js (Express) | Redis | Routing, JWT validation, rate limiting |
| **Auth Service** | ASP.NET Core 8 | SQL Server | Register, login, OTP, password reset |
| **User Service** | ASP.NET Core 8 | SQL Server | Profiles, addresses, admin user mgmt |
| **Product Service** | ASP.NET Core 8 | SQL Server + Redis | Catalog, categories, inventory |
| **Cart Service** | Node.js (Express) | Redis | In-memory cart with TTL |
| **Order Service** | ASP.NET Core 8 | SQL Server | Order lifecycle, state machine |
| **Payment Service** | ASP.NET Core 8 | SQL Server | Stripe integration, webhooks, refunds |
| **Notification Service** | Node.js (Express) | RabbitMQ | Event-driven email/SMS |
| **Search Service** | Node.js (Express) | Elasticsearch | Full-text product search |
| **Media Service** | Node.js (Express) | MinIO/S3 | Image upload, processing, signed URLs |

### Infrastructure

| Service | Purpose |
|---------|---------|
| **SQL Server** | Primary database for ASP.NET services |
| **Redis** | Caching, cart storage, rate limiting |
| **RabbitMQ** | Event bus for async communication |
| **Elasticsearch** | Product search indexing |
| **MinIO** | S3-compatible file storage |
| **Prometheus** | Metrics collection from all services |
| **Grafana** | Dashboards and alerting |

## Prerequisites

- [Docker](https://docs.docker.com/get-docker/) + [Docker Compose](https://docs.docker.com/compose/install/)
- .NET 8 SDK (for local ASP.NET development)
- Node.js 20 (for local Node.js development)

## Quick Start

```bash
# 1. Clone the repository
git clone <repo-url>
cd ecommerce

# 2. Copy environment file and fill in secrets
cp .env.example .env
# Edit .env — at minimum set JWT_SECRET, STRIPE_SECRET_KEY, STRIPE_WEBHOOK_SECRET

# 3. Start all services
make up
# or: docker compose up -d

# 4. Verify everything is running
make ps
# or: docker compose ps

# 5. Check the API Gateway health endpoint
curl http://localhost:3000/health
```

The API Gateway is available at **http://localhost:3000**.

## Usage

### Makefile Commands

| Command | Description |
|---------|-------------|
| `make up` | Start all services |
| `make down` | Stop all services |
| `make logs` | Tail logs from all services |
| `make ps` | List running services |
| `make rebuild` | Rebuild images and restart |
| `make seed` | Seed databases with test data |
| `make reset` | Full clean restart (removes volumes) |
| `make up-monitoring` | Start with Prometheus/Grafana |
| `make monitoring-urls` | Show monitoring dashboard URLs |

### Docker Compose Profiles

```bash
# Development (with hot-reload for Node.js services)
docker compose up -d

# With monitoring stack
docker compose -f docker-compose.yml -f docker-compose.monitoring.yml up -d

# Production
docker compose -f docker-compose.yml -f docker-compose.prod.yml up -d
```

### Running a Service Locally

```bash
# ASP.NET Core service
cd src/Services/AuthService/src
dotnet run

# Node.js service
cd src/Services/CartService
npm install
npm run dev
```

## Monitoring

Start the monitoring stack:

```bash
make up-monitoring
```

| Tool | URL | Default Credentials |
|------|-----|-------------------|
| **Prometheus** | http://localhost:9090 | — |
| **Grafana** | http://localhost:3001 | admin / admin |
| **Alertmanager** | http://localhost:9093 | — |
| **RabbitMQ UI** | http://localhost:15672 | guest / guest |
| **MinIO Console** | http://localhost:9001 | minioadmin / minioadmin |

### Available Metrics (per service)

- `http_requests_total` — Request count by method, route, status
- `http_requests_duration_seconds` — Latency histogram (p50/p95/p99)
- Default Node.js/ASP.NET metrics — CPU, memory, event loop, GC

### Grafana Dashboards

Dashboards are auto-provisioned in `monitoring/grafana/dashboards/`. After starting the stack, open Grafana and look for the **E-Commerce Services** dashboard.

## CI/CD

The pipeline runs on every push and pull request:

| Trigger | Actions |
|---------|---------|
| Push to any branch | Lint + test the changed service |
| PR to `main` | Full test suite for all services |
| Merge to `main` | Build Docker images, push to GHCR, deploy to production |

Secrets required in GitHub:

| Secret | Description |
|--------|-------------|
| `SSH_PRIVATE_KEY` | SSH key for production server |
| `SSH_USER` | SSH username |
| `SSH_HOST` | Production server IP |

## Deployment

```bash
# Manual deploy to VPS
./deploy.sh <server-ip> <ssh-user>
```

Or push to `main` and let GitHub Actions handle it.

## API Endpoints

### Auth (`/api/auth/*`)

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| POST | `/api/auth/register` | Public | Register with email + password |
| POST | `/api/auth/login` | Public | Login, returns JWT + refresh token |
| POST | `/api/auth/refresh` | Cookie | Rotate refresh token |
| POST | `/api/auth/logout` | JWT | Revoke refresh token |
| POST | `/api/auth/logout-all` | JWT | Revoke all refresh tokens |
| POST | `/api/auth/verify-otp` | Public | Verify email with OTP |
| POST | `/api/auth/resend-otp` | Public | Resend verification OTP |
| POST | `/api/auth/forgot-password` | Public | Request password reset |
| POST | `/api/auth/reset-password` | Public | Reset password with token |

### User (`/api/users/*`)

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| GET | `/api/users/me` | JWT | Get profile |
| PUT | `/api/users/me` | JWT | Update profile |
| POST | `/api/users/me/addresses` | JWT | Add address |
| PUT | `/api/users/me/addresses/:id` | JWT | Update address |
| DELETE | `/api/users/me/addresses/:id` | JWT | Delete address |

### Products (`/api/products/*`)

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| GET | `/api/products` | Public | Browse with filters & pagination |
| GET | `/api/products/:slug` | Public | Product details |
| GET | `/api/categories` | Public | Category tree |

### Cart (`/api/cart/*`)

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| GET | `/api/cart` | JWT | View cart |
| POST | `/api/cart/items` | JWT | Add item |
| PUT | `/api/cart/items/:variant_id` | JWT | Update quantity |
| DELETE | `/api/cart/items/:variant_id` | JWT | Remove item |
| DELETE | `/api/cart` | JWT | Clear cart |

### Orders (`/api/orders/*`)

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| POST | `/api/orders` | JWT | Place order |
| GET | `/api/orders` | JWT | Order history |
| GET | `/api/orders/:id` | JWT | Order detail |

### Search (`/api/search/*`)

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| GET | `/api/search?q=` | Public | Full-text search |
| GET | `/api/search/suggest?q=` | Public | Autocomplete |

### Media (`/api/media/*`)

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| POST | `/api/media/upload` | Admin | Upload image |
| GET | `/api/media/signed-url?key=` | JWT | Get signed URL |

### Admin (`/api/admin/*`)

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| GET | `/api/admin/users` | Admin | List users |
| PUT | `/api/admin/users/:id/status` | Admin | Ban/activate user |
| POST | `/api/admin/products` | Admin | Create product |
| PUT | `/api/admin/products/:id` | Admin | Update product |
| DELETE | `/api/admin/products/:id` | Admin | Soft delete product |
| POST | `/api/admin/products/:id/publish` | Admin | Publish product |
| GET | `/api/admin/orders` | Admin | List all orders |
| PUT | `/api/admin/orders/:id/status` | Admin | Update order status |
| GET | `/api/admin/categories` | Admin | List categories |
| POST | `/api/admin/categories` | Admin | Create category |
| PUT | `/api/admin/categories/:id` | Admin | Update category |
| DELETE | `/api/admin/categories/:id` | Admin | Delete category |
| POST | `/api/admin/search/reindex` | Admin | Rebuild search index |

### Health

| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | `/health` | Gateway health with service statuses |

## Project Structure

```
├── .env.example          # Environment template
├── docker-compose.yml    # All services + infrastructure
├── docker-compose.override.yml   # Dev hot-reload volumes
├── docker-compose.monitoring.yml # Prometheus + Grafana
├── docker-compose.prod.yml       # Production overrides
├── Makefile              # Common commands
├── deploy.sh             # Production deployment script
├── scripts/
│   ├── seed.sql          # SQL Server seed data
│   └── seed.js           # Elasticsearch seed data
├── monitoring/
│   ├── prometheus/
│   │   ├── prometheus.yml
│   │   └── alert-rules.yml
│   └── grafana/
│       ├── datasources/
│       │   └── prometheus.yml
│       └── dashboards/
│           └── ecommerce-services.json
└── src/
    ├── ApiGateway/           # Node.js — port 3000
    └── Services/
        ├── AuthService/      # ASP.NET Core — port 5001
        ├── UserService/      # ASP.NET Core — port 5002
        ├── ProductService/   # ASP.NET Core — port 5003
        ├── OrderService/     # ASP.NET Core — port 5004
        ├── PaymentService/   # ASP.NET Core — port 5005
        ├── CartService/      # Node.js — port 5006
        ├── SearchService/    # Node.js — port 5007
        ├── MediaService/     # Node.js — port 5008
        └── NotificationService/  # Node.js — no public port
```

## Service Ports

| Service | Internal Port | External Port |
|---------|---------------|---------------|
| API Gateway | 3000 | 3000 |
| Auth Service | 80 | 5001 |
| User Service | 80 | 5002 |
| Product Service | 80 | 5003 |
| Order Service | 80 | 5004 |
| Payment Service | 80 | 5005 |
| Cart Service | 3000 | 5006 |
| Search Service | 3000 | 5007 |
| Media Service | 3000 | 5008 |
| SQL Server | 1433 | 1433 |
| Redis | 6379 | 6379 |
| Elasticsearch | 9200 | 9200 |
| RabbitMQ | 5672 / 15672 | 5672 / 15672 |
| MinIO | 9000 / 9001 | 9000 / 9001 |
| Prometheus | 9090 | 9090 |
| Grafana | 3000 | 3001 |
| Alertmanager | 9093 | 9093 |
