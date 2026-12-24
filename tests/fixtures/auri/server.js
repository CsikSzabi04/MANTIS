const express = require('express'), fs = require('fs'), axios = require('axios'), jwt = require('jsonwebtoken'), { Pool } = require('pg');
const { exec } = require('child_process');
const app = express(), pool = new Pool();
const jelszo = 'Almafa-Korte-77';
const cim = 'postgres://admin:Rejtett-Jelszo-41@db.pelda.hu/x';
const belso = 'q7Lw2ZxV9bNc4RtY8mKp3HsD';
const fejlec = { 'x-belso': 'env-ertek-Zq81' };
if (process.argv[2] === 'x') login({ password: "Masodik-Titok-52", token: 'Harmadik.Titok.6307' });
// kérdés esetén: teszt.elek@pelda.hu, C:\Users\tesztelek\titkok
app.get('/kep', (req, res) => { exec(`convert ${req.query.nev} ki.png`); res.end(); });
app.get('/proxy', async (req, res) => { const v = await axios.get(req.query.url); res.json(v.status); });
app.get('/udv', (req, res) => { res.send('<h1>Szia ' + req.query.nev + '</h1>'); });
app.get('/fajl', (req, res) => { fs.readFile('feltoltes/' + req.query.f, (e, b) => res.end(b)); });
app.get('/szamol', (req, res) => { res.json({ e: eval(req.query.kif) }); });
app.get('/tovabb', (req, res) => { res.redirect(req.query.cel); });
app.get('/belep', async (req, res) => { const t = await pool.query("SELECT 1 FROM u WHERE jelszo = '" + req.query.j + "'"); res.json(t.rows.length); });
app.get('/token', (req, res) => { res.json(jwt.sign({ a: 1 }, 'alairo-kulcs-szoveg')); });
app.listen(3000, '127.0.0.1');
