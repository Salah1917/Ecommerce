#!/bin/bash
# Install k3s on a single node for self-managed K8s (alternative to managed K8s)
# Usage: curl -sfL https://get.k3s.io | sh -
set -euo pipefail

INSTALL_K3S_VERSION="v1.30.0+k3s1"
INSTALL_K3S_SKIP_ENABLE=false

# Install k3s
curl -sfL https://get.k3s.io | sh -s - --version "$INSTALL_K3S_VERSION"

# Wait for k3s to be ready
until kubectl get nodes &>/dev/null; do
  echo "Waiting for k3s to be ready..."
  sleep 5
done

echo "k3s installed. Nodes:"
kubectl get nodes

# Save kubeconfig for CI/CD
mkdir -p /etc/ecommerce
cp /etc/rancher/k3s/k3s.yaml /etc/ecommerce/kubeconfig.yaml
chmod 600 /etc/ecommerce/kubeconfig.yaml

echo "k3s ready. kubeconfig at /etc/ecommerce/kubeconfig.yaml"