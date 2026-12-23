import express from 'express';
const app = express(); const n = new Map();
app.set('trust proxy', true);
app.use((req, res, next) => { const k = req.ip; n.set(k, (n.get(k) || 0) + 1); return n.get(k) > 60 ? res.status(429).end() : next(); }); // rate limit
app.listen(3000);
