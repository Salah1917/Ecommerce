# Main wiring — all modules/resources are composed here.
# This file intentionally stays thin: each concern lives in its own .tf file
# (network.tf, compute.tf, k8s.tf, secrets.tf, dns.tf) for readability.

# Data source for SSH keys
data "digitalocean_ssh_key" "main" {
  name = var.ssh_public_key
}

# Tags applied to all created resources
locals {
  common_tags = {
    project     = var.project_name
    environment = var.env
    managed_by  = "terraform"
    team        = "devops"
  }
}

# Project resource (optional — groups droplets/cluster)
resource "digitalocean_project" "ecommerce" {
  name        = "${var.project_name}-${var.env}"
  description = "E-Commerce platform — ${var.env} environment"
  resources   = [
    digitalocean_kubernetes_cluster.main.urn,
    digitalocean_droplet.stateful[*].urn,
  ]
}