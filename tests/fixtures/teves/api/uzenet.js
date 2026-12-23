import { nyitas } from '../lib/kulcs.js';
export default async function handler(req, res) {
  const k = nyitas(req, res); if (!k) return;
  if (req.method === 'POST') res.status(200).json({ ok: true });
}
