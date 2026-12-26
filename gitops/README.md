# GitOps — ArgoCD

This repo is the **single source of truth** for what runs in the cluster.
ArgoCD watches this repo and reconciles the cluster to match.

## How it works

```
Git push to main
  -> GitHub Actions builds Docker image
  -> Image pushed to GHCR
  -> ArgoCD detects image tag change in values.yaml
  -> ArgoCD syncs / rolls out the new version
```

No SSH. No manual steps. Every change is auditable and reversible.

## Layout

```
gitops/
├── README.md
├── argocd/
│   ├── application.yaml        # Root app — points at the k8s/ chart repo
│   ├── app-project.yaml       # Project + access policy
│   ├── argocd-apps.yaml       # One Application per microservice
│   ├── notifications-config.yaml
│   └── values/
│       ├── dev.yaml
│       ├── staging.yaml
│       └── prod.yaml
└── k8s/                        # (symlink or path to your Helm charts)
```

## Install ArgoCD

```bash
kubectl create namespace argocd
kubectl apply -n argocd -f https://raw.githubusercontent.com/argoproj/argo-cd/stable/manifests/install.yaml
kubectl apply -f gitops/argocd/application.yaml
kubectl apply -f gitops/argocd/app-project.yaml
kubectl apply -f gitops/argocd/argocd-apps.yaml
```

## Access ArgoCD

```bash
kubectl port-forward -n argocd svc/argocd-server 8080:80
# Open http://localhost:8080
# User: admin
# Pass: kubectl -n argocd get secret argocd-secret -o jsonpath='{.data.admin.password}' | base64 -d
```

## Environment promotion

Each environment is a separate Application with its own values file:

- `dev` — auto-sync on every push, fast track
- `staging` — manual sync after PR merge, full test gate
- `prod` — manual sync only, gated by analysis (success rate)

See `argocd/values/*.yaml` for per-env image tags and config.

## Rollback

ArgoCD keeps full history. Roll back in 1 click:
```bash
argocd app rollback auth-service --hard
# or via UI: App -> History -> Rollback
```