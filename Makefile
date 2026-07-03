# Start all services
up:
	docker compose up -d

# Start with monitoring
up-monitoring:
	docker compose -f docker-compose.yml -f docker-compose.monitoring.yml up -d

# Stop all
down:
	docker compose down

# Rebuild and start
rebuild:
	docker compose build
	docker compose up -d

# Tail logs
logs:
	docker compose logs -f

# List running services
ps:
	docker compose ps

# Seed databases
seed:
	@echo "Seeding SQL Server..."
	docker compose exec sqlserver /opt/mssql-tools/bin/sqlcmd -S localhost -U sa -P $$(grep SQL_SERVER_SA_PASSWORD .env | cut -d= -f2) -d EcommerceDb -i /scripts/seed.sql
	@echo "Seeding Elasticsearch..."
	docker compose exec search-service node /app/scripts/seed.js

# Full clean restart
reset: down
	docker compose down -v
	docker compose up -d

# Monitoring URLs
monitoring-urls:
	@echo "Prometheus: http://localhost:${PROMETHEUS_PORT:-9090}"
	@echo "Grafana:    http://localhost:${GRAFANA_PORT:-3001} (admin:admin)"
	@echo "RabbitMQ:   http://localhost:15672 (guest:guest)"
	@echo "MinIO:      http://localhost:9001 (minioadmin:minioadmin)"

metrics-build:  ## Rebuild all service images with Prometheus metrics support
	docker compose build
	docker compose up -d
	@echo "Metrics available at:"
	@echo "  Gateway:      http://localhost:3000/metrics"
	@echo "  Auth:         http://localhost:5001/metrics"
	@echo "  User:         http://localhost:5002/metrics"
	@echo "  Product:      http://localhost:5003/metrics"
	@echo "  Order:        http://localhost:5004/metrics"
	@echo "  Payment:      http://localhost:5005/metrics"
	@echo "  Cart:         http://localhost:5006/metrics"
	@echo "  Search:       http://localhost:5007/metrics"
	@echo "  Media:        http://localhost:5008/metrics"
	@echo "  Notification: http://localhost:9468/metrics"