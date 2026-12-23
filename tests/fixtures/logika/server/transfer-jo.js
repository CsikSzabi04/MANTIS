import express from 'express';
import { sql } from './db.js';
const r = express.Router();
r.post('/transfer2', async (req, res) => {
  const { to, amount } = req.body;
  if (!Number.isInteger(amount) || amount <= 0) return res.status(400).end();
  await sql`select transfer(${req.session.userId}, ${to}, ${0 - amount})`;
  res.end();
});
export default r;
