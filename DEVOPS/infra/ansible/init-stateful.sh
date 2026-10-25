#!/bin/bash
# Cloud-init script for stateful VMs (DB, Redis, etc.)
# Called from Terraform user_data — runs on first boot.
set -euo pipefail

export DEBIAN_FRONTEND=noninteractive

# Update system
apt-get update -y
apt-get upgrade -y

# Install basic tooling
apt-get install -y curl wget gnupg2 ca-certificates lsb-release

# Swap off (K8s requirement if ever used)
swapon -s | grep -v '/swp' || true
sed -i '/swap/d' /etc/fstab

# Basic hardening
ufw enable
ufw default deny incoming
ufw default allow outgoing
ufw allow ssh
echo "Stateful VM initialized: $(hostname) — $(date)"