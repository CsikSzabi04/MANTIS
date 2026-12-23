import Stripe from 'stripe';
const stripe = new Stripe(process.env.STRIPE_KEY);
export default async function handler(req, res) {
  const e = stripe.webhooks.constructEvent(req.rawBody, req.headers['stripe-signature'], process.env.STRIPE_WH);
  res.end(e.type);
}
