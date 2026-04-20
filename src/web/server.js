import express from 'express';
import compression from 'compression';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const dist = path.join(__dirname, 'dist');
const port = Number(process.env.PORT) || 8080;

const app = express();
app.use(compression());
app.disable('x-powered-by');

// Runtime config so the same image works across environments.
app.get('/config.json', (_req, res) => {
  res.set('Cache-Control', 'no-store');
  res.json({
    apiBaseUrl: process.env.API_BASE_URL ?? ''
  });
});

app.use(express.static(dist, {
  maxAge: '1y',
  setHeaders(res, filePath) {
    if (filePath.endsWith('index.html')) {
      res.setHeader('Cache-Control', 'no-store');
    }
  }
}));

// SPA fallback
app.get('*', (_req, res) => {
  res.sendFile(path.join(dist, 'index.html'));
});

app.listen(port, () => {
  console.log(`web listening on :${port} (apiBaseUrl=${process.env.API_BASE_URL ?? '(unset)'})`);
});
