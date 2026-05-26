const express = require('express');
const multer = require('multer');
const sharp = require('sharp');
const { S3Client, PutObjectCommand, GetObjectCommand } = require('@aws-sdk/client-s3');
const { getSignedUrl } = require('@aws-sdk/s3-request-presigner');
const { v4: uuidv4 } = require('uuid');
const path = require('path');

const app = express();
const upload = multer({
  storage: multer.memoryStorage(),
  limits: { fileSize: 5 * 1024 * 1024 },
  fileFilter: (req, file, cb) => {
    const allowed = ['image/jpeg', 'image/png', 'image/webp'];
    cb(null, allowed.includes(file.mimetype));
  },
});

const s3 = new S3Client({
  endpoint: process.env.MINIO_ENDPOINT,
  region: 'us-east-1',
  credentials: {
    accessKeyId: process.env.MINIO_ACCESS_KEY,
    secretAccessKey: process.env.MINIO_SECRET_KEY,
  },
  forcePathStyle: true,
});

const BUCKET = 'products';

app.post('/api/media/upload', upload.single('file'), async (req, res) => {
  if (!req.file) return res.status(400).json({ error: 'No file provided' });

  const id = uuidv4();
  const ext = path.extname(req.file.originalname);
  const key = `products/${id}${ext}`;

  const thumbnail = await sharp(req.file.buffer).resize(300, 300).webp().toBuffer();
  const medium = await sharp(req.file.buffer).resize(800, 800).webp().toBuffer();

  await Promise.all([
    s3.send(new PutObjectCommand({ Bucket: BUCKET, Key: key, Body: req.file.buffer })),
    s3.send(new PutObjectCommand({ Bucket: BUCKET, Key: `products/${id}_thumb.webp`, Body: thumbnail })),
    s3.send(new PutObjectCommand({ Bucket: BUCKET, Key: `products/${id}_medium.webp`, Body: medium })),
  ]);

  res.status(201).json({
    original_url: `/${BUCKET}/${key}`,
    thumbnail_url: `/${BUCKET}/products/${id}_thumb.webp`,
    medium_url: `/${BUCKET}/products/${id}_medium.webp`,
  });
});

app.get('/api/media/signed-url', async (req, res) => {
  const { key } = req.query;
  if (!key) return res.status(400).json({ error: 'Key required' });

  try {
    const command = new GetObjectCommand({ Bucket: BUCKET, Key: key });
    const url = await getSignedUrl(s3, command, { expiresIn: 3600 });
    res.json({ url });
  } catch {
    res.status(404).json({ error: 'Key not found' });
  }
});

app.get('/health', (req, res) => res.json({ service: 'media', status: 'ok' }));

const PORT = process.env.PORT || 3000;
app.listen(PORT, () => console.log(`Media Service running on port ${PORT}`));
