module.exports = {
  auth: process.env.AUTH_SERVICE_URL || 'http://auth-service:80',
  user: process.env.USER_SERVICE_URL || 'http://user-service:80',
  product: process.env.PRODUCT_SERVICE_URL || 'http://product-service:80',
  cart: process.env.CART_SERVICE_URL || 'http://cart-service:3000',
  order: process.env.ORDER_SERVICE_URL || 'http://order-service:80',
  payment: process.env.PAYMENT_SERVICE_URL || 'http://payment-service:80',
  search: process.env.SEARCH_SERVICE_URL || 'http://search-service:3000',
  media: process.env.MEDIA_SERVICE_URL || 'http://media-service:3000',
};
