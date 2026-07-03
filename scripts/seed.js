// ============================================================
// E-Commerce Platform — Elasticsearch Seed Script
// Run: node scripts/seed.js
// Indexes products into Elasticsearch for full-text search
// ============================================================

const { Client } = require('@elastic/elasticsearch');

const es = new Client({
  node: process.env.ES_URL || 'http://elasticsearch:9200',
});

const products = [
  // ── Smartphones ──
  {
    id: '1',
    name: 'iPhone 15 Pro',
    slug: 'iphone-15-pro',
    description: 'Apple iPhone 15 Pro with A17 Pro chip, 48MP camera system, and titanium design.',
    category: 'Smartphones',
    category_slug: 'smartphones',
    price: 999.00,
    image_url: null,
    variants: [
      { sku: 'IP15P-BLK-256', color: 'Black', price: 999.00, stock: 25 },
      { sku: 'IP15P-NAT-256', color: 'Natural Titanium', price: 999.00, stock: 15 },
      { sku: 'IP15P-BLK-512', color: 'Black', price: 1199.00, stock: 10 },
    ],
    created_at: new Date().toISOString(),
  },
  {
    id: '2',
    name: 'Samsung Galaxy S24',
    slug: 'samsung-galaxy-s24',
    description: 'Samsung Galaxy S24 with Galaxy AI, 50MP camera, and dynamic AMOLED display.',
    category: 'Smartphones',
    category_slug: 'smartphones',
    price: 799.99,
    image_url: null,
    variants: [
      { sku: 'S24-PHC-128', color: 'Phantom Black', price: 799.99, stock: 30 },
      { sku: 'S24-PHC-256', color: 'Phantom Black', price: 859.99, stock: 20 },
    ],
    created_at: new Date().toISOString(),
  },
  {
    id: '3',
    name: 'Google Pixel 8',
    slug: 'google-pixel-8',
    description: 'Google Pixel 8 with Tensor G3, Magic Editor, and 7 years of OS updates.',
    category: 'Smartphones',
    category_slug: 'smartphones',
    price: 699.00,
    image_url: null,
    variants: [],
    created_at: new Date().toISOString(),
  },

  // ── Laptops ──
  {
    id: '4',
    name: 'MacBook Pro 14"',
    slug: 'macbook-pro-14',
    description: 'Apple MacBook Pro 14-inch with M3 Pro chip, 18GB RAM, 512GB SSD.',
    category: 'Laptops',
    category_slug: 'laptops',
    price: 1999.00,
    image_url: null,
    variants: [
      { sku: 'MBP14-SLV-18', color: 'Silver', price: 1999.00, stock: 8 },
      { sku: 'MBP14-SPC-18', color: 'Space Gray', price: 1999.00, stock: 12 },
    ],
    created_at: new Date().toISOString(),
  },
  {
    id: '5',
    name: 'Dell XPS 15',
    slug: 'dell-xps-15',
    description: 'Dell XPS 15 with Intel Core i7, 16GB RAM, 512GB SSD, OLED display.',
    category: 'Laptops',
    category_slug: 'laptops',
    price: 1799.99,
    image_url: null,
    variants: [],
    created_at: new Date().toISOString(),
  },

  // ── Headphones ──
  {
    id: '6',
    name: 'AirPods Pro 2',
    slug: 'airpods-pro-2',
    description: 'Apple AirPods Pro 2nd generation with USB-C, Adaptive Audio, and dust resistance.',
    category: 'Headphones',
    category_slug: 'headphones',
    price: 249.00,
    image_url: null,
    variants: [],
    created_at: new Date().toISOString(),
  },
  {
    id: '7',
    name: 'Sony WH-1000XM5',
    slug: 'sony-wh-1000xm5',
    description: 'Sony WH-1000XM5 wireless noise-cancelling headphones with 30-hour battery.',
    category: 'Headphones',
    category_slug: 'headphones',
    price: 349.99,
    image_url: null,
    variants: [],
    created_at: new Date().toISOString(),
  },

  // ── Clothing: Men ──
  {
    id: '8',
    name: 'Classic Oxford Shirt',
    slug: 'classic-oxford-shirt',
    description: 'Premium cotton Oxford shirt in white. Perfect for business casual.',
    category: "Men's Clothing",
    category_slug: 'mens-clothing',
    price: 89.99,
    image_url: null,
    variants: [
      { sku: 'OXF-WHT-S', size: 'S', color: 'White', price: 89.99, stock: 40 },
      { sku: 'OXF-WHT-M', size: 'M', color: 'White', price: 89.99, stock: 60 },
      { sku: 'OXF-WHT-L', size: 'L', color: 'White', price: 89.99, stock: 50 },
      { sku: 'OXF-WHT-XL', size: 'XL', color: 'White', price: 89.99, stock: 30 },
    ],
    created_at: new Date().toISOString(),
  },
  {
    id: '9',
    name: 'Slim Fit Chinos',
    slug: 'slim-fit-chinos',
    description: 'Stretch cotton chino pants in khaki. Comfortable and stylish.',
    category: "Men's Clothing",
    category_slug: 'mens-clothing',
    price: 69.99,
    image_url: null,
    variants: [
      { sku: 'CHN-KHK-30', size: '30', color: 'Khaki', price: 69.99, stock: 35 },
      { sku: 'CHN-KHK-32', size: '32', color: 'Khaki', price: 69.99, stock: 45 },
      { sku: 'CHN-KHK-34', size: '34', color: 'Khaki', price: 69.99, stock: 25 },
    ],
    created_at: new Date().toISOString(),
  },

  // ── Clothing: Women ──
  {
    id: '10',
    name: 'Linen Blend Dress',
    slug: 'linen-blend-dress',
    description: 'Lightweight linen blend dress in navy blue. Perfect for summer.',
    category: "Women's Clothing",
    category_slug: 'womens-clothing',
    price: 129.00,
    image_url: null,
    variants: [
      { sku: 'LIN-DRS-S', size: 'S', color: 'Navy', price: 129.00, stock: 20 },
      { sku: 'LIN-DRS-M', size: 'M', color: 'Navy', price: 129.00, stock: 30 },
      { sku: 'LIN-DRS-L', size: 'L', color: 'Navy', price: 129.00, stock: 15 },
    ],
    created_at: new Date().toISOString(),
  },
  {
    id: '11',
    name: 'Cashmere Cardigan',
    slug: 'cashmere-cardigan',
    description: 'Luxurious 100% cashmere cardigan in camel. Timeless elegance.',
    category: "Women's Clothing",
    category_slug: 'womens-clothing',
    price: 199.00,
    image_url: null,
    variants: [
      { sku: 'CAR-CML-S', size: 'S', color: 'Camel', price: 199.00, stock: 10 },
      { sku: 'CAR-CML-M', size: 'M', color: 'Camel', price: 199.00, stock: 15 },
      { sku: 'CAR-CML-L', size: 'L', color: 'Camel', price: 199.00, stock: 8 },
    ],
    created_at: new Date().toISOString(),
  },

  // ── Books ──
  {
    id: '12',
    name: 'Clean Code',
    slug: 'clean-code',
    description: 'Robert C. Martin\'s Clean Code: A Handbook of Agile Software Craftsmanship.',
    category: 'Books',
    category_slug: 'books',
    price: 45.00,
    image_url: null,
    variants: [],
    created_at: new Date().toISOString(),
  },
  {
    id: '13',
    name: 'Designing Data-Intensive Applications',
    slug: 'designing-data-intensive-apps',
    description: 'Martin Kleppmann\'s guide to reliable, scalable, and maintainable systems.',
    category: 'Books',
    category_slug: 'books',
    price: 42.00,
    image_url: null,
    variants: [],
    created_at: new Date().toISOString(),
  },

  // ── Sports ──
  {
    id: '14',
    name: 'Premium Yoga Mat',
    slug: 'premium-yoga-mat',
    description: 'Extra thick 6mm non-slip yoga mat with carrying strap. Eco-friendly TPE material.',
    category: 'Sports',
    category_slug: 'sports',
    price: 39.99,
    image_url: null,
    variants: [],
    created_at: new Date().toISOString(),
  },
  {
    id: '15',
    name: 'Resistance Bands Set',
    slug: 'resistance-bands-set',
    description: 'Set of 5 resistance bands with different strengths. Includes carrying bag and guide.',
    category: 'Sports',
    category_slug: 'sports',
    price: 24.99,
    image_url: null,
    variants: [],
    created_at: new Date().toISOString(),
  },

  // ── Home & Garden ──
  {
    id: '16',
    name: 'Ceramic Plant Pot Set',
    slug: 'ceramic-plant-pot-set',
    description: 'Set of 3 minimalist ceramic plant pots in matte white, terracotta, and sage.',
    category: 'Home & Garden',
    category_slug: 'home-garden',
    price: 49.99,
    image_url: null,
    variants: [],
    created_at: new Date().toISOString(),
  },
  {
    id: '17',
    name: 'Scented Candle Collection',
    slug: 'scented-candle-collection',
    description: 'Set of 4 hand-poured soy wax candles: Vanilla, Lavender, Sandalwood, Fresh Linen.',
    category: 'Home & Garden',
    category_slug: 'home-garden',
    price: 35.00,
    image_url: null,
    variants: [],
    created_at: new Date().toISOString(),
  },
];

async function seed() {
  const index = 'products';

  // Check if index exists — delete and recreate for a clean slate
  const exists = await es.indices.exists({ index });
  if (exists) {
    console.log(`Deleting existing index "${index}"...`);
    await es.indices.delete({ index });
  }

  console.log(`Creating index "${index}"...`);
  await es.indices.create({
    index,
    body: {
      settings: {
        analysis: {
          analyzer: {
            autocomplete: {
              tokenizer: 'autocomplete',
              filter: ['lowercase'],
            },
          },
          tokenizer: {
            autocomplete: {
              type: 'edge_ngram',
              min_gram: 2,
              max_gram: 20,
              token_chars: ['letter', 'digit'],
            },
          },
        },
      },
      mappings: {
        properties: {
          name: { type: 'text', analyzer: 'autocomplete', search_analyzer: 'standard' },
          slug: { type: 'keyword' },
          description: { type: 'text' },
          category: { type: 'keyword' },
          category_slug: { type: 'keyword' },
          price: { type: 'float' },
          image_url: { type: 'keyword', index: false },
          variants: {
            properties: {
              sku: { type: 'keyword' },
              size: { type: 'keyword' },
              color: { type: 'keyword' },
              price: { type: 'float' },
              stock: { type: 'integer' },
            },
          },
          created_at: { type: 'date' },
        },
      },
    },
  });

  // Index all products
  const body = products.flatMap((product) => [
    { index: { _index: index, _id: product.id } },
    product,
  ]);

  const { errors, items } = await es.bulk({ refresh: true, body });

  if (errors) {
    const errored = items.filter((i) => i.index?.error);
    console.error(`❌ ${errored.length} products failed to index:`, errored.map((i) => i.index.error));
    process.exit(1);
  }

  console.log(`✅ Indexed ${products.length} products into Elasticsearch.`);
  console.log('   Try: curl http://localhost:9200/products/_search?q=iphone');
}

seed().catch((err) => {
  console.error('❌ Seed failed:', err.message);
  process.exit(1);
});
