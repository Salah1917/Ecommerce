output "vpc_id" {
  value = digitalocean_vpc.main.id
}

output "kubernetes_cluster_name" {
  value = digitalocean_kubernetes_cluster.main.name
}

output "stateful_private_ips" {
  value = digitalocean_droplet.stateful[*].private_ip_address
}

output "kubeconfig" {
  value     = digitalocean_kubernetes_cluster.main.kube_config
  sensitive = true
}