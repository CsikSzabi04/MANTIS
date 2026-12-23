import express from 'express';
import { sql } from './db.js';
const r = express.Router();
r.post('/transfer', async (req, res) => {
  const { to, amount } = req.body; // RES: logic.negative-amount
  await sql`select transfer(${req.session.userId}, ${to}, ${0 - amount})`;
  res.end();
});
export default r;
