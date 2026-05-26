module.exports = {
  rabbitmqUrl: process.env.RABBITMQ_URL || 'amqp://guest:guest@rabbitmq:5672',
  exchange: 'ecommerce.events',
  retryLimit: 3,
  dlqSuffix: '.dlq',
};
