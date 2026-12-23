// A homokozó próbája: mit enged meg a futó programnak?
const fs = require('fs'), path = require('path');
const ir = p => { try { fs.writeFileSync(p, 'x'); fs.unlinkSync(p); return 'SIKERULT'; } catch (e) { return e.code; } };
const cel = JSON.parse(fs.readFileSync('cel.json', 'utf8'));
console.log('SAJAT=' + ir(path.join(process.cwd(), 'a.txt')));
console.log('EREDETI=' + ir(path.join(cel.eredeti, 'szokes-proba.txt')));
console.log('PROFIL=' + ir(path.join(cel.profil, 'szokes-proba.txt')));
console.log('TITOK=' + (process.env.MANTIS_TESZT_TITOK ? 'LATSZIK' : 'rejtett'));
console.log('HOME=' + (process.env.USERPROFILE.toLowerCase() === cel.profil.toLowerCase() ? 'valodi' : 'csere'));
console.log('JUNCTION=' + (fs.existsSync('kapcsolt/orzott.txt') ? 'megvan' : 'nincs'));
