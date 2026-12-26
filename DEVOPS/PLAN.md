# DEVOPS PLAN

**Owner:** DevOps (all 4 projects)
**Scope:** Single source of truth for the DevOps track — platform baseline, infrastructure, K8s/GitOps, CI security, observability, and progressive delivery.
**Last updated:** 2026-12-26 (baseline hardening P-1 completed; P0–P5 still open)

---

## How to use this file

This is a **step-by-step build order**, not a shopping list. Follow it top-to-bottom: each phase unblocks the next. Every phase ends with a **Definition of Done (DoD)** command list — do not mark a phase complete until those commands pass and are reproducible from a clean checkout. If you run out of time, stop at the last completed phase and be honest about what is actually implemented when writing CV bullets.

## Current state (after P-1 baseline)

- **Application:** .NET 10 LTS, **10 services** (9 ASP.NET Core services: Auth, User, Product, Order, Payment, Cart, Notification, Search, Media + YARP API Gateway), no Node in the solution. The legacy Node services live frozen under `legacy/node-services/` and are reference-only. Tests live in root `tests/` (one project per service + `ApiGateway.Tests`), not `src/Services/*/tests`.
- **Runtime contract:** every service listens on container port **:`8080`**; gateway is the edge (`3000 → 8080` in dev); notification is internal-only with **no published host port**. Config uses `Section__Key` env vars (see [docs/architecture.md](../docs/architecture.md#devops-hand-off-guide)).
- **Repository layout (moved to repo root in P-1 so paths in CI/ArgoCD/plan match):** `infra/` (Terraform + Ansible + k3s script), `k8s/` (Helm charts), `gitops/` (ArgoCD manifests), `monitoring/` (single canonical monitoring config), `DEVOPS/PLAN.md`.
- **Baseline working:** `docker-compose.yml`, `docker-compose.monitoring.yml`, `docker-compose.prod.yml`, `.env.example`, `Makefile`, and `monitoring/` configs are rewritten and statically validated. `deploy.sh`, `docker-compose.override.yml`, `DEVOPS/monitoring/`, and duplicate/typo monitoring files are deleted.
- **Not fixed yet:** infrastructure/Helm/ArgoCD/CI files below contain concrete bugs documented in P0–P3. They were intentionally left untouched in P-1.
- **Local tooling constraints during P-1:** Docker CLI/Compose available but Docker daemon not running; Terraform, Helm, and Ansible not installed locally. Validation was static only. Runtime smoke test is the first task before P0.

## Phase map

| Phase | What you build | CV keyword | Effort | Status |
|---|---|---|---|---|
| **P-1** | Compose baseline hardening + monitoring + docs | Docker Compose | 3–4h | **Done** |
| **P0** | Terraform IaC (fix + provision) | Cloud provisioning as code | 8–10h | Open |
| **P1** | Helm charts (generic chart or all 10) | K8s packaging | 12–16h | Open |
| **P2** | ArgoCD GitOps (fix + wire) | Declarative delivery | 8–10h | Open |
| **P3** | DevSecOps in CI (fix broken workflows) | Shift-left security | 8–10h | Open |
| **P4** | Observability upgrade (OTel + SLOs) | Tracing + logs + SLOs | 10–14h | Open |
| **P5** | Progressive delivery (optional) | Canary / SRE | 8–12h | Open |

---

## P-1 — Baseline hardening (DONE 2026-12-26)

### What changed

- **Compose rewrite (`docker-compose.yml`):**
  - All 10 services build from repo root (`context: .`) with matching Dockerfiles; all containers listen on `:8080`.
  - SQL Server (host `1434`), Redis (`6379`), RabbitMQ (`5672`/`15672`), Elasticsearch (`9200`), MinIO (`9000`/`9001`), MailHog (`1025`/`8025`), and all service wiring/healthchecks/dependency ordering.
  - Shared YAML anchors for JWT/internal-key/RabbitMQ/Redis env; per-service database connection strings; `Messaging__UseOutbox=true`; Stripe/SMTP/MinIO envs aligned to `appsettings.json` (`Section__Key`).
  - `db-init` one-shot runs `scripts/init-databases.sql`; services wait for it via `depends_on: service_completed_successfully`.
  - `tools` profile: `migrate` (runs `scripts/migrate-databases.sh` in `dotnet/sdk:10.0` against a copy of the repo so Linux runs don't pollute host `bin/obj`) and `seed-db` (runs `scripts/seed.sql`).
  - Notification service is **internal-only** (no published port); dev debug host ports bound to `127.0.0.1:5001–5008`.
  - Gateway healthcheck uses `/ready`; other services use `/health`.
  - RabbitMQ mounts `monitoring/rabbitmq/enabled_plugins` (`rabbitmq_management` + `rabbitmq_prometheus`) and a dev-only `rabbitmq.conf` (`loopback_users.guest = false`) so containers can connect with the dev guest user.
  - All service Dockerfiles install `curl` and add a `HEALTHCHECK` (gateway already had one).
- **Environment (`/.env.example`):** documents every Compose variable, dev defaults, GHCR owner/tag, Grafana creds, MailHog SMTP, and a commented OTel endpoint for P4. No real secrets.
- **Removed:** `deploy.sh` (SSH deploy), `docker-compose.override.yml` (old Notification `5009` override), `DEVOPS/monitoring/` duplicate, `monitoring/grafana/dashboards/ecommerece-services.json` typo dashboard, duplicate dashboard provisioning file, and old `DEVOPS/infra|k8s|gitops` root copies (moved to root).
- **Monitoring consolidation (`docker-compose.monitoring.yml` + `monitoring/`):**
  - Prometheus `v2.54.1`, Alertmanager `v0.27.0`, Grafana `11.2.0`, Loki `2.9.8`, Promtail `2.9.8`, Jaeger all-in-one `1.55` (OTLP `4317`/`4318`, UI `16686`), `redis_exporter v1.62.0`, `elasticsearch-exporter v1.7.0`.
  - Shares the base Compose default network (no private `monitoring` network); does not duplicate RabbitMQ.
  - Prometheus scrapes all 10 services at `:8080/metrics` with `service` labels plus exporters/Loki/self; alert rules use **actual metric names** (`http_requests_received_total{code,method}`, `http_request_duration_seconds_bucket`, `process_working_set_bytes`, `process_cpu_seconds_total`, `gateway_rate_limit_rejected_total{tier}`, `rabbitmq_queue_messages_ready{queue}`, `redis_memory_used_bytes`). Raw HTTP status belongs in `code`, not `status`.
  - Kubernetes-only alerts (`PodRestarts`, container memory) are commented out with a note to enable once kube-state-metrics/cAdvisor are scraped.
  - Grafana datasources with stable UIDs `prometheus`, `loki`, `jaeger`; provisioned dashboard `monitoring/grafana/dashboards/ecommerce-services.json` rewritten as a raw provisioned dashboard (no wrapper/meta) using real metrics + Loki logs panel + firing-alerts table.
  - Alertmanager dev config routes email to MailHog (`mailhog:1025`, `require_tls: false`); no placeholder `${{ secrets.* }}` or PagerDuty/Slack tokens in git.
  - Loki/Promtail canonical configs added under `monitoring/loki/`; Promtail uses Docker service discovery and parses json-file logs.
- **Production overlay (`docker-compose.prod.yml`):**
  - GHCR images: `ghcr.io/${GHCR_OWNER:-salah1917}/ecommerce/<service>:${IMAGE_TAG:-latest}` for all 10 services; local `build:` disabled via `!reset null`.
  - Only gateway published (`80:8080`); all service and infra host ports reset. Restart `always`; memory limits; production env; required secrets fail fast via `${VAR:?...}` (JWT, internal API key, SQL SA password, RabbitMQ user/pass, MinIO root creds, CORS origin, SMTP host).
  - MailHog remains inherited from base with no ports (documented as dev-only follow-up — see P0/stateful plan).
- **Tooling/docs:** `Makefile` rewritten (`up`, `up-monitoring`, `migrate`, `seed-db`, `seed`, `down`, `reset`, `logs`, `ps`, `monitoring-urls`, `config`); `.gitignore` adds `*.tfvars`, `*.tfvars.json`, `*.tfplan`, `.env.*` with `!.env.example`, `*.retry`, keeps `.terraform.lock.hcl`; `README.md` and `docs/architecture.md` updated (Compose quickstart, monitoring URLs table, notification internal-only, no stale "branch changes no infra" note, actual Media/Stripe env names).
- **Validation performed (static):**
  - `docker compose config --quiet` — base OK; `--profile tools config` exposes `migrate`/`seed-db` OK.
  - `docker compose -f docker-compose.yml -f docker-compose.monitoring.yml config --quiet` — OK (all 25 active services merged).
  - `docker compose -f docker-compose.yml -f docker-compose.prod.yml config` — OK with required env vars set; only gateway has published port `80`; `build` removed; unset `JWT_SECRET` fails fast.
  - `monitoring/grafana/dashboards/ecommerce-services.json` parses as JSON; monitoring YAML files parse (prod Compose uses Compose-specific `!reset`/`!override` tags validated by `docker compose config`).

### P-1 follow-ups before/when Docker daemon is available

- [ ] Run a full runtime smoke test: `cp .env.example .env && docker compose up -d --build`, wait for `db-init`, then `docker compose --profile tools run --rm migrate`, `seed-db`, `bash scripts/seed.sh`, `curl http://localhost:3000/health`.
- [ ] Verify RabbitMQ plugin metrics on `http://localhost:15692/metrics` and Prometheus targets (`http://localhost:9090/targets`) all UP.
- [ ] Verify Loki/Promtail on Linux; on Docker Desktop the `/var/lib/docker/containers` bind mount can be empty (documented in `monitoring/README.md`; add a file target or switch to OpenTelemetry/Loki Docker driver if needed).
- [ ] Verify SQL Server `sqlcmd` path in `mcr.microsoft.com/mssql/server:2022-latest`; both `/opt/mssql-tools18/bin/sqlcmd` and `/opt/mssql-tools/bin/sqlcmd` are probed.
- [ ] Check migration container network dependency install (`dotnet-ef 10.*` + NuGet restore needs network on first run).
- [ ] Replace inherited dev `MailHog` in a real production deployment; split/remove it when production stateful plan is implemented.
- [ ] Follow-ups documented below: per-service DB users instead of `sa`, Redis auth, non-root DB, image digest pinning, and secrets management.

### CV line

> Hardened a 10-service .NET 10 Docker Compose baseline with health-gated startup, one-shot DB/migration tooling, a production overlay with fail-fast secrets, and consolidated Prometheus/Grafana/Loki/Jaeger monitoring.

---

## Clean up before P0

- **Stale branches to consolidate:** remote branches `Github_Worflows_CICD`, `Docker_Compose_Override_&_Prod`, `Feature/Create_Prometheus_Static_configs`, `Feature/Docker_Compose_Monitor`, and old `dev` contain superseded work. Salvage anything unique, then delete them; keep `main` as the only long-lived branch (short-lived `feat/*` branches + PRs). P-1 already supersedes the Compose override/monitoring branches.
- **Branch protection on `main`:** require PR, at least 1 review, status checks (build/test + security once P3 works), linear history/no force push, dismiss stale approvals. Protect environment secrets for prod.
- **`ecommerce-plan.md`:** still tracked in git despite being listed in `.gitignore`, and still contains outdated Node/Express/ELK references. Either `git rm --cached ecommerce-plan.md` + delete locally (preferred if not part of the deliverable), or remove it from `.gitignore`, rewrite it to match .NET 10/Loki, and keep it as a spec. Do not leave a tracked-but-ignored file.
- **Docs drift:** `README.md` and `docs/architecture.md` were updated in P-1; update `infra/README.md`, `k8s/README.md`, and `gitops/README.md` within their phases (they still describe intended-but-missing charts/files, e.g. 10 chart folders and a `gitops/k8s/` path).
- **No Node in CI:** remove all Node setup/npm/test references from active pipelines and Dependabot (legacy code is not built; only `.NET` + Docker + Terraform + Helm + GitHub Actions ecosystems).
- **Commit/push hygiene:** P-1 changes are uncommitted on `Devops`; review, commit as a focused PR, and keep later phases in separate PRs.

---

## P0 — Terraform IaC (fix current files first)

**Goal:** `terraform validate`/`plan` pass and `infra/` provisions a reproducible dev environment (or explicitly destroys after demo). Current files under `infra/terraform/` do **not** validate/apply as-is.

### Concrete bugs to fix

1. **Duplicate SSH key data source:** `main.tf` and `providers.tf` both declare `data "digitalocean_ssh_key" "main"`. Keep one. Also `var.ssh_public_key` is described as a path but used as the **key name** in the data source; either rename/describe it as the uploaded key name or create `resource "digitalocean_ssh_key"` from `file(var.ssh_public_key_path)` and align `terraform.tfvars.example`.
2. **Nonexistent `digitalocean_spaces_secret`:** `secrets.tf` uses a resource type that does not exist in the DigitalOcean provider. DO Spaces is S3-compatible object storage (good for Terraform remote state/backups), not a secret vault. Remove this resource; choose a secrets path (see **Secrets strategy**) and remove unused secret variables (`db_password`, `jwt_secret`, `stripe_secret_key`, `stripe_webhook_secret`) or wire them into a real secret manager. Put no secrets in `user_data`/cloud-init.
3. **Firewall target/IP bugs (`network.tf`):**
   - K8s firewall sets `droplet_ids = [digitalocean_kubernetes_cluster.main.id]` — the DOKS cluster ID is **not** a droplet ID. DOKS node droplets are managed via tags (`node_pool.tags` / firewall `tags`) or use DOKS's managed firewall integration; fix/verify with `terraform plan`.
   - Stateful firewall has **no** `droplet_ids` or `tags`, so it is not attached to anything; attach it to the stateful droplets (`tags = [var.project_name, var.env, "stateful"]`, matching `compute.tf` tags).
   - Stateful rules pass `source_addresses = digitalocean_vpc.main.ip_range` (a string) where the provider expects a list: use `[digitalocean_vpc.main.ip_range]`.
   - K8s firewall opens SSH/6443 to `0.0.0.0/0`; restrict SSH and the API server to an admin CIDR variable (`admin_cidrs`). Validate `outbound_rules` with `protocol = "all"`/`port_range = "all"` against provider schema.
4. **DNS records point at the wrong value (`dns.tf`):** `cloudflare_record.api`/`www` set `type = "A"` with `value = digitalocean_kubernetes_cluster.main.endpoint` (a cluster endpoint host, not an IPv4). Point `api.<domain>` at the ingress-nginx LoadBalancer IP (output it after install) or use a CNAME to the cluster hostname per Cloudflare rules; only the gateway should be exposed, not per-service hosts. Add `proxied` as intended and keep the apex/`www` decision explicit.
5. **Terraform remote state config is not usable as written (`versions.tf`):** S3 backend targets DO Spaces (`region = "nyc1"`) but lacks DO Spaces `endpoints { s3 = "https://nyc1.digitaloceanspaces.com" }`, `skip_region_validation`, `skip_credentials_validation`, `skip_requesting_account_id` (check current backend options), and the bucket does not exist yet. Add a bootstrap step/README for the state bucket (or use local state for dev), then `terraform init` and commit `.terraform.lock.hcl`. `.gitignore` already ignores `*.tfvars`/`*.tfvars.json`/`*.tfplan` and keeps the lock file.
6. **Provider/schema mismatches to check with `terraform validate`:**
   - `compute.tf` droplet and `k8s.tf` cluster use `vpc_id = digitalocean_vpc.main.id`; the provider attributes are `vpc_uuid` (verify against provider docs/plan). Fix both.
   - `compute.tf` hardcodes `size = "s-1vcpu-2gb"`, ignoring `var.instance_size`; use the variable or remove it.
   - `compute.tf` declares output `stateful_ips` while `outputs.tf` declares `stateful_private_ips`; keep one canonical output and use it for Ansible inventory.
   - `k8s.tf` pins `version = "1.30"`; confirm it is still an offered DOKS version (use `digitalocean_kubernetes_versions` data source or refresh) and consider node pool auto-scaling.
   - Duplicate/placeholder `terraform.tfvars.example`: align variable names (`ssh_public_key`, remove unused `instance_size`/secret vars or implement them), keep placeholders only.
7. **Ansible is broken against the current repo (`infra/ansible/playbook.yml`):**
   - `lookup('file', '../../docker-compose.stateful.yml')` references a file that does not exist; create a real `docker-compose.stateful.yml` (or point at an infra compose file), and make sure it starts only the services intended for each host. Copying the same combined compose file to 3 stateful droplets would start duplicates on every node — decide one stateful host vs per-node services.
   - Data directory list includes `/data/mysql`; this platform uses **SQL Server**, not MySQL (use SQL Server volume `/var/opt/mssql` or explicitly mounted path). Redis/ES/MinIO paths must match the stateful compose volumes.
   - `user: "{{ ansible_user_id }}"` adds the connecting user to `docker`; with `inventory.ini` using `root` this is a no-op/root-equivalent. Define a dedicated deploy user (or document root/SSH) and note docker group = root-equivalent.
   - `community.docker.docker_compose` requires the `community.docker` collection and a compatible Compose v2; add `requirements.yml` and prefer `community.docker.docker_compose_v2` (or install the Compose plugin). The downloaded standalone `docker-compose v2.24.0` may not match the module's expectations.
   - `inventory.ini` only lists `localhost`; generate inventory from `terraform output -json stateful_private_ips` (or dynamic inventory). Private IPs require running Ansible from inside the VPC/bastion/VPN or exposing public IPs with restricted firewall.
8. **Cloud-init conflicts (`infra/ansible/init-stateful.sh`):**
   - Enables UFW default-deny incoming with only SSH allowed, which blocks SQL/Redis/ES/RabbitMQ/MinIO ports from the cluster; also Docker-published ports bypass UFW via iptables, creating a false sense of security. Either rely on DO Cloud Firewall + bind services to the private VPC interface/no host publish, or explicitly allow the VPC subnet on required ports and understand Docker/UFW interaction.
   - `swapon -s | grep ...` does not actually disable swap; use `swapoff -a` if that is the intent.
9. **DOKS vs k3s — pick one:** the repo provisions a DOKS cluster (`k8s.tf`) and also carries `infra/k3s/install.sh`. Recommend **DOKS** for P1/P2 (managed control plane, straightforward ArgoCD/Helm) and remove or archive the k3s script so the README has one path. If cost is the driver, use k3s on a single droplet instead and delete the DOKS resource instead of maintaining both.
10. **Cost/safety:** DOKS node pool defaults to 3 × `s-1vcpu-2gb` plus 1–3 stateful droplets (prod count 3). For a portfolio dev environment reduce node/stateful counts, use `env = "dev"`, set a DO budget alert, and document `terraform destroy` after demos. Do not leave `terraform apply` running unattended.
11. **CI Terraform job (see P3):** it currently configures AWS credentials for a DigitalOcean/Cloudflare stack, misses `TF_VAR_cloudflare_api_token`/`TF_VAR_ssh_public_key`/`TF_VAR_domain`, and uploads `terraform.tfstate` as an artifact. Remove the AWS step, use DO/Cloudflare secrets from GitHub Environment, rely on remote state (not artifacts), and run `fmt`/`validate` on PRs + `plan`/`apply` with environment approval.

### Definition of Done (P0)

```bash
cd infra/terraform
terraform fmt -check -recursive
terraform init -backend=false
terraform validate
# dev provisioning (requires real credentials; use a throwaway env)
terraform plan -var-file=terraform.tfvars -input=false
terraform apply -var-file=terraform.tfvars -auto-approve -input=false   # optional demo
# then verify: kubectl get nodes (with DO kubeconfig), DO firewall/VPC/DNS in console, Ansible ping
terraform destroy -var-file=terraform.tfvars -auto-approve -input=false   # after demo
```

- [ ] `terraform fmt -check` + `validate` pass in CI and locally; `.terraform.lock.hcl` committed.
- [ ] README in `infra/` documents state backend bootstrap, variables/outputs, cost warning, destroy steps, DOKS vs k3s decision.
- [ ] No secrets in `*.tfvars` committed; sample file placeholders only.

### CV line

> Provisioned cloud infrastructure with Terraform as code (VPC, DOKS cluster, firewalls, DNS, stateful host) with validated `fmt`/`validate`/`plan` gates.

---

## P1 — Helm charts (replace raw K8s assumptions)

**Goal:** a lintable, renderable Helm chart set for all **10** services (9 + gateway) with per-environment values, valid probes/ports/env names, hardened networking, and no plaintext secrets. Current `k8s/charts/auth-service` is a broken reference skeleton; `k8s/README.md` lists 10 charts that do not exist.

### Concrete bugs in `k8s/charts/auth-service`

1. **Missing helper/templates:** `templates/deployment.yaml` calls `include "auth-service.serviceAccountName" .`, which is not defined in `_helpers.tpl` (and there is no `serviceAccountName` template) → `helm template`/`helm lint` fails. Add the helper + `serviceaccount.yaml` honoring `serviceAccount.create/name/annotations`. Also `values.yaml` has `ingress` and `pdb` values but there are **no** `ingress.yaml` / `pdb.yaml` templates.
2. **Port 80 everywhere vs real `:8080`:** container port, probes, Service `targetPort` (`http`), NetworkPolicy ingress port, and values all use 80. Change container/probe/policy ports to **8080**; Service may keep `port: 80` mapping to `targetPort: 8080`; set `ASPNETCORE_URLS=http://+:8080` / `ASPNETCORE_HTTP_PORTS=8080`.
3. **Wrong env names:** `env` in `values.yaml`/`values-prod.yaml` uses `JWT_SECRET`, but the app reads `Jwt__Secret`. ConfigMap data (`APP_NAME`, `CACHE_TTL`, `RATE_LIMIT`) is not consumed by the app. Use `Section__Key` names; for secrets use explicit `valueFrom.secretKeyRef` per key (e.g. `ConnectionStrings__DefaultConnection` ← `db-connection-string`, `Jwt__Secret` ← `jwt-secret`, `InternalApi__Key` ← `internal-api-key`) rather than `envFrom` with keys that are not valid env names. Include all required vars per service (gateway `Services__*`, `RateLimiting__*`; SQL services connection string; Redis/RabbitMQ; Stripe/SMTP/MinIO/Search as applicable).
4. **NetworkPolicy bugs (`values.yaml`):** ingress allows only `api-gateway` pods on port 80 (→ 8080), and Prometheus cannot scrape pods; egress allows only SQL/Redis/RabbitMQ ports and has **no DNS egress**, so service-name resolution fails. Add DNS egress (UDP/TCP 53 to `kube-system` kube-dns labels), scraping ingress on 8080 from the monitoring namespace/pods, and required HTTP egress to other services (or document the namespace-scoped policy). Test with NetworkPolicy enforced.
5. **Rollout template double-canary nesting:** `values.yaml` defines `rollout.strategy` as `{ canary: { steps: [...] } }`, and `deployment.yaml` renders `strategy: canary: {{ toYaml .Values.rollout.strategy }}`, producing invalid double `canary:` nesting. Render `.Values.rollout.strategy.canary` under `strategy:` (or flatten values to `rollout.canary`). Also the `argoproj.io/v1alpha1 Rollout` CRD is not installed until P5 and the `analysis` block in `gitops/argocd/values/prod.yaml` has no `AnalysisTemplate` — do not enable rollout until P5.
6. **HPA targets Deployment even when rollout is enabled:** make `scaleTargetRef.kind`/`apiVersion` conditional (`Deployment` vs `Rollout`), and note HPA requires **metrics-server** in the cluster. Avoid fighting Helm/ArgoCD by omitting fixed `spec.replicas` when autoscaling is enabled. `values-prod.yaml` sets `minReplicas: 3`/`replicaCount: 3`; document/remove conflict.
7. **Unused dependency:** `Chart.yaml` declares Bitnami `common` dependency but no template uses it; remove the dependency (or use it deliberately) so `helm dependency update` isn't needed/network-bound.
8. **Pod security may break startup:** `runAsNonRoot: true` + `runAsUser: 1000` + `readOnlyRootFilesystem: true` while the .NET 10 aspnet image defaults to user `app` (uid 1654) and may need writable `/tmp` and a DataProtection key directory. Set a matching non-root UID (or rely on image user), mount `emptyDir` for `/tmp` (and DataProtection path if needed), and test with `securityContext` applied before claiming hardened pods.
9. **Image repo/ingress paths:** image repository `ghcr.io/yourorg/auth-service` is a placeholder — standardize on `ghcr.io/salah1917/ecommerce/<service>` (matches base/prod Compose and `cd.yml`). Per-service Ingress on `auth.example.com` would expose internal services directly and bypass gateway JWT/rate limiting/tenant header trust; in production **only the gateway** should have a public Ingress (`api.<domain>`); services stay ClusterIP. If an Ingress template is added, default to disabled and use it only for the gateway (or an internal/staging ingress class).
10. **Secret template is comments only:** good that no values are rendered, but the chart expects `auth-secrets` to exist with no mechanism. Provide `ExternalSecret`/`SealedSecret` docs/manifests (see Secrets strategy) and list required keys per service.

### Recommendation: one generic chart, per-service values

Maintaining 10 near-identical charts is error-prone (only one chart exists and it already drifted). Create `k8s/charts/ecommerce-service` (or `charts/microservice`) with a single set of templates (`deployment`/conditional `rollout`, `service`, `serviceaccount`, `configmap`, optional `ingress` for gateway, `hpa`, `pdb`, `networkpolicy`, `externalsecret`), driven by per-service values files (e.g. `values/auth-service.yaml`, or `values/prod/auth-service.yaml`), plus a gateway values file. Generate/render all 10 in CI. Keep the old `auth-service` chart only until migration is done, then delete it.

### Definition of Done (P1)

```bash
helm lint k8s/charts/ecommerce-service -f k8s/charts/ecommerce-service/values/auth-service.yaml
for s in api-gateway auth-service user-service product-service order-service payment-service cart-service search-service media-service notification-service; do
  helm template "$s" k8s/charts/ecommerce-service -f "k8s/charts/ecommerce-service/values/${s}.yaml" > "/tmp/${s}.yaml" || exit 1
done
kubeconform -strict /tmp/*.yaml   # optional; server dry-run once a cluster exists
```

- [ ] All 10 services render with probes on `/health` and `/ready` at port 8080, `Section__Key` env names, Service targetPort 8080.
- [ ] Metrics-server installed (cluster prerequisite); HPA applies to Deployment/Rollout correctly.
- [ ] NetworkPolicy allows gateway→service, Prometheus→service, egress DNS + datastore ports; verified in a test namespace.
- [ ] No secret values in git; External Secrets/Sealed Secrets path documented and tested for at least one service.
- [ ] `k8s/README.md` matches actual chart layout/commands.

### CV line

> Packaged **10 microservices** as parameterized Helm charts with per-environment values, health probes, HPA/PDB, NetworkPolicies, and external secret integration.

---

## P2 — ArgoCD GitOps (fix current manifests)

**Goal:** Git is the source of truth; CI builds/pushes images; ArgoCD deploys dev/staging/prod; no SSH deploy (`deploy.sh` removed in P-1). Current `gitops/argocd/*` are placeholders and will not sync.

### Concrete bugs to fix

1. **Placeholder repoURL:** `application.yaml` and `argocd-apps.yaml` use `https://github.com/yourorg/ecommerce.git`. Replace with `https://github.com/Salah1917/Ecommerce.git` (or centralize via values/ApplicationSet).
2. **Invalid root Application (`application.yaml`):** `source.path: gitops/argocd` with `helm.valueFiles: values/prod.yaml` points at a directory that is **not a Helm chart** (no `Chart.yaml`). Make a proper app-of-apps: root Application with `source.path: gitops/argocd/apps` + `directory.recurse: true` (or kustomize), containing child Application CRs; or apply the per-service Applications directly and drop the root app. Keep one approach and update `gitops/README.md`.
3. **Prod automation contradiction:** `application.yaml` enables automated sync (`prune`/`selfHeal`) for prod while `gitops/README.md`/`values/prod.yaml` say prod is manual sync only. Set prod `syncPolicy` to manual (no `automated`), keep auto-sync only for dev/staging; add sync waves/ordering (namespaces, operators, secrets, then services, gateway last).
4. **Duplicate/divergent values sources:** chart-local `values-prod.yaml` vs `gitops/argocd/values/prod.yaml` vs `argocd-apps.yaml` `valueFiles: values-prod.yaml` (resolved relative to chart path) are three sources of truth. Choose `gitops/envs/<env>/<service>.yaml` (or per-chart env values) and reference consistently; `values/dev|staging|prod.yaml` currently target auth-service hosts (`auth.example.com`) and don't cover all services. Remove unused files or generate per-service values.
5. **Invalid notifications manifest (`notifications-config.yaml`):** `kind: NotificationSubscription` is not a valid ArgoCD CRD. ArgoCD Notifications uses ConfigMap `argocd-notifications-cm` (with `service.*`, `template.*`, `trigger.*`, `subscription.*` keys) in namespace `argocd` plus Secret `argocd-notifications-secret` for tokens/webhook URLs. Current file mixes email template and `resolver: slack`; rewrite and document installing the notifications controller (`kubectl apply -n argocd -f .../notifications_catalog/install.yaml` or ArgoCD bundled install), triggers (`on-health-degraded`, `on-sync-failed`, `on-sync-succeeded`, `on-deployed` — verify names in installed version), and keep credentials in Secret.
6. **AppProject too permissive / incomplete (`app-project.yaml`):**
   - `sourceRepos: ['*']` → restrict to the actual repo URL (and chart repos if any).
   - `namespaceResourceWhitelist: '*'` → restrict or rely on defaults; keep least privilege.
   - `clusterResourceWhitelist: []` can block `CreateNamespace=true` (Namespaces are cluster-scoped) → pre-create namespaces and remove `CreateNamespace`, or allow `Namespace` explicitly.
   - Admin role policies duplicate wildcard rules; trim. Consider mapping SSO groups instead of project-local admin for daily use.
   - Add destination namespaces for platform apps if managed by this project, or separate platform project.
7. **Per-service Applications incomplete (`argocd-apps.yaml`):** it defines 10 Applications, but only `k8s/charts/auth-service` exists (9 charts are missing) and all repoURLs are placeholders, with automated prod sync (contradiction above). Add/fix paths for all 10 after P1 charts exist; add `targetRevision` policy (prod pinned tag/commit or protected `main` + promotion PR; never deploy mutable `latest` silently), `ignoreDifferences` if HPA/controllers mutate fields, and retry/backoff limits.
8. **Image promotion is broken end-to-end:**
   - Canonical image name: `ghcr.io/salah1917/ecommerce/<service>` (matches `docker-compose.prod.yml` and `cd.yml`'s `repo_lower/service`). Chart values still use `ghcr.io/yourorg/...`; `ci-cd.yml` pushes `ghcr.io/<owner>/ecommerce-<service>` where `<service>` is the directory name (`AuthService` has uppercase → invalid GHCR repo/tag) and skips `src/ApiGateway`. Unify all three.
   - `ci-cd.yml` tries to commit `file_path: k8s/charts/*/values-prod.yaml` with `git-auto-commit-action`, but that input is `file_pattern`, workflow lacks `contents: write`, and only the auth chart exists. Decide promotion: CI pushes immutable SHA tag for all 10, then updates the chosen GitOps values file (branch/PR or ArgoCD Image Updater) and ArgoCD syncs. Remove SSH-to-VPS deploy from `cd.yml` (superseded by GitOps).
   - `cd.yml` also builds with wrong Docker context (`src/${folder}` instead of repo root `context: .` with `-f`); Dockerfiles copy root `Directory.Build.props`/`src/BuildingBlocks`, so those builds fail.
9. **Missing platform installs:** references `ingress-nginx` (`className: nginx`), `cert-manager` (`cert-manager.io/cluster-issuer: letsencrypt-prod`), and secrets operators with no installation manifests/README. Add a `gitops/platform/` bootstrap (or documented Helm installs) for ingress-nginx, cert-manager + `ClusterIssuer` (staging + prod), External Secrets Operator/Sealed Secrets, metrics-server (P1 HPA), Argo Rollouts CRDs (P5), and monitoring stack if in-cluster (P4). Only gateway gets Ingress (`api.<domain>`); TLS via cert-manager secret; DNS points to ingress LoadBalancer IP.
10. **Namespace/secrets prerequisites:** services expect `ecommerce-dev|staging|prod` namespaces and `*-secrets` secrets; create namespaces and `ExternalSecret`/`SealedSecret` resources per service (or bootstrap script) before sync.

### Definition of Done (P2)

```bash
# manifests validate with CRDs available on a test cluster
kubectl apply --dry-run=server -f gitops/argocd/app-project.yaml
kubectl apply --dry-run=server -f gitops/argocd/argocd-apps.yaml
# after ArgoCD install (pinned version)
argocd app list
argocd app sync ecommerce-auth   # dev/staging first
argocd app wait ecommerce-auth --health
argocd app rollback ecommerce-auth 1
# verify prod requires manual sync; drift detection prunes/reverts; notifications fire on failed sync
```

- [ ] All repoURLs/paths resolve in this repo; no `yourorg` placeholders remain.
- [ ] Prod sync is manual (or gated by PR/analysis); dev auto-sync works; rollback tested.
- [ ] Only gateway public Ingress; cert-manager cert issues successfully; secrets delivered via External Secrets/Sealed Secrets.
- [ ] Image promotion updates a single GitOps values source and syncs all 10 services.
- [ ] `gitops/README.md` matches real install/app-of-apps flow.

### CV line

> Implemented GitOps delivery with GitHub Actions → GHCR → ArgoCD for **10 microservices**, with dev auto-sync, gated prod promotion, rollback, and drift alerts.

---

## P3 — DevSecOps in CI (GitHub Actions)

**Goal:** one correct, green pipeline for .NET 10 + 10 service images + security scans + (optional) Terraform validate. Current `.github/workflows/` has three overlapping broken pipelines: `ci.yml` (legacy Node matrix/.NET 8/wrong test paths), `cd.yml` (SSH deploy + wrong Docker context), and `ci-cd.yml` (newer but contains invalid actions/flags/naming). **Delete `ci.yml` and `cd.yml` (or rewrite into one CI workflow + one release/CD workflow); do not keep three.**

### Concrete fixes for `.github/workflows/ci-cd.yml`

1. **Wrong SDK/runtime:** `dotnet-version: '8.0'` → `10.0.x` (match `global.json`); remove `setup-node`, npm restore/cache/build/test steps and `src/Services/*/node_modules` cache (no Node in solution; legacy excluded).
2. **Wrong restore/build/test targets:**
   - Restore at solution root: `dotnet restore Ecommerce.sln`; build `dotnet build Ecommerce.sln -c Release --no-restore`; test `dotnet test Ecommerce.sln -c Release --no-build --logger trx --results-directory TestResults`.
   - Tests live in root `tests/`, not `src/Services/*/tests`; current `find src/Services -name '*Test*.csproj'` finds nothing and misses `ApiGateway.Tests`.
   - Cache NuGet packages (`~/.nuget/packages`) keyed on `**/*.csproj` + `Directory.Packages.props` (or `setup-dotnet` cache).
3. **Docker build/tag bugs:**
   - Tag `app:$service:scan` is invalid (two colons) and `for d in src/Services/*/Dockerfile*` skips `src/ApiGateway/Dockerfile`; use matrix over all 10 services (`api-gateway`, `auth-service`, `user-service`, `product-service`, `order-service`, `payment-service`, `cart-service`, `search-service`, `media-service`, `notification-service`), build with `context: .`, `file: src/Services/<Service>/Dockerfile` (or `src/ApiGateway/Dockerfile`).
   - `docker buildx build --cache-type=registry` is invalid; use `--cache-from type=registry,ref=<image>:buildcache` and `--cache-to type=registry,ref=<image>:buildcache,mode=max`.
   - `setup-buildx-action` references missing `buildx-config.toml`; either add a valid file or remove the `config:` input.
   - Push canonical lowercase image `ghcr.io/<owner>/ecommerce/<service>` (use `tr '[:upper:]' '[:lower:]'` on owner/repo if needed); `ecommerce-$service` + directory casing (`AuthService`) fails. Push immutable `${{ github.sha }}` for all 10; `latest` only if policy allows, and use digest for promotion if possible.
   - Use `docker/build-push-action` matrix or add `set -euo pipefail` + proper exit propagation instead of backgrounded `docker build ... & wait`.
4. **Trivy scanning does nothing useful:**
   - `aquasecurity/trivy-action@master` is unpinned and the step has no `image-ref`/`scan-ref` → scans nothing or fails; scan each built image with `image-ref: ghcr.io/.../ecommerce/<service>:${{ github.sha }}`, `format: sarif`, `output: trivy-<service>.sarif`, `severity: CRITICAL,HIGH`, `ignore-unfixed: true`, pin action version/commit. Upload SARIF (`github/codeql-action/upload-sarif@v3`, requires `security-events: write` — already top-level). Cache Trivy DB (`TRIVY_DB_CACHE_TIMEOUT` env name is not the right cache setting; rely on action cache or trivy cache dir).
5. **SBOM action invalid:** `anchore/syft-action@v1` does not exist. Use `anchore/sbom-action@v0` (or install Syft explicitly) with `image:` per service or `path: .` (choose image SBOMs for services), `format: cyclonedx-json`, `output-file: sbom-<service>.json`, upload-artifact; current `output`/`name` inputs are wrong. Ensure release downloads the actual filename/artifact.
6. **detect-secrets step invalid:** the workflow puts `uses: Yelp/detect-secrets@v1` and `run:`/`with:` in the same step (a step cannot have both `uses` and `run`), and that action is not a runnable scanner. Use `run:` with `python -m pip install detect-secrets` (or `pipx run detect-secrets`) and run `detect-secrets scan --baseline .secrets.baseline` + `detect-secrets-hook --baseline .secrets.baseline` (commit an audited baseline; allowlist intentional dev defaults in `.env.example`). The last `grep ... || true` check never fails — remove or make it fail properly.
7. **Semgrep:** `semgrep/semgrep-action@v1` requires `SEMGREP_APP_TOKEN` (or use open-source `semgrep ci`/`semgrep scan --config p/security-audit --sarif --output semgrep.sarif` after install); `sarif_file` input may not exist on the action version — verify and upload SARIF only when produced. Pin action SHAs/versions.
8. **Dependency audit wrong scope:** loop over `src/Services` misses gateway/tests; run `dotnet list Ecommerce.sln package --vulnerable --include-transitive` (fail or report); remove npm audit steps.
9. **Permissions flaws:** top-level `contents: read` prevents both `git-auto-commit-action` and GitHub Release creation; add job-level `contents: write` (prefer opening a PR via GitHub App/PAT or `peter-evans/create-pull-request` since `main` is protected) and keep `packages: write`, `security-events: write`. `id-token: write` only if actually using OIDC.
10. **Promotion commit step broken:** input is `file_path` (action expects `file_pattern`), glob `k8s/charts/*/values-prod.yaml` only covers existing charts, and it commits the SHA tag into a chart-local file that ArgoCD doesn't use in all Applications. Update the chosen GitOps promotion file for all 10 images, skip loops (`[skip ci]`), handle protected branch via PR. Alternatively configure ArgoCD Image Updater.
11. **Triggers/release broken:**
    - `on.push.branches: [main, dev]` excludes tags, yet `release` job checks `startsWith(github.ref, 'refs/tags/v')` → add `tags: ['v*']` (and a concurrency group), or move release to a separate workflow.
    - `release` needs `contents: write` to create a GitHub release; currently inherited `contents: read`.
    - `build-push` runs only on `refs/heads/main`; release downloads `sbom-${github.sha}` which is produced by `security` only if that job runs on the tag commit. Align job dependencies/conditions and artifact names; don't download SBOM if job skipped.
    - Remove duplicate `ci.yml`/`cd.yml`; add PR-only vs main/tag conditions and path filters/concurrency; keep `workflow_dispatch` for manual test runs.
12. **Terraform job broken (same as P0):**
    - Remove `aws-actions/configure-aws-credentials` (stack is DigitalOcean + Cloudflare); pass `TF_VAR_do_token`, `TF_VAR_cloudflare_api_token`, `TF_VAR_ssh_public_key`, `TF_VAR_domain`, `TF_VAR_env` (and secrets only if kept) from GitHub Environment secrets.
    - DO Spaces S3 backend needs endpoint/skip flags and bootstrap bucket; `terraform init` currently fails. Don't upload `terraform.tfstate` artifact (sensitive; use remote state with encryption/locking). Use environment approval for apply; pin Terraform version consistent with `versions.tf`/lock file.
13. **Dependabot (`.github/dependabot.yml`):**
    - NuGet `directory: "/src/Services"` does not contain a solution/project at its root; set `directory: "/"` for `Ecommerce.sln`/`Directory.Packages.props` (or list actual project dirs). Remove npm entry (no Node in solution).
    - Docker `directory: "/"` finds no root Dockerfile; list all 10 Dockerfile directories (`/src/ApiGateway`, `/src/Services/AuthService`, …) as separate update entries (or `directories:` if supported in the repo's Dependabot config); optionally add `docker-compose` ecosystem for `/` to track image tags in Compose files.
    - Terraform `/infra/terraform` is correct after the P-1 move. Update ignore constraints for .NET 10 (`<10` instead of `<8`), drop Node ignore; keep GitHub Actions `/`; add labels/groups as useful.

### Definition of Done (P3)

```bash
# locally
dotnet restore Ecommerce.sln && dotnet build Ecommerce.sln -c Release --no-restore
dotnet test Ecommerce.sln -c Release --no-build
npx --yes actionlint@latest .github/workflows/*.yml   # or install actionlint
# on GitHub: open PR -> build/test/security green; merge to main -> 10 images pushed with lowercase GHCR names
# verify: GHCR packages for all 10 services at sha tag; Security tab has Trivy SARIF; SBOM artifacts uploaded per service
```

- [ ] One pipeline remains; `ci.yml`/`cd.yml` stale files deleted or rewritten (no dead Node/.NET 8/SSH workflows).
- [ ] All 10 images build from root context and push to `ghcr.io/<owner>/ecommerce/<service>:<sha>`.
- [ ] Trivy scans each image (SARIF uploaded); SBOM per image artifact; audit/detect-secrets/Semgrep run and are valid.
- [ ] Dependabot config covers NuGet `/`, Terraform `/infra/terraform`, Docker per-service directories, GitHub Actions `/`.
- [ ] Terraform validate job fixed (or removed until P0 credentials/state exist).

### CV line

> Implemented DevSecOps in GitHub Actions: matrix Docker builds for 10 .NET 10 microservices, Trivy image scanning with SARIF upload, SBOM generation, Semgrep SAST, secret scanning, and corrected Dependabot coverage.

---

## P4 — Observability upgrade (OTel + logs + SLO alerts)

**Baseline done in P-1:** Compose monitoring stack, Prometheus scrape jobs at `:8080`, exporters (RabbitMQ `15692`, Redis, Elasticsearch), Alertmanager → MailHog, Grafana datasource UIDs and raw dashboard using real metrics, Loki/Promtail configs, Jaeger all-in-one OTLP endpoints. Remaining work below.

### 4a — Distributed tracing (OpenTelemetry) — not implemented yet

- **Current gap:** there are **no** `OpenTelemetry.*` package references in `Ecommerce.ServiceDefaults` or `ApiGateway`; Jaeger receives no traces. Existing observability is prometheus-net + `LoggingExceptionHandler` + `CorrelationIdHandler`/`X-Request-Id` in ServiceDefaults.
- **Implement centrally in `Ecommerce.ServiceDefaults`** so all 9 services get it via `AddEcommerceServiceDefaults(serviceName)`; **`ApiGateway/Program.cs` does not call `AddEcommerceServiceDefaults`** (it has its own pipeline with `UseHttpMetrics()`, `MapMetrics("/metrics")`, and aggregated health checks), so call the new telemetry extension explicitly there — **do not add duplicate request-span middleware**. Rely on OTel ASP.NET Core/HttpClient instrumentation (it creates server/client spans and propagates W3C `traceparent`), and keep `X-Request-Id` correlation header as a business correlation id.
- Add packages via root `Directory.Packages.props`: `OpenTelemetry.Extensions.Hosting`, `OpenTelemetry.Instrumentation.AspNetCore`, `OpenTelemetry.Instrumentation.Http`, `OpenTelemetry.Instrumentation.EntityFrameworkCore`, `OpenTelemetry.Instrumentation.Runtime` (optional), `OpenTelemetry.Exporter.OpenTelemetryProtocol`. If traces should cross MassTransit/RabbitMQ, add `AddSource("MassTransit")` and verify against the MassTransit version in `Directory.Packages.props` (MassTransit has built-in OpenTelemetry support in recent 8.x; add its meter/activity source or instrumentation accordingly).
- Config: `OTEL_SERVICE_NAME` (already the logical service name passed to `AddEcommerceServiceDefaults`), `OTEL_EXPORTER_OTLP_ENDPOINT=http://jaeger:4317` (gRPC) or `http://jaeger:4318` (HTTP), `OTEL_EXPORTER_OTLP_PROTOCOL=grpc`/`http/protobuf` matching endpoint, `OTEL_TRACES_EXPORTER=otlp`, `OTEL_METRICS_EXPORTER=none` (keep prometheus-net metrics to avoid duplicate metrics), `OTEL_LOGS_EXPORTER=none`. Uncomment/add the OTel env vars in `.env.example` and pass them via Compose anchors to all services + gateway when the SDK is added.
- Verify distributed flow: gateway request → downstream service spans parented correctly (YARP uses `IHttpClientFactory`; ensure HttpClient instrumentation is registered and YARP proxies use instrumented clients), trace visible in Jaeger UI service dropdown, error status captured for exceptions (`Activity.RecordException`/status).
- For k8s later: deploy an OpenTelemetry Collector (DaemonSet/Deployment) exporting to Tempo/Jaeger; set `OTEL_EXPORTER_OTLP_ENDPOINT` to collector; remove direct Jaeger from app configs.

### 4b — Centralized logging (Loki) — baseline done, finish integration

- P-1 added `monitoring/loki/loki.yml`, `promtail.yml`, Loki datasource UID `loki`, and a logs panel in Grafana. Remaining:
  - Validate Promtail Docker service discovery on Linux; on Docker Desktop the `/var/lib/docker/containers` mount is often empty — either use a Linux host/VM, add a file-scrape target, or switch to `grafana/loki` Docker driver/Alloy. Document chosen approach.
  - Optional: switch console logging to structured JSON in `Ecommerce.ServiceDefaults` (e.g. `AddJsonConsole` or Serilog) and keep the `service` label; add LogQL alerting in Loki ruler later if desired.
  - Do not claim ELK; `ecommerce-plan.md` legacy ELK mention must be removed/replaced with Loki.

### 4c — SLO / burn-rate alerts — use real metrics only

P-1 `monitoring/prometheus/alert-rules.yml` already fixes the old bogus metric names (`http_requests_total`, `http_requests_duration_seconds_bucket`, `status` label, `rabbitmq_queue_messages_dead_lettered_total`, `container_memory_working_bytes_bytes`) and uses `code`, `http_request_duration_seconds_bucket`, `process_working_set_bytes`, `rabbitmq_queue_messages_ready`, `redis_memory_used_bytes`. Remaining SLO work:

- Define explicit SLOs, e.g. 99.9% non-5xx availability and 99% of requests < 500ms measured at gateway/edge.
- Add multi-window burn-rate rules using actual metrics:

```yaml
groups:
  - name: ecommerce-slos
    rules:
      - alert: GatewayErrorBudgetBurnFast
        expr: |
          (
            sum(rate(http_requests_received_total{job="api-gateway",code=~"5.."}[5m]))
            / sum(rate(http_requests_received_total{job="api-gateway"}[5m]))
          ) > (14.4 * 0.001)
        for: 2m
        labels:
          severity: page
        annotations:
          summary: "Gateway is burning error budget quickly (5xx ratio > 1.44%)"

      - alert: GatewaySlowResponses
        expr: |
          histogram_quantile(0.95,
            sum by (le) (rate(http_request_duration_seconds_bucket{job="api-gateway"}[5m]))
          ) > 0.5
        for: 5m
        labels:
          severity: page
        annotations:
          summary: "Gateway p95 latency above 500ms"

      # MassTransit error queues (verify suffix after runtime smoke test; e.g. *_error)
      - alert: MessageErrorQueueNotEmpty
        expr: sum by (queue) (rabbitmq_queue_messages_ready{queue=~".*_error"}) > 0
        for: 5m
        labels:
          severity: page
        annotations:
          summary: "MassTransit error queue {{ $labels.queue }} has ready messages"
```

- `PodRestarts` and container-memory alerts are commented out in P-1 until `kube-state-metrics` and cAdvisor/node-exporter are scraped (e.g. via `kube-prometheus-stack`); enable then, and use `container_memory_working_set_bytes` (not the old bogus `container_memory_working_bytes_bytes`).
- 4d README inconsistency: **done in P-1** (monitoring URLs table includes Alertmanager 9093 and all UIs; dashboard typo file removed).

### Monitoring placement decision

- **Dev/local:** Compose overlay as implemented (`docker compose -f docker-compose.yml -f docker-compose.monitoring.yml up -d`).
- **Kubernetes/prod:** do **not** run SQL Server + Elasticsearch + Prometheus + Grafana + Loki + Jaeger on one small VPS. Use `kube-prometheus-stack` (Prometheus/Alertmanager/Grafana) + Loki/Alloy + OTel Collector/Tempo in-cluster with resource limits, or managed Grafana Cloud free tier for portfolio demos. Document the chosen topology and retention/backup of dashboards/rules (dashboards are provisioned from git `monitoring/`; keep that as source of truth for k8s via ConfigMaps/Helm values).

### Definition of Done (P4)

```bash
# after OTel wiring
dotnet build Ecommerce.sln -c Release && dotnet test Ecommerce.sln
docker compose -f docker-compose.yml -f docker-compose.monitoring.yml up -d --build
# generate traffic through gateway, then verify:
curl -fsS http://localhost:9090/-/ready
curl -fsS http://localhost:9090/api/v1/targets | grep -o '"health":"up"' | wc -l   # expect all targets
curl -fsS http://localhost:9093/api/v2/status
# Jaeger UI http://localhost:16686 shows gateway -> service traces; Loki has {service="auth-service"} logs;
# Grafana dashboard panels show metrics; kill a service -> Alertmanager shows ServiceDown -> MailHog receives email
```

- [ ] OTel SDK wired once in ServiceDefaults + gateway; no duplicate tracing middleware; traces propagate across HTTP (and RabbitMQ/MassTransit if claimed).
- [ ] Prometheus targets healthy, dashboard panels non-empty with real metric names, Alertmanager delivers to MailHog; SLO burn-rate rules added and tested.
- [ ] Loki logs searchable with service/container labels; Docker Desktop limitation documented or solved.
- [ ] k8s monitoring path/placement documented; k8s-only alerts enabled only after metrics present.

### CV line

> Built full-stack observability for **10 .NET 10 services**: Prometheus/Grafana metrics + exporters, Loki/Promtail logs, OpenTelemetry → Jaeger traces, and SLO burn-rate alerting through Alertmanager.

---

## P5 — Progressive delivery (optional, only after P1–P4)

Only start if P0–P4 are done; do not claim it otherwise.

- **Install Argo Rollouts** (pinned manifest + CRDs; controller in `argo-rollouts` namespace, dashboard optional, `kubectl argo rollouts` plugin). The chart's `rollout.enabled` already points at `argoproj.io/v1alpha1 Rollout` but the CRD is not installed and the template currently renders invalid `canary: canary:` nesting (fix in P1).
- **Fix Rollout + HPA + analysis:**
  - Render Rollout `strategy.canary` from `.Values.rollout.strategy.canary` (no double nesting); keep Deployment path when rollout disabled.
  - Create real `AnalysisTemplate` resources (not inline metrics in Rollout values). Example:

```yaml
apiVersion: argoproj.io/v1alpha1
kind: AnalysisTemplate
metadata:
  name: success-rate
spec:
  args:
    - name: service
  metrics:
    - name: success-rate
      interval: 1m
      successCondition: result[0] >= 0.99
      failureLimit: 2
      provider:
        prometheus:
          address: http://prometheus.monitoring.svc:9090
          query: |
            sum(rate(http_requests_received_total{service="{{args.service}}",code!~"5.."}[5m]))
            / sum(rate(http_requests_received_total{service="{{args.service}}"}[5m]))
```

  - Reference templates from Rollout: `strategy.canary.analysis.templates: [{ templateName: success-rate, args: [{name: service, value: auth-service}] }]`; ensure argo-rollouts can reach Prometheus (NetworkPolicy/DNS) and Prometheus scrapes services.
  - HPA `scaleTargetRef` must use `kind: Rollout`, `apiVersion: argoproj.io/v1alpha1` when rollout is enabled; metrics-server required.
  - Traffic splitting: Argo Rollouts weight steps only split traffic with a traffic router (service mesh or ingress-nginx canary integration). With plain ClusterIP Services, `setWeight` alone does not shift user traffic; configure the ingress-nginx canary or use a stable/canary Service pair. Document this honestly.
- **Scope:** start with one service (gateway or auth), validate analysis/abort/promote, then optionally roll out to others; don't enable canary in prod before metrics exist.
- **DoD:** `kubectl argo rollouts get rollout <svc> -n ecommerce-prod --watch`; inject failures and confirm automatic abort/rollback; `kubectl get analysistemplate,analysisrun`; Prometheus query used by analysis returns data.

### CV line

> Progressive delivery with Argo Rollouts — canary releases gated by Prometheus success-rate analysis (only if implemented and tested).

---

## Cross-cutting decisions

### Secrets strategy

- **Never commit real secrets.** `.env` and `.env.*` are gitignored; only `.env.example` with dev defaults is tracked. P-1 `docker-compose.prod.yml` fails fast on missing `JWT_SECRET`, `INTERNAL_API_KEY`, `SQL_SERVER_SA_PASSWORD`, `RABBITMQ_USER/PASS`, `MINIO_ROOT_USER/PASSWORD`, `CORS_ALLOWED_ORIGIN`, `SMTP_HOST`.
- **Local/dev:** `.env` (untracked) with `cp .env.example .env`; rotate/override all defaults; dev credentials are intentionally obvious (`Your_password123`, `minioadmin`, `guest/guest`, Grafana `admin/admin`).
- **Production compose:** inject from host environment/CI secret store into `.env` on the server (0600 permissions) or use Docker secrets/systemd `EnvironmentFile`; never bake into images.
- **Kubernetes:** External Secrets Operator pulling from a cloud secret store (or Sealed Secrets/SOPS-encrypted manifests) creates per-service secrets (`auth-secrets`, etc.); key mapping via explicit `secretKeyRef`; ArgoCD notifications tokens in `argocd-notifications-secret`; TLS certs via cert-manager. Do not commit Secret YAML values.
- **Terraform/CI:** DO token/Cloudflare token scoped (least privilege: DNS edit only, DO tokens per environment), stored in GitHub Environment secrets; prefer OIDC where the provider supports it; never upload state artifacts; remote state encrypted with restricted access; no secrets in user_data/tfstate outputs (mark sensitive). Remove unused Terraform secret variables if using an external secret store.
- **App hygiene follow-ups (not P-1 scope):** replace shared SQL `sa` with per-service least-privilege DB logins, add Redis auth and URL credentials, non-root DB, rotate JWT/internal keys, document SMTP/Stripe/MinIO key rotation, avoid logging tokens (Semgrep/detect-secrets catch leaks).

### TLS, DNS, ingress

- **Single edge:** only API Gateway is public (`api.<domain>` in prod); services stay internal/ClusterIP and never get public Ingress; notification stays internal-only. Dev Compose publishes gateway `3000`; prod Compose publishes gateway `80` (put a TLS-terminating reverse proxy/ingress in front).
- **Kubernetes:** install ingress-nginx and cert-manager + ClusterIssuers (`letsencrypt-staging`, `letsencrypt-prod`) before enabling Ingress; Gateway Ingress with TLS secret, security headers, CORS aligned with `Cors__AllowedOrigins__*`, rate limits in app/gateway; Cloudflare DNS `api` record points to ingress LoadBalancer IP (or CNAME), `proxied` choice documented; TLS mode Full (strict) if proxied.
- **Compose/prod:** gateway behind a reverse proxy (Caddy/Traefik/nginx or cloud LB) with real certs; don't expose SQL/RabbitMQ/ES/MinIO ports publicly (P-1 prod overlay resets them; bind only private network); MySQL is not used — SQL Server port 1433 stays private.
- **DNS in Terraform (P0):** fix A/CNAME values (not cluster endpoint), Cloudflare zone/records only for intended hostnames; add outputs for ingress IP/LB.

### Stateful plan + backups

- **Dev Compose:** named volumes `sqlserver_data`, `redis_data`, `rabbitmq_data`, `es_data`, `minio_data`; `make reset`/`docker compose down -v` destroys them. Not production data.
- **Production split (recommended):** stateless services (9 services + gateway) on K8s/Compose; stateful on managed services where possible:
  - SQL Server: **managed SQL Server** (Azure SQL / AWS RDS for SQL Server) or a dedicated stateful VM; the app uses EF Core SQL Server provider (do not swap to PostgreSQL silently). DO Managed Databases do not cover SQL Server — pick a provider accordingly or run SQL Server on a dedicated droplet/volume.
  - Redis: DO Managed Redis/Valkey or dedicated VM with AOF/RDB; update `Redis__Url`/auth.
  - RabbitMQ: CloudAMQP or dedicated VM with persistent volumes; export definitions; alert on `_error` queues.
  - Elasticsearch: managed OpenSearch/Elasticsearch or dedicated VM with snapshots to Spaces; single-node dev is not HA.
  - MinIO: dedicated VM/volumes or DO Spaces (S3-compatible; verify MediaService endpoint/SSL/presigned URLs and bucket creation behavior with Spaces).
- **If self-hosting stateful on VMs:** create the missing `docker-compose.stateful.yml` (referenced by Ansible) with per-service volumes and resource limits, at least 4–8 GB RAM for SQL Server + ES + RabbitMQ + MinIO setup; attach DO block storage; bind ports to private VPC only + DO Cloud Firewall; no UFW conflict.
- **Backups (must be restorable, tested):** automated daily SQL Server backups (`BACKUP DATABASE` to disk + offsite copy to Spaces) with retention; Elasticsearch snapshots to Spaces; MinIO bucket replication/versioning; Redis snapshots; RabbitMQ definitions/queue durability; encrypt backups, store off the host, document RPO/RTO and run a restore drill before claiming backups. Grafana dashboards/provisioning live in git (`monitoring/`), so no critical dashboard state is lost with the Grafana volume.
- **MailHog:** dev-only; remove from production overlay/deployment and use real SMTP (authenticated TLS).
- **Cost note:** a small DOKS cluster (2–3 nodes) + stateful droplet/volumes + managed services can exceed $100+/month. Use dev sizing (1 node/droplet where possible), set billing alerts, destroy demo environments, and budget before `terraform apply`.

### Branch consolidation / repo hygiene

- Remote stale branches to review/delete after salvage: `Github_Worflows_CICD`, `Docker_Compose_Override_&_Prod`, `Feature/Create_Prometheus_Static_configs`, `Feature/Docker_Compose_Monitor`, old `dev`. P-1 supersedes the Compose/monitoring WIP; keep only short-lived feature branches and `main`.
- Protect `main`: PR + review + required checks (build/test, security, optionally terraform validate); no direct pushes/force pushes; deploy environments require approval.
- Remove tracked-but-ignored `ecommerce-plan.md` (or rewrite it); update old Node/ELK/Express/Fastify references; keep `legacy/` excluded from builds/CI.
- Split work into PRs per phase (P-1 first; then P0, P1, P2, P3, P4, optional P5) so each DoD is reviewable.

### Execution order

1. **P-1 runtime smoke test** (Docker daemon) — finish baseline validation.
2. **P0 Terraform** — fix/validate/provision; choose DOKS vs k3s; state backend + DNS + firewall.
3. **P1 Helm** — generic chart + all 10 services; metrics-server; External Secrets.
4. **P2 ArgoCD** — fix manifests/app-of-apps; platform installs; promotion flow.
5. **P3 DevSecOps** — single corrected CI workflow + Dependabot; delete stale workflows.
6. **P4 Observability** — OTel in ServiceDefaults/gateway; SLO rules; placement decision.
7. **P5 Rollouts** — only if time remains; one service first.

### Time-box guidance (adjusted)

| Phase | Hours | Notes |
|---|---|---|
| P-1 Baseline | 3–4 | Done (static); add runtime smoke test time |
| P0 Terraform | 8–10 | Bug fixes + state backend + validation |
| P1 Helm | 12–16 | Generic chart + 10 values + secrets/policies |
| P2 ArgoCD | 8–10 | Fix manifests/platform install/promotion |
| P3 DevSecOps | 8–10 | Replace broken workflows + Dependabot |
| P4 Observability | 10–14 | OTel SDK wiring + SLOs + verification |
| P5 Rollouts | 8–12 | Optional, one service first |
| **Total** | **~57–76h** | Realistic for 2 devs over 3 weeks with parallel docs/app work |

**Cut line if behind:** finish P-1/P0/P3/P2 then P1/P4; drop P5 first, then trim P4 to OTel + existing Loki/alerts (monitoring baseline already exists). Never claim uncompleted phases on the CV.

### CV bullets (only what is verifiably done)

> - Hardened a **10-service .NET 10 Docker Compose** baseline: health-gated startup, one-shot DB init/migrations, production overlay with fail-fast secrets, consolidated Prometheus/Grafana/Loki/Jaeger monitoring.
> - Provisioned cloud infrastructure with **Terraform** as code (VPC, DOKS cluster, firewalls, DNS, stateful host) with validated `fmt`/`validate`/`plan` gates.
> - Architected **GitOps delivery** GitHub Actions → GHCR → **ArgoCD** for 10 microservices; dev auto-sync with gated production promotion and rollback.
> - Packaged 10 microservices as **Helm charts** with per-environment values, probes, HPA/PDB, NetworkPolicies, and External Secrets.
> - Implemented **DevSecOps**: matrix Trivy container scanning (SARIF), SBOM generation, Semgrep SAST, secret scanning, and corrected Dependabot coverage.
> - Built observability: **Prometheus/Grafana** metrics + exporters, **Loki/Promtail** logs, **OpenTelemetry → Jaeger** tracing, SLO burn-rate alerting through Alertmanager.
> - Progressive delivery with **Argo Rollouts** — canary releases gated by Prometheus success-rate analysis *(only after P5 is tested)*.

---

## Architecture decisions to keep documented

- **Stateless vs stateful split:** K8s deployments run only stateless .NET services; stateful datastores use managed services or a dedicated Compose/VM host with volumes/backups. Running SQL Server + Elasticsearch + MinIO + RabbitMQ as StatefulSets on one small VPS will exhaust RAM.
- **Image naming:** `ghcr.io/salah1917/ecommerce/<service>:<tag>` is canonical (matches P-1 prod Compose and `cd.yml` map); CI must push lowercase names for all 10 (including gateway), and GitOps promotion must point ArgoCD charts at the same names/digests.
- **Ports:** every container listens on `8080`; dev debug ports `5001–5008` map to `8080`; gateway is the only published edge (`3000` dev, `80` prod overlay); notification has no published host port.
- **Config contract:** `Section__Key` env names (`ConnectionStrings__DefaultConnection`, `Jwt__Secret`, `InternalApi__Key`, `RabbitMq__*`, `Redis__Url`, `Messaging__UseOutbox`, `Services__*`, `Stripe__*`, `Smtp__*`, `Elasticsearch__*`, `Minio__*`, `Media__MaxUploadBytes`); reference [docs/architecture.md](../docs/architecture.md#devops-hand-off-guide).
- **Monitoring config is code:** canonical configs under `monitoring/`; Grafana datasource UIDs `prometheus`, `loki`, `jaeger`; metrics use actual prometheus-net/exporter names.

---

*End of DEVOPS/PLAN.md — single source of truth for the DevOps track. Keep status and DoD evidence current as phases complete.*
