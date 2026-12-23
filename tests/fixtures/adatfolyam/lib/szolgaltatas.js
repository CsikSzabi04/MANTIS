const db = require('./db');
exports.listaz = (szuro) => db.keres('nev', szuro.nev);
exports.biztosan = (szuro) => db.biztos(szuro.nev);
exports.kulcs = 'nagyon-titkos-alairo-kulcs';
exports.tisztit = (s) => s.replace(/[^a-z0-9]/gi, '');
exports.kamuEscape = function escapeHtml(s) { return s.trim(); };
