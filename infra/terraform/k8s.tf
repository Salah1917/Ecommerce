# Managed Kubernetes cluster (or k3s on a droplet if self-managed)
resource "digitalocean_kubernetes_cluster" "main" {
  name    = "${var.project_name}-${var.env}-cluster"
  region  = var.region
  version = "1.30"

  node_pool {
    name      = "${var.env}-pool"
    size      = var.k8s_node_size
    node_count = var.k8s_node_count
    tags      = [var.project_name, var.env]
  }

  vpc_id = digitalocean_vpc.main.id
}

output "k8s_endpoint" {
  value = digitalocean_kubernetes_cluster.main.endpoint
}

output "k8s_cluster_id" {
  value = digitalocean_kubernetes_cluster.main.id
}