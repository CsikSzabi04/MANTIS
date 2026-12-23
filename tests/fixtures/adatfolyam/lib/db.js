const { Pool } = require('pg');
const pool = new Pool();
// a hívó két fájllal arrébb van: szabad szemmel nem látszik, hogy ide felhasználói adat jut
async function keres(mezo, ertek) {
  const sql = 'SELECT * FROM termek WHERE ' + mezo + " = '" + ertek + "'";
  return pool.query(sql); // RES: sql.injection
}
async function biztos(ertek) { return pool.query('SELECT * FROM termek WHERE nev = $1', [ertek]); }
async function szamos(id) { const n = parseInt(id, 10); return pool.query(`SELECT * FROM termek WHERE id = ${n}`); }
const OSZLOP = 'ar';
async function rendezett() { return pool.query(`SELECT * FROM termek ORDER BY ${OSZLOP}`); }
async function rendez(oszlop) {
  if (!['ar', 'nev'].includes(oszlop)) throw new Error('nem engedélyezett');
  return pool.query('SELECT * FROM termek ORDER BY ' + oszlop);
}
module.exports = { keres, biztos, szamos, rendezett, rendez, pool };
