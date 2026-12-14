const amqp = require('amqplib');
const { sendEmail } = require('./services/emailService');
const express = require('express');

const promClient = require('prom-client');
promClient.collectDefaultMetrics({ timeout: 5000 });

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

async function start() {
  const conn = await amqp.connect(process.env.RABBITMQ_URL);
  const channel = await conn.createChannel();

  const exchange = 'ecommerce.events';
  await channel.assertExchange(exchange, 'topic', { durable: true });

  const queue = await channel.assertQueue('notification.queue', { durable: true });

  const bindings = [
    'user.registered',
    'order.paid',
    'order.shipped',
    'payment.failed',
    'product.out_of_stock',
  ];

  for (const key of bindings) {
    await channel.bindQueue(queue.queue, exchange, key);
  }

  console.log('Notification Service listening for events...');

  channel.consume(queue.queue, async (msg) => {
    if (!msg) return;

    const event = JSON.parse(msg.content.toString());
    const routingKey = msg.fields.routingKey;

    try {
      switch (routingKey) {
        case 'user.registered':
          await sendEmail(event.email, 'OTP Verification', `Your OTP is: ${event.otp}`);
          break;
        case 'order.paid':
          await sendEmail(event.email, 'Order Confirmed', `Your order #${event.order_id} has been paid.`);
          break;
        case 'order.shipped':
          await sendEmail(event.email, 'Order Shipped', `Tracking: ${event.tracking_number}`);
          break;
        case 'payment.failed':
          await sendEmail(event.email, 'Payment Failed', 'Please retry your payment.');
          break;
        case 'product.out_of_stock':
          await sendEmail(event.email, 'Back in Stock', `${event.product_name} is back!`);
          break;
      }
      channel.ack(msg);
    } catch (err) {
      console.error(`Failed processing ${routingKey}:`, err.message);
      channel.nack(msg, false, false);
    }
  });
}

start().catch(console.error);

const metricsApp = express();
metricsApp.get('/metrics', async (req, res) => {
  res.set('Content-Type', promClient.register.contentType);
  res.end(await promClient.register.metrics());
});
const METRICS_PORT = process.env.METRICS_PORT || 9468;
metricsApp.listen(METRICS_PORT, () => console.log(`Metrics server running on port ${METRICS_PORT}`));
