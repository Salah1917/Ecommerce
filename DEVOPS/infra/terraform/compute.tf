# Stateful infrastructure VMs (DB, Redis, etc.)
resource "digitalocean_droplet" "stateful" {
  count  = var.env == "prod" ? 3 : 1
  name   = "${var.project_name}-${var.env}-stateful-${count.index}"
  image  = "ubuntu-22-04-x64"
  size   = "s-1vcpu-2gb"
  region = var.region
  vpc_id = digitalocean_vpc.main.id

  ssh_keys = [
    data.digitalocean_ssh_key.main.id
  ]

  user_data = file("${path.module}/../ansible/init-stateful.sh")

  tags = [var.project_name, var.env, "stateful"]
}

# Output the private IPs for Ansible targeting
output "stateful_ips" {
  value = digitalocean_droplet.stateful[*].private_ip_address
}