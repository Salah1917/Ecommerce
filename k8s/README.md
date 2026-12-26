# Kubernetes manifests (Helm charts)

Every microservice is packaged as a **Helm chart** under `charts/`.
Use `values-dev.yaml`, `values-staging.yaml`, `values-prod.yaml` to
override per environment.

## Layout

```
k8s/
├── README.md
└── charts/
    ├── auth-service/
    ├── user-service/
    ├── product-service/
    ├── order-service/
    ├── payment-service/
    ├── cart-service/
    ├── search-service/
    ├── media-service/
    ├── notification-service/
    └── api-gateway/
```

Each chart contains:
- `Chart.yaml` — chart metadata
- `values.yaml` — defaults
- `values-{env}.yaml` — environment overrides
- `templates/deployment.yaml` — pod spec
- `templates/service.yaml` — service
- `templates/hpa.yaml` — autoscaling
- `templates/configmap.yaml` — non-sensitive config
- `templates/secret.yaml` — sensitive config (referenced, not hardcoded)
- `templates/networkpolicy.yaml` — zero-trust network isolation
- `templates/_helpers.tpl` — shared template helpers

## Commands

```bash
# Lint a chart
helm lint k8s/charts/auth-service

# Render (dry run)
helm template auth-service k8s/charts/auth-service \
  -f k8s/charts/auth-service/values-prod.yaml

# Install via ArgoCD (GitOps — see ../gitops/)
# ArgoCD reads these charts automatically on sync.
```

## Auth service chart (template)

The `auth-service` chart is the reference implementation. Copy its structure
to create the other 9 charts.