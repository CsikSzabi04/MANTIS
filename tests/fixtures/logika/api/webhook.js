export default async function handler(req, res) { // RES: logic.webhook-unsigned
  if (req.body.type === 'paid') console.log('jóváírás', req.body.id);
  res.end();
}
