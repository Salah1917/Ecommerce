const express = require('express');
const { Client } = require('@elastic/elasticsearch');
const amqp = require('amqplib');

const app = express();
app.use(express.json());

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

const PORT = process.env.PORT || 3000;
app.listen(PORT, async () => {
  console.log(`Search Service running on port ${PORT}`);
  await startConsumer().catch(console.error);
});
