#!/usr/bin/env bash
# Applies EF Core migrations for every service that owns a database:
#   AuthDb, UserDb, ProductDb, OrderDb, PaymentDb, NotificationDb
# (CartService, SearchService and MediaService have no relational schema.)
#
# Prerequisites: .NET 10 SDK; per-service databases exist
# (scripts/init-databases.sql); SQL Server reachable.
#
# Usage (from the repo root, against the Compose-published SQL Server
# on host port 1434 by default):
#   bash scripts/migrate-databases.sh
#
# Overrides:
#   SQL_SERVER_HOST         default: localhost,1434
#                           (use `sqlserver` inside a container network)
#   SQL_SERVER_SA_PASSWORD  default: Your_password123 (local dev default
#                           from the services' appsettings.json)
set -euo pipefail

cd "$(dirname "$0")/.."

export DOTNET_CLI_TELEMETRY_OPTOUT=1

if ! command -v dotnet >/dev/null 2>&1; then
  echo "ERROR: dotnet SDK not found on PATH." >&2
  exit 1
fi

if ! command -v dotnet-ef >/dev/null 2>&1; then
  echo "Installing dotnet-ef tool (first run only)..."
  dotnet tool install --global dotnet-ef --version '10.*'
  export PATH="$PATH:$HOME/.dotnet/tools"
fi

SQL_SERVER_HOST="${SQL_SERVER_HOST:-localhost,1434}"
SA_PASSWORD="${SQL_SERVER_SA_PASSWORD:-Your_password123}"

apply() {
  local project="$1" database="$2"
  echo "==> Migrating $database ($project)"
  ConnectionStrings__DefaultConnection="Server=${SQL_SERVER_HOST};Database=${database};User Id=sa;Password=${SA_PASSWORD};TrustServerCertificate=True;Encrypt=False" \
    dotnet ef database update \
      --project "$project" \
      --startup-project "$project"
}

apply src/Services/AuthService/src/AuthService.Api.csproj AuthDb
apply src/Services/UserService/src/UserService.Api.csproj UserDb
apply src/Services/ProductService/src/ProductService.Api.csproj ProductDb
apply src/Services/OrderService/src/OrderService.Api.csproj OrderDb
apply src/Services/PaymentService/src/PaymentService.Api.csproj PaymentDb
apply src/Services/NotificationService/src/NotificationService.Api.csproj NotificationDb

echo "All migrations applied."
