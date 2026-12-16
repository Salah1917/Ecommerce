const express = require('express');
const { Client } = require('@elastic/elasticsearch');
const amqp = require('amqplib');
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

const es = new Client({ node: process.env.ES_URL || 'http://elasticsearch:9200' });

// Search endpoint
app.get('/api/search', async (req, res) => {
  const { q, category, min_price, max_price, sort, page = 1, per_page = 20 } = req.query;

  const must = [];

  if (q) {
    must.push({
      multi_match: {
        query: q,
        fields: ['name^3', 'description', 'category'],
        fuzziness: 'AUTO',
      },
    });
  }

  if (category) must.push({ term: { category } });
  if (min_price) must.push({ range: { price: { gte: parseFloat(min_price) } } });
  if (max_price) must.push({ range: { price: { lte: parseFloat(max_price) } } });

  const sortOpt = sort === 'price_asc' ? [{ price: 'asc' }]
    : sort === 'price_desc' ? [{ price: 'desc' }]
    : [{ _score: 'desc' }];

  const result = await es.search({
    index: 'products',
    from: (page - 1) * per_page,
    size: parseInt(per_page),
    query: { bool: { must } },
    sort: sortOpt,
  });

  res.json({
    results: result.hits.hits.map(h => h._source),
    total: result.hits.total.value,
    page: parseInt(page),
  });
});

// Suggest endpoint
app.get('/api/search/suggest', async (req, res) => {
  const { q } = req.query;
  if (!q) return res.json({ suggestions: [] });

  const result = await es.search({
    index: 'products',
    size: 5,
    _source: ['name'],
    query: { match_phrase_prefix: { name: q } },
  });

  res.json({ suggestions: result.hits.hits.map(h => h._source.name) });
});

app.get('/health', (req, res) => res.json({ service: 'search', status: 'ok' }));

// Event consumer for index sync
async function startConsumer() {
  const conn = await amqp.connect(process.env.RABBITMQ_URL);
  const channel = await conn.createChannel();
  const exchange = 'ecommerce.events';
  await channel.assertExchange(exchange, 'topic', { durable: true });
  const queue = await channel.assertQueue('search.index', { durable: true });

  await channel.bindQueue(queue.queue, exchange, 'product.created');
  await channel.bindQueue(queue.queue, exchange, 'product.updated');
  await channel.bindQueue(queue.queue, exchange, 'product.deleted');

  channel.consume(queue.queue, async (msg) => {
    if (!msg) return;
    const event = JSON.parse(msg.content.toString());

    try {
      if (msg.fields.routingKey === 'product.deleted') {
        await es.delete({ index: 'products', id: event.id });
      } else {
        await es.index({ index: 'products', id: event.id, body: event, refresh: 'wait_for' });
      }
      channel.ack(msg);
    } catch (err) {
      console.error('Index sync error:', err.message);
      channel.nack(msg, false, false);
    }
  });
}

app.get('/metrics', async (req, res) => {
  res.set('Content-Type', promClient.register.contentType);
  res.end(await promClient.register.metrics());
});

const PORT = process.env.PORT || 3000;
app.listen(PORT, async () => {
  console.log(`Search Service running on port ${PORT}`);
  await startConsumer().catch(console.error);
});
