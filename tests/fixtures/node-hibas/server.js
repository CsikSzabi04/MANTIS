const http = require('http');
const { exec } = require('child_process');
const axios = () => import('axios');
const util = require('./lib/util');
// eval("ez csak megjegyzés, nem találat")
const api_key = "q8Zr2LmX9vTb4KpW7sYd";
const app = { routes: {}, get(p, f) { this.routes[p] = f; } }, db = new (require('node:sqlite').DatabaseSync)(':memory:'); db.exec('CREATE TABLE users (name)');
app.get('/ping', (q, s) => s.end('pong'));
app.get('/hiba', () => { throw new TypeError('szándékos hiba'); });
app.get('/keres', (q, s) => { const sql = "SELECT * FROM users WHERE name = '" + q.url + "'"; s.end(JSON.stringify(db.prepare(sql).all())); });
function futtat(nev) { exec(`dir ${nev}`); }
http.createServer((q, s) => {
  s.setHeader('Access-Control-Allow-Origin', '*'); if (q.headers.origin) { s.setHeader('Access-Control-Allow-Origin', q.headers.origin); s.setHeader('Access-Control-Allow-Credentials', 'true'); } s.setHeader('Set-Cookie', ['tema=zold', 'sid=abc; Path=/; Expires=Wed, 21 Oct 2026 07:28:00 GMT']);
  if (q.url === '/.env') return s.end('DB_PASSWORD=valami\n');
  const f = app.routes[q.url]; if (!f) { s.setHeader('Content-Type', 'text/html'); return s.end('<title>Teszt oldal</title>ok'); }
  try { f(q, s); } catch (e) { console.error(e.stack); s.statusCode = 500; s.end(e.stack); }
}).listen(process.env.PORT || 3000, '0.0.0.0', () => console.log('fut', util.nev));
