const express = require('express');
const { createClient } = require('redis');

const promClient = require('prom-client');
const collectDefaultMetrics = promClient.collectDefaultMetrics;
collectDefaultMetrics({ timeout: 5000 });

const httpRequestDuration = new promClient.Histogram({
  name: 'http_requests_duration_seconds',
  help: 'Duration of HTTP requests in seconds',
  labelNames: ['method', 'route', 'status'],
  buckets: [0.01, 0.05, 0.1, 0.5, 1, 2, 5]
});

const httpRequestsTotal = new promClient.Counter({
  name: 'http_requests_total',
  help: 'Total number of HTTP requests',
  labelNames: ['method', 'route', 'status']
});

const app = express();
app.use(express.json());

app.use((req, res, next) => {
  const end = httpRequestDuration.startTimer();
  res.on('finish', () => {
    const labels = { method: req.method, route: req.route?.path || req.path, status: res.statusCode };
    httpRequestDuration.observe(labels, end());
    httpRequestsTotal.inc(labels);
  });
  next();
});

const redis = createClient({ url: process.env.REDIS_URL });
redis.connect().catch(console.error);

const CART_TTL = 7 * 24 * 60 * 60; // 7 days

app.get('/health', (req, res) => res.json({ service: 'cart', status: 'ok' }));

// POST /api/cart/items - Add item to cart
app.post('/api/cart/items', async (req, res) => {
  const userId = req.headers['x-user-id'];
  if (!userId) return res.status(401).json({ error: 'Unauthorized' });

  const { product_id, variant_id, quantity } = req.body;
  if (!product_id || !variant_id || !quantity) {
    return res.status(422).json({ error: 'Missing required fields' });
  }

  const key = `cart:${userId}`;
  const existing = await redis.hGet(key, variant_id);
  const qty = existing ? JSON.parse(existing).quantity + quantity : quantity;
  await redis.hSet(key, variant_id, JSON.stringify({ product_id, variant_id, quantity: qty, added_at: Date.now() }));
  await redis.expire(key, CART_TTL);

  res.json({ message: 'Item added', quantity: qty });
});

// GET /api/cart - View cart
app.get('/api/cart', async (req, res) => {
  const userId = req.headers['x-user-id'];
  if (!userId) return res.status(401).json({ error: 'Unauthorized' });

  const items = await redis.hGetAll(`cart:${userId}`);
  const entries = Object.values(items).map(v => JSON.parse(v));
  const total = entries.reduce((sum, item) => sum + (item.unit_price || 0) * item.quantity, 0);

  res.json({ items: entries, total, item_count: entries.length });
});

// DELETE /api/cart - Clear cart
app.delete('/api/cart', async (req, res) => {
  const userId = req.headers['x-user-id'];
  if (!userId) return res.status(401).json({ error: 'Unauthorized' });
  await redis.del(`cart:${userId}`);
  res.json({ message: 'Cart cleared' });
});

app.get('/metrics', async (req, res) => {
  res.set('Content-Type', promClient.register.contentType);
  res.end(await promClient.register.metrics());
});

const PORT = process.env.PORT || 3000;
app.listen(PORT, () => console.log(`Cart Service running on port ${PORT}`));
