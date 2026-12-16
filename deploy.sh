#!/bin/bash
set -euo pipefail

SERVER="${1:-your-vps-ip}"
USER="${2:-root}"
APP_DIR="/opt/ecommerce"

echo "=== Deploying to $SERVER ==="

# 1. Sync code (excluding git, node_modules)
rsync -avz --delete \
  --exclude '.git' \
  --exclude 'node_modules' \
  --exclude 'infrastructure/k8s' \
  -e ssh ./ "$USER@$SERVER:$APP_DIR"

# 2. SSH in and restart
ssh "$USER@$SERVER" << 'EOF'
  cd /opt/ecommerce

  # Load env safely
  if [ -f .env ]; then
    set -a
    source .env
    set +a
  fi

  echo "Pulling latest images..."
  docker compose pull --ignore-pull-failures

  echo "Restarting all services..."
  docker compose -f docker-compose.yml \
    -f docker-compose.prod.yml \
    -f docker-compose.monitoring.yml \
    down

  docker compose -f docker-compose.yml \
    -f docker-compose.prod.yml \
    -f docker-compose.monitoring.yml \
    up -d --remove-orphans

  echo "Checking health..."
  for i in {1..10}; do
    curl -sf http://localhost:3000/health && echo "Gateway OK" && break
    echo "Waiting... ($i/10)"
    sleep 5
  done || echo "Gateway health check failed"

  echo "=== Deploy complete ==="
EOF
