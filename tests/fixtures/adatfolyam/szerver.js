const express = require('express'), fs = require('fs'), path = require('path'), jwt = require('jsonwebtoken'), axios = require('axios');
const { exec, execFile } = require('child_process');
const { MongoClient } = require('mongodb');
const sz = require('./lib/szolgaltatas'), db = require('./lib/db');
const app = express(), GYOKER = path.resolve('feltoltes');
const felhasznalok = new MongoClient(process.env.MONGO_URL).db('x').collection('felhasznalok');

app.get('/termek', async (req, res) => { const szuro = { nev: req.query.nev }; res.json(await sz.listaz(szuro)); });
app.get('/biztos', async (req, res) => { res.json(await sz.biztosan({ nev: req.query.nev })); });
app.get('/szam/:id', async (req, res) => { await db.szamos(req.params.id); await db.rendez(req.query.o); res.end(); });

app.get('/kep', (req, res) => {
  const { nev, meret } = req.query;
  exec(`convert ${nev} -resize 100 ki.png`); // RES: js.command-injection
  execFile('convert', [nev, '-resize', String(meret), 'ki.png']);
  exec('convert ' + sz.tisztit(nev) + ' ki.png');
  res.end();
});
app.get('/fajl', (req, res) => {
  fs.readFile('feltoltes/' + req.query.f, (e, b) => res.end(b)); // RES: js.path-traversal
  fs.readFile(path.join(GYOKER, path.basename(req.query.f)), () => {});
  const teljes = path.resolve(GYOKER, req.query.f);
  if (!teljes.startsWith(GYOKER + path.sep)) return res.sendStatus(400);
  fs.readFile(teljes, () => {});
});
app.get('/fajl2', (req, res) => {
  const ut = path.join(GYOKER, req.query.f);
  res.sendFile(ut); // RES: js.path-traversal
});
app.get('/tovabb', (req, res) => {
  const cel = req.query.cel;
  if (!cel.startsWith('/')) return res.sendStatus(400);
  res.redirect(cel); // RES: js.open-redirect
});
app.get('/tovabb2', (req, res) => { const J = { a: '/a', b: '/b' }; res.redirect(J[req.query.cel] || '/'); });
app.get('/tovabb3', (req, res) => res.redirect('/kereses?q=' + encodeURIComponent(req.query.q)));
app.get('/proxy', async (req, res) => {
  const v = await axios.get(req.query.url); // RES: js.ssrf
  const w = await axios.get('https://api.pelda.hu/v1/' + req.query.id);
  res.json([v.status, w.status]);
});
app.get('/udv', (req, res) => {
  res.send('<h1>Szia ' + req.query.nev + '</h1>'); // RES: js.xss
  res.send({ nev: req.query.nev });
});
app.get('/udv2', (req, res) => {
  const nev = sz.kamuEscape(req.query.nev);
  res.send(`<h1>Szia ${nev}</h1>`); // RES: js.xss
});
app.post('/belepes', async (req, res) => {
  const u = await felhasznalok.findOne({ nev: req.body.nev, jelszo: req.body.jelszo }); // RES: js.nosql
  const u2 = await felhasznalok.findOne({ nev: String(req.body.nev) });
  console.log('belépés', req.body.password); // RES: leak.log
  const token = jwt.sign({ id: u.id }, sz.kulcs); // RES: js.jwt-weak
  const jo = jwt.sign({ id: u2.id }, process.env.JWT_SECRET, { algorithm: 'HS256' });
  res.cookie('session', token); // RES: js.cookie-flags
  res.cookie('session', jo, { httpOnly: true, secure: true, sameSite: 'lax' });
  res.end();
});
function osszefesul(cel, forras) {
  for (const k in forras) {
    if (typeof forras[k] === 'object') { cel[k] = cel[k] || {}; osszefesul(cel[k], forras[k]); }
    else mergeErtek(cel, k, forras[k]);
  }
}
function mergeErtek(c, k, v) { c[k] = v; }
function mergeDeep(cel, forras) {
  for (const k in forras) {
    if (forras[k] && typeof forras[k] === 'object') mergeDeep(cel[k] || (cel[k] = {}), forras[k]);
    else cel[k] = forras[k]; // RES: js.proto-pollution
  }
  return cel;
}
const beallitas = {};
app.post('/beallitas', (req, res) => { mergeDeep(beallitas, req.body); res.json({ ok: true }); });
app.get('/kereso', (req, res) => { const r = new RegExp(req.query.minta); res.json({ ok: r.test('abc') }); }); // RES: js.regex-injection
app.get('/szamol', (req, res) => { res.json({ e: eval(req.query.kif) }); }); // RES: js.eval
app.use((err, req, res, next) => { res.status(500).json({ hiba: err.stack }); }); // RES: leak.response
app.get('/kulcs', (req, res) => { res.json({ k: process.env.STRIPE_SECRET_KEY }); }); // RES: leak.response
app.get('/rendeles/:id', async (req, res) => { res.json(await db.pool.query('SELECT * FROM rendeles WHERE id = $1', [req.params.id])); }); // RES: authz.idor
const EMAIL = /^([a-zA-Z0-9]+\.?)+@pelda\.hu$/; // RES: js.redos
const EMAIL_JO = /^[a-zA-Z0-9.]+@pelda\.hu$/;
app.get('/email', (req, res) => { let s = 'SELECT 1 FROM x WHERE a = '; let q = req.query.q; q = Number(q); s += q; db.pool.query(s); res.json({ a: EMAIL.test('a'), b: EMAIL_JO.test('b') }); });
app.listen(3000, '127.0.0.1');
