const express = require('express');
const cors = require('cors');
const morgan = require('morgan');
const { createProxyMiddleware } = require('http-proxy-middleware');
const { authMiddleware } = require('./middleware/auth');
const { rateLimiter } = require('./middleware/rateLimiter');
const { requestId } = require('./middleware/requestId');

const app = express();

app.use(cors());
app.use(morgan('combined'));
app.use(requestId);
app.use(rateLimiter);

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

const PORT = process.env.PORT || 3000;
app.listen(PORT, () => console.log(`API Gateway running on port ${PORT}`));
