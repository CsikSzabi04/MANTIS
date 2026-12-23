import { timingSafeEqual } from 'node:crypto';
export function nyitas(req, res) {
  res.setHeader('Access-Control-Allow-Origin', '*');
  res.setHeader('Access-Control-Allow-Headers', 'Authorization, Content-Type');
  const k = Buffer.from(String(req.headers.authorization || '').padEnd(64).slice(0, 64)), jo = Buffer.from(String(process.env.SAJAT_API_KEY).padEnd(64).slice(0, 64));
  if (!timingSafeEqual(k, jo)) { res.status(401).json({ error: 'nincs jogod' }); return null; }
  return k;
}
