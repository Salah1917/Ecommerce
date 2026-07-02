const express = require('express');
const cors = require('cors');
const morgan = require('morgan');
const { createProxyMiddleware } = require('http-proxy-middleware');
const { authMiddleware } = require('./middleware/auth');
const { rateLimiter } = require('./middleware/rateLimiter');
const { requestId } = require('./middleware/requestId');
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

app.use(cors());
app.use(morgan('combined'));
app.use(requestId);
app.use(rateLimiter);

app.use((req, res, next) => {
  const end = httpRequestDuration.startTimer();
  res.on('finish', () => {
    const labels = { method: req.method, route: req.route?.path || req.path, status: res.statusCode };
    httpRequestDuration.observe(labels, end());
    httpRequestsTotal.inc(labels);
  });
  next();
});

const routes = {
  '/api/auth': { target: 'http://auth-service:80', public: true },
  '/api/users': { target: 'http://user-service:80', public: false },
  '/api/products': { target: 'http://product-service:80', public: true },
  '/api/cart': { target: 'http://cart-service:3000', public: false },
  '/api/orders': { target: 'http://order-service:80', public: false },
  '/api/payments': { target: 'http://payment-service:80', public: true },
  '/api/search': { target: 'http://search-service:3000', public: true },
  '/api/media': { target: 'http://media-service:3000', public: true },
  '/api/admin': { target: 'http://user-service:80', public: false },
};

Object.entries(routes).forEach(([path, config]) => {
  const middlewares = config.public ? [] : [authMiddleware];
  app.use(path, ...middlewares, createProxyMiddleware({
    target: config.target,
    changeOrigin: true,
    proxyTimeout: 30000,
    on: {
      proxyReq: (proxyReq, req) => {
        proxyReq.setHeader('X-Request-Id', req.requestId);
      },
    },
  }));
});

app.get('/health', (req, res) => {
  res.json({ gateway: 'ok', timestamp: new Date().toISOString() });
});

app.get('/metrics', async (req, res) => {
  res.set('Content-Type', promClient.register.contentType);
  res.end(await promClient.register.metrics());
});

const PORT = process.env.PORT || 3000;
app.listen(PORT, () => console.log(`API Gateway running on port ${PORT}`));
