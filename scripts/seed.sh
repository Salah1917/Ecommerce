#!/usr/bin/env bash
# Seeds the demo catalog through the admin API (via the gateway) so
# ProductService publishes ProductCreated events and SearchService
# indexes the products — no direct database/Elasticsearch writes.
#
# Prerequisites:
#   1. Stack up with migrations applied (scripts/migrate-databases.sh)
#   2. Demo identities seeded (scripts/seed.sql):
#        admin@example.com    / Admin123!
#        customer@example.com / Customer123!
#
# Requires: curl (JSON parsed with grep/sed; no jq dependency).
# Idempotent: existing categories (by slug) and products (by slug) are
# detected and skipped.
#
# Overrides: BASE_URL, SEED_ADMIN_EMAIL, SEED_ADMIN_PASSWORD
set -euo pipefail

BASE_URL="${BASE_URL:-http://localhost:3000}"
ADMIN_EMAIL="${SEED_ADMIN_EMAIL:-admin@example.com}"
ADMIN_PASSWORD="${SEED_ADMIN_PASSWORD:-Admin123!}"

json_field() {
  # $1 = field name; reads JSON from stdin, prints first string value.
  grep -o "\"$1\":\"[^\"]*\"" | head -n1 | cut -d'"' -f4
}

echo "Logging in as $ADMIN_EMAIL via $BASE_URL ..."
TOKEN=""
for attempt in 1 2 3 4 5 6 7 8 9 10 11 12; do
  TOKEN="$(curl -fsS -X POST "$BASE_URL/api/auth/login" \
    -H 'Content-Type: application/json' \
    -d "{\"email\":\"$ADMIN_EMAIL\",\"password\":\"$ADMIN_PASSWORD\"}" 2>/dev/null \
    | json_field access_token || true)"
  [ -n "${TOKEN:-}" ] && break
  echo "  gateway/auth not ready yet (attempt $attempt), waiting 5s..."
  sleep 5
done
if [ -z "${TOKEN:-}" ]; then
  echo "ERROR: admin login failed (did you run the SQL seed / migrations first?)" >&2
  exit 1
fi

auth=(-H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json')

category_id() {
  # $1 = slug, $2 = display name; prints category id (creates if missing).
  local slug="$1" name="$2" id=""
  id="$(curl -fsS "$BASE_URL/api/categories" \
    | grep -o "\"id\":\"[^\"]*\",\"name\":\"[^\"]*\",\"slug\":\"$slug\"" \
    | head -n1 | cut -d'"' -f4 || true)"
  if [ -z "$id" ]; then
    id="$(curl -fsS -X POST "$BASE_URL/api/admin/categories" "${auth[@]}" \
      -d "{\"name\":\"$name\",\"slug\":\"$slug\",\"sort_order\":0}" \
      | json_field id)"
    echo "Created category $slug ($id)"
  fi
  printf '%s' "$id"
}

product() {
  # $1 name, $2 slug, $3 category id, $4 price, $5 description,
  # $6 variants JSON, $7 tags JSON
  local name="$1" slug="$2" cat="$3" price="$4" desc="$5" variants="$6" tags="$7" id=""
  id="$(curl -fsS "$BASE_URL/api/products?per_page=100" \
    | grep -o "\"id\":\"[^\"]*\",\"name\":\"$name\",\"slug\":\"$slug\"" \
    | head -n1 | cut -d'"' -f4 || true)"
  if [ -n "$id" ]; then
    echo "Product $slug already exists ($id), skipping"
    return
  fi
  id="$(curl -fsS -X POST "$BASE_URL/api/admin/products" "${auth[@]}" \
    -d "{\"name\":\"$name\",\"description\":\"$desc\",\"price\":$price,\"category_id\":\"$cat\",\"variants\":$variants,\"images\":[],\"tags\":$tags}" \
    | json_field id)"
  curl -fsS -X POST "$BASE_URL/api/admin/products/$id/publish" "${auth[@]}" -d '' >/dev/null
  echo "Created + published $slug ($id)"
}

SMARTPHONES="$(category_id smartphones Smartphones)"
LAPTOPS="$(category_id laptops Laptops)"
AUDIO="$(category_id audio Audio)"

product "iPhone 15 Pro" "iphone-15-pro" "$SMARTPHONES" 999 \
  "Apple iPhone 15 Pro with A17 Pro chip, 48MP camera system, and titanium design." \
  '[{"sku":"IP15P-BLK-256","color":"Black","price":999,"stock":25},{"sku":"IP15P-NAT-256","color":"Natural Titanium","price":999,"stock":15},{"sku":"IP15P-BLK-512","color":"Black","price":1199,"stock":10}]' \
  '["apple","iphone","smartphone"]'

product "Samsung Galaxy S24" "samsung-galaxy-s24" "$SMARTPHONES" 799 \
  "Samsung Galaxy S24 with Galaxy AI, 50MP camera, and dynamic AMOLED display." \
  '[{"sku":"S24-PHC-128","color":"Phantom Black","price":799,"stock":30},{"sku":"S24-PHC-256","color":"Phantom Black","price":859,"stock":20}]' \
  '["samsung","galaxy","smartphone"]'

product "MacBook Air M3" "macbook-air-m3" "$LAPTOPS" 1099 \
  "Apple MacBook Air with M3 chip, 13.6-inch Liquid Retina display, and up to 18 hours of battery life." \
  '[{"sku":"MBA3-13-256","color":"Midnight","price":1099,"stock":12},{"sku":"MBA3-13-512","color":"Starlight","price":1299,"stock":8}]' \
  '["apple","macbook","laptop"]'

product "Sony WH-1000XM5" "sony-wh-1000xm5" "$AUDIO" 399 \
  "Sony WH-1000XM5 wireless noise-cancelling headphones with industry-leading ANC and 30-hour battery." \
  '[{"sku":"WH1000XM5-BLK","color":"Black","price":399,"stock":40}]' \
  '["sony","headphones","audio"]'

echo "Catalog seed complete. Search indexes update asynchronously via events."
