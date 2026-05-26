const amqp = require('amqplib');
const { sendEmail } = require('./services/emailService');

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
