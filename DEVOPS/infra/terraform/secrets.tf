# Secrets are stored in DigitalOcean Spaces / SSM, NEVER hardcoded.
# This resource creates the secret store; actual values are injected via CI.

resource "digitalocean_spaces_secret" "app" {
  name   = "${var.project_name}-${var.env}"
  region = var.region
  # Values are populated via `terraform apply -var-file=terraform.tfvars`
  # or via GitHub Actions secrets at deploy time.
}

output "secrets_endpoint" {
  value = digitalocean_spaces_secret.app.name
}