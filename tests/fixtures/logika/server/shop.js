import express from 'express';
import Stripe from 'stripe';
import { db, User, Item } from './db.js';
const stripe = new Stripe(process.env.STRIPE_KEY), app = express();
app.post('/pay', async (req, res) => {
  const { amount, itemId } = req.body;
  await stripe.paymentIntents.create({ amount, currency: 'huf' }); // RES: logic.client-price
  const item = await Item.findById(itemId);
  await stripe.paymentIntents.create({ amount: item.price, currency: 'huf' });
  res.end();
});
app.post('/user', async (req, res) => {
  await User.create(req.body); // RES: logic.mass-assign
  const { nev, email } = req.body;
  await User.create({ nev, email });
  await User.create({ nev: req.body.nev });
  await User.update({ ...req.body, id: 1 }); // RES: logic.mass-assign
  res.end();
});
app.post('/spend', async (req, res) => {
  const user = await User.findById(req.session.userId);
  await db.users.update({ where: { id: user.id }, data: { balance: user.balance - 10 } }); // RES: logic.race
  await db.users.update({ where: { id: user.id }, data: { balance: { decrement: 10 } } });
  res.end();
});
app.post('/login', async (req, res) => { res.end(); }); // RES: logic.no-rate-limit
app.set('trust proxy', true); // RES: logic.trust-proxy
app.listen(3000);
