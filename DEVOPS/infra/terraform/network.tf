# VPC / network
resource "digitalocean_vpc" "main" {
  name    = "${var.project_name}-${var.env}-vpc"
  region  = var.region
  ip_range = "10.0.0.0/16"
}

# Security group for K8s nodes
resource "digitalocean_firewall" "k8s" {
  name = "${var.project_name}-${var.env}-k8s-fw"

  inbound_rules {
    protocol  = "tcp"
    port_range = "22"
    source_addresses = ["0.0.0.0/0"]
  }
  inbound_rules {
    protocol  = "tcp"
    port_range = "6443"
    source_addresses = ["0.0.0.0/0"]
  }
  inbound_rules {
    protocol  = "tcp"
    port_range = "80"
    source_addresses = ["0.0.0.0/0"]
  }
  inbound_rules {
    protocol  = "tcp"
    port_range = "443"
    source_addresses = ["0.0.0.0/0"]
  }
  outbound_rules {
    protocol  = "all"
    port_range  = "all"
    destination_addresses = ["0.0.0.0/0"]
  }
  droplet_ids = [digitalocean_kubernetes_cluster.main.id]
}

# Security group for stateful infra (DB, Redis, etc.)
resource "digitalocean_firewall" "stateful" {
  name = "${var.project_name}-${var.env}-stateful-fw"

  inbound_rules {
    protocol   = "tcp"
    port_range = "1433"
    source_addresses = digitalocean_vpc.main.ip_range
  }
  inbound_rules {
    protocol   = "tcp"
    port_range = "6379"
    source_addresses = digitalocean_vpc.main.ip_range
  }
  inbound_rules {
    protocol   = "tcp"
    port_range = "9200"
    source_addresses = digitalocean_vpc.main.ip_range
  }
  inbound_rules {
    protocol   = "tcp"
    port_range = "5672"
    source_addresses = digitalocean_vpc.main.ip_range
  }
  inbound_rules {
    protocol   = "tcp"
    port_range = "9000"
    source_addresses = digitalocean_vpc.main.ip_range
  }
  outbound_rules {
    protocol   = "all"
    port_range  = "all"
    destination_addresses = ["0.0.0.0/0"]
  }
}