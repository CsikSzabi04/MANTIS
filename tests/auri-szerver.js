// Ál-Auri a tesztekhez: csak a saját gépen figyel, a kéréseket fájlba írja. Használat: node auri-szerver.js <napló> <portfájl> <auri|scan|scankis>
const http = require('http'), fs = require('fs'), [, , naplo, portfajl, mod] = process.argv; const db = {}; let elso = true, most = 0;
function felel(szabaly, sor, n) {
  const jo = (verdict, tobb) => ({ v: { verdict, evidence: sor.slice(0, 40), reason: 'indok ' + szabaly, fix: '', ...tobb } });
  switch (szabaly) {
    case 'js.command-injection': return jo('real', { fix: 'Lásd [itt](https://rossz.pelda/)\u202e <b>most</b>\nmásodik sor' });
    case 'js.ssrf': return jo('false');                                            // háromszor ugyanaz → nem hiba
    case 'js.xss': return jo(n === 2 ? 'real' : 'false');                          // ellentmond magának → bizonytalan
    case 'js.path-traversal': return jo('false', { evidence: 'ilyen sor nincs a kódban' }); // kitalált idézet → nem számít
    case 'js.eval': return n === 1 ? { nyers: 'ez nem json {' } : { nyers: '```json\n' + JSON.stringify(jo('real').v) + '\n```' };
    case 'js.open-redirect': return { ...jo('false'), modell: 'openai/gpt-oss-20b' };        // gyengébb modell „nem hiba” válasza nem számít
    default: return jo('real');
  }
}
const szerver = http.createServer((q, s) => {
  let t = ''; q.on('data', (d) => t += d).on('end', () => {
    const ki = (st, o, h) => { s.writeHead(st, { 'content-type': 'application/json', ...h }); s.end(JSON.stringify(o)); }, hiba = (st, code, h) => ki(st, { error: { code, message: code } }, h);
    if (q.headers.authorization !== 'Bearer proba-kulcs') return hiba(401, 'invalid_api_key'); if (q.url === '/v1/models') return ki(200, { data: [{ id: 'auri' }, ...(mod === 'auri' ? [] : [{ id: 'auri-scan' }])] }, mod === 'auri' ? {} : { 'x-ratelimit-limit-minute': mod === 'scan' ? '200' : '10' });
    const b = JSON.parse(t), u = b.messages[1].content, sz = /^Claimed problem: ([\w.-]+)\. /.exec(u)[1], sor = /\nFlagged line: \S+: (.*)/.exec(u)[1]; most++; fs.appendFileSync(naplo, JSON.stringify({ szabaly: sz, egyszerre: most, torzs: b }) + '\n');
    setTimeout(() => {
      most--; if (elso) { elso = false; return hiba(429, 'minute_limit', { 'retry-after': '1' }); } if (b.model === 'auri' && b.response_format) return hiba(400, 'unsupported_parameter');
      db[sz + sor] = (db[sz + sor] || 0) + 1; if (sz === 'docker.db-port') return hiba(502, 'invalid_model_output'); const f = felel(sz, sor, db[sz + sor]); ki(200, { choices: [{ message: { content: f.nyers || JSON.stringify(f.v) } }], usage: { total_tokens: 700 } }, { 'x-auri-model': f.modell || 'openai/gpt-oss-120b', 'x-ratelimit-remaining-day': '42' });
    }, 120);
  });
}).listen(0, '127.0.0.1', () => fs.writeFileSync(portfajl, String(szerver.address().port)));
