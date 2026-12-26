# DNS records — point your domain at the cluster / load balancer
data "cloudflare_zone" "main" {
  name = var.domain
}

resource "cloudflare_record" "api" {
  zone_id = data.cloudflare_zone.main.id
  name    = "api.${var.domain}"
  type    = "A"
  value   = digitalocean_kubernetes_cluster.main.endpoint
  ttl     = 3600
}

resource "cloudflare_record" "www" {
  zone_id = data.cloudflare_zone.main.id
  name    = var.domain
  type    = "A"
  value   = digitalocean_kubernetes_cluster.main.endpoint
  ttl     = 3600
}

variable "domain" {
  description = "Your domain name"
  type        = string
  default     = "example.com"
}