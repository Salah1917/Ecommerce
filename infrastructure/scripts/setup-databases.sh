#!/bin/bash
set -e

echo "Waiting for SQL Server to be ready..."
until /opt/mssql-tools/bin/sqlcmd -S sqlserver -U sa -P "$SA_PASSWORD" -Q "SELECT 1"; do
  sleep 2
done

echo "Creating databases..."
for db in AuthDb UserDb ProductDb OrderDb PaymentDb; do
  /opt/mssql-tools/bin/sqlcmd -S sqlserver -U sa -P "$SA_PASSWORD" -Q "IF NOT EXISTS (SELECT * FROM sys.databases WHERE name='$db') CREATE DATABASE $db"
  echo "  $db created"
done

echo "Database setup complete."
