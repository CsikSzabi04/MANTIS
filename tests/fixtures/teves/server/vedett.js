import express from 'express';
import { nyitas } from '../lib/kulcs.js';
const r = express.Router();
const beleptet = (req, res, next) => { if (nyitas(req, res)) next(); };
r.post('/vedett', nyitas, (req, res) => res.json({ ok: true }));
r.post('/nyitott', (req, res) => res.json({ ok: true }));
export default r;
export { beleptet };
