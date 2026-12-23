const db = new Map();
export function korlat(req, res, next) { // rate limit
  const k = req.apiKeyMask || req.ip;
  const n = (db.get(k) || 0) + 1; db.set(k, n);
  if (n > 60) return res.status(429).end();
  next();
}
