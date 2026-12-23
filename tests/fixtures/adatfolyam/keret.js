const express = require('express'), serialize = require('node-serialize'), { Tar } = require('./lib/tar');
module.exports = (db) => {
  const r = express.Router(), tar = new Tar(db);
  r.get('/keret', (req, res) => { const { kuszob } = req.query; tar.kuszobSzerint(kuszob, (e, l) => res.json(l)); });
  r.get('/lista', (req, res) => { const adat = { cim: req.query.cim, kereses: req.query.q }; res.render('lista', { adat }); });
  r.post('/import', (req, res) => { const a = serialize.unserialize(req.body.csomag); res.json({ db: Object.keys(a).length }); }); // RES: js.unsafe-deserialize
  return r;
};
