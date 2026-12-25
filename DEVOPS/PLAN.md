# DEVOPS PLAN

---

# DevOps Execution Plan — E-Commerce Platform

**Owner:** DevOps (all 4 projects)  
**Scope:** This folder is your single source of truth for the DevOps track.

## How to use this file

This is a **step-by-step build order**, not a shopping list. Follow it top-to-bottom: each phase unblocks the next. If you run out of time, stop at the last completed phase — partial but coherent beats scattered work.

## Phase map

| Phase | What you build | CV keyword | Effort |
|-------|---------------|------------|--------|
| **P0** | Terraform IaC | Cloud provisioning as code | 2-3 evenings |
| **P1** | Helm charts | K8s packaging | 1-2 days |
| **P2** | ArgoCD GitOps | Declarative delivery | 1 day |
| **P3** | DevSecOps in CI | Shift-left security | 1 day |
| **P4** | Observability upgrade | Tracing + logs + SLOs | 1-2 days |
| **P5** | Progressive delivery | Canary / SRE | 1-2 days |

---

## What to REMOVE first

1. **`deploy.sh` + SSH-to-VPS deploy** — replace with GitOps (P2).
2. **Raw K8s YAML** — wrap in Helm (P1).
3. **The "ELK stack" mention** in `ecommerce-plan.md` Epic 10.3 — you never build ELK. Switch to **Loki** (P4).

## Consistency bugs to fix (you own the docs)

- `README.md` says Notification/Search/Media are Node.js — plan moved them to ASP.NET Core. Fix README.
- `README.md` lists Alertmanager (9093) — Epic 11 never mentions it. Add to plan.
- `README.md` says Gateway is Express — plan says Fastify. Pick one.
- `monitoring/grafana/dashboards/` is misspelled `ecommerece-services.json`.

---

## P0 — Terraform IaC (do this FIRST)

Provision your cloud/VPS as code. This is the #1 most-searched DevOps keyword on job boards.

### Create these files

```
infra/
├── terraform/
│   ├── versions.tf          # Terraform + provider versions
│   ├── providers.tf         # AWS / DigitalOcean / Azure provider
│   ├── network.tf           # VPC, subnet, security groups
│   ├── compute.tf           # Instance(s) + SSH key
│   ├── dns.tf               # DNS records (route to your IP)
│   ├── k8s.tf               # Managed cluster (AKS/EKS/GKE/DOKS) OR k3s on instance
│   ├── secrets.tf           # Secrets Manager / SSM params (NO hardcoded keys)
│   ├── outputs.tf           # cluster endpoint, kubeconfig path
│   ├── variables.tf         # Input variables with defaults
│   ├── terraform.tfvars      # YOUR values (gitignored)
│   ├── main.tf              # Module wiring
│   └── providers.tf
├── ansible/                 # (optional) config management for VMs
├── k3s/                    # ( if self-managed) k3s install script
└── README.md               # How to run terraform apply
```

### Commands

bash
cd infra/terraform
terraform init
terraform plan
terraform apply -auto-approve

### CV line

> Provisioned cloud infrastructure with Terraform as code (VPC, instances, DNS, firewall)

---

## P1 — Helm charts (replace raw K8s YAML)

Wrap every microservice as a Helm chart. This is the standard for ANY real K8s job and makes your per-env config (dev/staging/prod) trivial.

### Create these files

```
k8s/
├── charts/
│   ├── auth-service/
│   │   ├── Chart.yaml
│   │   ├── values.yaml          # defaults
│   │   ├── values-dev.yaml
│   │   ├── values-staging.yaml
│   │   ├── values-prod.yaml
│   │   ├── templates/
│   │   │   ├── deployment.yaml
│   │   │   ├── service.yaml
│   │   │   ├── hpa.yaml
│   │   │   ├── configmap.yaml
│   │   │   ├── secret.yaml
│   │   │   ├── networkpolicy.yaml
│   │   │   └── _helpers.tpl
│   │   └── Chart.yaml
│   ├── user-service/ ... (repeat per service)
│   ├── product-service/
│   ├── order-service/
│   ├── payment-service/
│   ├── cart-service/
│   ├── search-service/
│   ├── media-service/
│   ├── notification-service/
│   └── api-gateway/
├── base/                    # Base manifests (for kustomize if you want both)
└── README.md
```

### Key values.yaml knobs to include

- `image.repository`, `image.tag`, `image.pullPolicy`
- `replicaCount`
- `resources.requests/limits`
- `serviceAccount.create`
- `envFrom.configMapRef`, `envFrom.secretRef`
- `livenessProbe`, `readinessProbe`
- `autoscaling.enabled/min/max`
- `ingress.enabled/hosts/tls`

### Commands

bash
helm template auth-service k8s/charts/auth-service -f k8s/charts/auth-service/values.yaml
helm install auth-service k8s/charts/auth-service -f k8s/charts/auth-service/values-prod.yaml

### CV line

> Packaged 10+ microservices as Helm charts with per-environment value overrides (dev/staging/prod)

---

## P2 — ArgoCD GitOps (kills deploy.sh)

The single biggest modern flex. Git repo = source of truth. Push to main -> image built -> ArgoCD auto-syncs to cluster. No SSH, no manual steps, fully auditable.

### Create these files

```
gitops/
├── argocd/
│   ├── application.yaml          # The app definition (source + destination)
│   ├── app-project.yaml          # Project + policy (allow prod only from main)
│   ├── argocd-apps.yaml          # One Application per microservice (or one per env)
│   ├── notifications-config.yaml
│   └── values/
│       ├── dev.yaml
│       ├── staging.yaml
│       └── prod.yaml
├── k8s/
│   └── (your Helm charts from P1 live here)
└── README.md
```

### Install ArgoCD (one-time)

bash
kubectl create namespace argocd
kubectl apply -n argocd -f https://raw.githubusercontent.com/argoproj/argo-cd/stable/manifests/install.yaml
kubectl apply -f gitops/argocd/application.yaml

### Get the admin password

bash
kubectl -n argocd get secret argocd-secret -o jsonpath='{.data.admin.password}' | base64 -d

### Forward for local access

bash
kubectl port-forward -n argocd svc/argocd-server 8080:80

### CV line

> Declarative GitOps delivery with ArgoCD — push-to-deploy across 4 microservices, fully auditable

---

## P3 — DevSecOps in CI (GitHub Actions)

Shift security left into the pipeline. This is a bonus-worthy CV bullet and most of it is copy-paste.

### Add these stages to `.github/workflows/ci-cd.yml`

```yaml
name: CI/CD
on:
  push:
    branches: [main]
  pull_request:
    branches: [main]

jobs:
  security:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4

      # 1. Dependency scanning (auto)
      - name: Dependabot
        uses: dependabot/dependabot-core@v1
        with:
          config-file: .github/dependabot.yml

      # 2. SAST — Static analysis
      - name: Semgrep
        uses: semgrep/semgrep-action@v1
        with:
          config: p/security-audit

      # 3. Container image scan (Trivy)
      - name: Build image
        run: docker build -t app:${{ github.sha }} .

      - name: Trivy scan
        uses: aquasecurity/trivy-action@master
        with:
          image-ref: app:${{ github.sha }}
          format: sarif
          output: trivy-results.sarif
          severity: CRITICAL,HIGH

      # 4. SBOM generation
      - name: Syft SBOM
        uses: anchore/syft-action@v1
        with:
          path: .
          output: json

      # 5. Vulnerable package check
      - name: dotnet audit
        run: dotnet list package --vulnerable || true
        working-directory: src/Services/AuthService

      - name: npm audit
        run: npm audit --audit-level=high || true
        working-directory: src/Services/CartService

      # 6. Secrets scan
      - name: detect-secrets
        uses: Yelp/detect-secrets@v1
        run: detect-secrets scan > .secrets.baseline

      # 7. Upload SARIF to GitHub
      - name: Upload SARIF
        uses: github/codeql-action/upload-sarif@v3
        with:
          sarif_file: trivy-results.sarif
```

### Add `.github/dependabot.yml`

```yaml
version: 2
updates:
  - package-ecosystem: "nuget"
    directory: "/src/Services"
    schedule:
      interval: "weekly"
  - package-ecosystem: "npm"
    directory: "/src/Services"
    schedule:
      interval: "weekly"
  - package-ecosystem: "docker"
    directory: "/"
    schedule:
      interval: "weekly"
```

### CV line

> Shift-left security: automated Trivy container scanning, SBOM generation, Semgrep SAST, and Dependabot dependency updates in CI

---

## P4 — Observability upgrade (metrics + tracing + logs + SLOs)

Your plan has Prometheus/Grafana but no real tracing and no logs. Complete the story.

### 4a — Distributed tracing (OpenTelemetry)

Add OTel SDK to every service. This turns your `request_id` propagation into actual end-to-end traces.

```
src/Services/AuthService/
└── Telemetry/
    ├── ActivitySetup.cs          # Configure OTel + Jaeger/Tempo exporter
    └── TracingMiddleware.cs       # Creates spans per request, reads request_id

monitoring/
└── jaeger/
    └── jaeger-all-in-one.yml    # Jaeger query + collector + agent
```

bash
docker compose -f docker-compose.monitoring.yml --profile jaeger up -d

### 4b — Centralized logging (Loki)

Replace the phantom "ELK stack" mention with Loki — one container, native Prometheus/Grafana.

```
monitoring/
└── loki/
    ├── loki.yml
    └── promtail.yml

monitoring/grafana/datasources/
└── loki.yml                    # Add Loki as a Grafana datasource
```

### 4c — SLO / burn-rate alerts

Add to `monitoring/prometheus/alert-rules.yml`:

```yaml
groups:
  - name: ecommerce-slos
    rules:
      - alert: HighErrorRate
        expr: |
          rate(http_requests_total{job="api-gateway",status=~"5.."}[5m])
          /
          rate(http_requests_total{job="api-gateway"}[5m]) > 0.01
        for: 5m
        labels:
          severity: page
        annotations:
          summary: "5xx error rate above 1%"

      - alert: SlowResponse
        expr: |
          histogram_quantile(0.95, http_requests_duration_seconds_bucket) > 2
        for: 5m
        labels:
          severity: page
        annotations:
          summary: "p95 latency above 2s"

      - alert: DLQBacklog
        expr: rabbitmq_queue_messages_dead_lettered_total > 0
        for: 5m
        labels:
          severity: page
        annotations:
          summary: "Dead-letter queue has messages"

      - alert: PodRestarts
        expr: kube_pod_container_status_restarts_total > 3
        for: 5m
        labels:
          severity: warning
        annotations:
          summary: "Pod restarted more than 3 times"
```

### 4d — Fix the README inconsistency

Add Alertmanager (9093) to the monitoring table in `README.md` and to `docker-compose.monitoring.yml`.

### CV line

> Built full-stack observability: Prometheus/Grafana metrics, Loki centralized logging, OpenTelemetry distributed tracing, and p95 burn-rate alerting

---

## P5 — Progressive delivery (elite, optional if time remains)

### Argo Rollouts (canary)

Replace the plain Deployment with a Rollout. Traffic shifts gradually based on metrics.

```yaml
# k8s/charts/auth-service/templates/rollout.yaml
apiVersion: argoproj.io/v1alpha1
kind: Rollout
metadata:
  name: auth-service
spec:
  replicas: 2
  selector:
    matchLabels:
      app: auth-service
  template:
    metadata:
      labels:
        app: auth-service
    spec:
      containers:
        - name: auth-service
          image: ghcr.io/yourorg/auth-service:{{ .Values.image.tag }}
  strategy:
    canary:
      steps:
        - setWeight: 20
        - pause: { minutes: 5 }
        - setWeight: 40
        - pause: { minutes: 5 }
        - setWeight: 100
  analysis:
    templates:
      - name: success-rate
        args:
          - name: service
            value: auth-service
        metrics:
          - name: success-rate
            kind: SuccessRate
            target:
              value: 99
```

Install:

bash
kubectl apply -n argocd -f https://raw.githubusercontent.com/argoproj/argo-rollouts/stable/manifests/install.yaml

### CV line

> Progressive delivery with Argo Rollouts — canary releases gated by automated success-rate analysis

---

## Execution order (follow top-to-bottom)

1. **P0 Terraform** — provision your infra. Everything else depends on it.
2. **P1 Helm** — package your K8s work.
3. **P2 ArgoCD** — wire GitOps delivery.
4. **P3 DevSecOps** — bolt security into CI.
5. **P4 Observability** — complete the story.
6. **P5 Rollouts** — only if time remains.

## Time-box guidance (3 weeks, 2 devs)

| Phase | Hours |
|-------|-------|
| P0 Terraform | 6-8 |
| P1 Helm | 12-16 |
| P2 ArgoCD | 6-8 |
| P3 DevSecOps | 6-8 |
| P4 Observability | 8-12 |
| P5 Rollouts | 8-12 |

**Cut line if behind:** drop P5, then trim P4 to tracing+alerts only.

---

## CV bullets to use

> - Provisioned cloud infrastructure with **Terraform** as code (VPC, instances, DNS, firewall)
> - Architected **GitOps delivery** with GitHub Actions -> GHCR -> **ArgoCD**, push-to-deploy across 4 microservices
> - Packaged 10+ microservices as **Helm charts** with per-environment value overrides (dev/staging/prod)
> - Implemented **DevSecOps**: automated Trivy container scanning, SBOM generation, Semgrep SAST, Dependabot
> - Built full-stack observability: **Prometheus/Grafana** metrics, **Loki** logs, **OpenTelemetry** distributed tracing, p95 alerting
> - Multi-stage Dockerfiles with image size optimization (~200MB vs ~800MB SDK images)
> - Matrix CI with caching and path filters — cut pipeline time ~70%

---

## Stateful vs stateless split (architecture decision to document)

Running SQL Server + Elasticsearch + MinIO + RabbitMQ as StatefulSets on one VPS will exhaust RAM. Pragmatic split:

- **Stateless** (K8s Deployments + Helm + HPA): Auth, User, Product, Order, Payment, Cart, Search, Media, Notification, API Gateway
- **Stateful** (Docker Compose, or managed services): SQL Server, Redis, Elasticsearch, MinIO, RabbitMQ

This is a **senior-sounding tradeoff** — document it in your architecture notes.

---

*End of DEVOPS/PLAN.md — your single source of truth for the DevOps track.*

