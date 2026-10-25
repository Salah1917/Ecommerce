variable "do_token" {
  description = "DigitalOcean API token"
  type        = string
  sensitive   = true
}

variable "ssh_public_key" {
  description = "Path to SSH public key"
  type        = string
}

variable "region" {
  description = "DO region"
  type        = string
  default     = "nyc1"
}

variable "project_name" {
  description = "Project name"
  type        = string
  default     = "ecommerce"
}

variable "env" {
  description = "Environment (dev/staging/prod)"
  type        = string
}

variable "instance_size" {
  description = "Droplet size"
  type        = string
  default     = "s-1vcpu-1gb"
}

variable "k8s_node_count" {
  description = "Number of K8s nodes"
  type        = number
  default     = 3
}

variable "k8s_node_size" {
  description = "K8s node size"
  type        = string
  default     = "s-1vcpu-2gb"
}

variable "db_password" {
  description = "Database password"
  type        = string
  sensitive   = true
}

variable "jwt_secret" {
  description = "JWT signing secret"
  type        = string
  sensitive   = true
}

variable "stripe_secret_key" {
  description = "Stripe secret key"
  type        = string
  sensitive   = true
}

variable "stripe_webhook_secret" {
  description = "Stripe webhook secret"
  type        = string
  sensitive   = true
}