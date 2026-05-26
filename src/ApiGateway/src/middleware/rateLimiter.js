const { createClient } = require('redis');

const client = createClient({ url: process.env.REDIS_URL });
client.connect().catch(console.error);

async function rateLimiter(req, res, next) {
  const key = req.user?.id || req.ip;
  const limit = req.user?.role === 'admin' ? 500 : req.path.startsWith('/api/auth') ? 30 : 100;
  const window = 60;

  const current = await client.incr(`rate:${key}:${Math.floor(Date.now() / 1000 / window)}`);
  if (current === 1) await client.expire(`rate:${key}`, window);

  res.setHeader('X-RateLimit-Limit', limit);
  res.setHeader('X-RateLimit-Remaining', Math.max(0, limit - current));

  if (current > limit) {
    return res.status(429).json({ error: 'Too many requests' });
  }
  next();
}

module.exports = { rateLimiter };
