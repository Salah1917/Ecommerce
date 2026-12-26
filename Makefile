# E-Commerce Platform — local Docker Compose helpers
# Requires: Docker with Compose v2 and GNU make (or Git Bash make on Windows).

COMPOSE ?= docker compose
SERVICE ?=

.PHONY: help up up-monitoring migrate seed-db seed down reset logs ps monitoring-urls config

help: ## Show available targets
	@echo "up               Build and start the full dev stack"
	@echo "up-monitoring    Start the stack + monitoring overlay"
	@echo "migrate          Apply EF Core migrations (tools profile)"
	@echo "seed-db          Seed demo identities (tools profile)"
	@echo "seed             Seed demo identities + catalog via gateway"
	@echo "down             Stop and remove containers"
	@echo "reset            down -v + fresh up --build (destroys data)"
	@echo "logs             Follow logs (SERVICE=auth-service to filter)"
	@echo "ps               List containers"
	@echo "monitoring-urls  Print monitoring/UI URLs"
	@echo "config           Validate and print the merged Compose config"

up:
	$(COMPOSE) up -d --build

up-monitoring:
	$(COMPOSE) -f docker-compose.yml -f docker-compose.monitoring.yml up -d --build

migrate:
	$(COMPOSE) --profile tools run --rm migrate

seed-db:
	$(COMPOSE) --profile tools run --rm seed-db

seed: seed-db
	bash scripts/seed.sh

down:
	$(COMPOSE) down

reset:
	$(COMPOSE) down -v
	$(COMPOSE) up -d --build

logs:
	$(COMPOSE) logs -f --tail=100 $(SERVICE)

ps:
	$(COMPOSE) ps

monitoring-urls:
	@echo "Gateway:        http://localhost:3000"
	@echo "Prometheus:     http://localhost:9090"
	@echo "Alertmanager:   http://localhost:9093"
	@echo "Grafana:        http://localhost:3001 (admin / admin by default)"
	@echo "Jaeger UI:      http://localhost:16686"
	@echo "Loki:           http://localhost:3100"
	@echo "RabbitMQ UI:    http://localhost:15672 (guest / guest)"
	@echo "MinIO Console:  http://localhost:9001 (minioadmin / minioadmin)"
	@echo "MailHog UI:     http://localhost:8025"
	@echo "Elasticsearch:  http://localhost:9200"

config:
	$(COMPOSE) config
