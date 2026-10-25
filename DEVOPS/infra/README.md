# Infrastructure as Code

Provision the full cloud environment with Terraform. Everything is code —
VPC, K8s cluster, stateful VMs, DNS, firewalls, secrets.

## Directory layout

```
infra/
├── terraform/     # All Terraform modules (the real IaC)
├── ansible/       # One-off VM provisioning / config management
├── k3s/           # Self-managed k3s install (if not using managed K8s)
└── README.md      # This file
```

## Quick start

```bash
# 1. Install Terraform
# macOS: brew install terraform
# Linux: https://developer.hashicorp.com/terraform/install

# 2. Set your DO token (never commit this!)
export DO_TOKEN=your-digitalocean-token

# 3. Copy and fill in the env file
cp terraform.tfvars.example terraform.tfvars
# Edit terraform.tfvars — set env, region, secrets

# 4. Init, plan, apply
cd infra/terraform
terraform init
terraform plan
terraform apply -auto-approve
```

## Environments

Each environment (dev/staging/prod) gets its own state and its own
`terraform.tfvars` file. Never share state between environments.

```bash
terraform apply -var-file=dev.tfvars
terraform apply -var-file=staging.tfvars
terraform apply -var-file=prod.tfvars
```

## Secrets

**Never commit secrets to git.** Use:
- `terraform.tfvars` (gitignored) for local dev
- GitHub Actions secrets for CI/CD
- DigitalOcean Spaces / SSM Parameter Store for runtime injection

## Architecture decision: stateful vs stateless

Stateless services run in K8s (Deployments + Helm + HPA).
Stateful workloads (SQL Server, Redis, Elasticsearch, MinIO, RabbitMQ)
run as dedicated VMs / managed services — NOT as StatefulSets on one box,
because they exhaust RAM and need persistent volumes.

This split is documented in `DEVOPS/PLAN.md` and is a deliberate, senior tradeoff.

## Outputs after apply

- `vpc_id` — your VPC
- `kubernetes_cluster_name` — cluster name
- `k8s_endpoint` — cluster API endpoint
- `stateful_private_ips` — DB/Redis/etc. private IPs

Use `terraform output` to retrieve them, or in CI:
```bash
terraform output -raw kubernetes_cluster_name
```