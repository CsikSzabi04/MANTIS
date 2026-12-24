# A motor végponttól végpontig tesztje a mintaprojekteken. Használat: .\tests\Run-Tests.ps1 [-Part node,python,izolacio,tiszta,adatfolyam,szivargas,kodlap,logika,teves,auri,online]
# A részek függetlenek, külön folyamatokban egyszerre is futtathatók. Az „online” rész csomagneveket kérdez le a regiszterektől.
param([string[]]$Part = @('node', 'python', 'izolacio', 'tiszta', 'adatfolyam', 'szivargas', 'kodlap', 'logika', 'teves', 'auri'))
$cli = Join-Path $PSScriptRoot '..\dist\mantis-cli.exe'; $fx = Join-Path $PSScriptRoot 'fixtures'; $tmp = Join-Path $env:TEMP ('mantis-teszt-' + [guid]::NewGuid().ToString('N').Substring(0, 8)); $script:bad = 0; $script:n = 0; $script:net = $false; $Part = $Part -split ','
function Test-That($name, $ok) { $script:n++; if (-not $ok) { $script:bad++; if ($env:GITHUB_ACTIONS) { "::error::$name" } }; '{0} {1}' -f $(if ($ok) { '  ok  ' } else { 'HIBA  ' }), $name }
function Invoke-Mantis($dir, [string[]]$more) { $o = Join-Path $tmp ([guid]::NewGuid().ToString('N')); $a = @('scan', $dir, '--out', $o) + $more; if (-not $script:net) { $a += '--offline' }; $script:text = (& $cli @a) -join "`n"; $script:code = $LASTEXITCODE; $f = Get-ChildItem $o -Recurse -Filter report.json | Select-Object -First 1; $script:html = [IO.File]::ReadAllText(($f.FullName -replace 'json$', 'html')); [IO.File]::ReadAllText($f.FullName) | ConvertFrom-Json }
function Test-Rule($r, $rule, $file) { [bool]($r.findings | Where-Object { $_.rule -eq $rule -and (-not $file -or $_.file -eq $file) }) }
# a várt hibaüzenet a hibakimenetre megy; ErrorActionPreference=stop mellett (GitHub) ez különben megszakítaná a tesztet
function Get-AllOutput { $ErrorActionPreference = 'Continue'; (& $cli @args 2>&1) -join "`n" }
$env:MANTIS_TESZT_TITOK = 'rejtve-kell-maradnia'
$work = Join-Path $tmp 'p'; Copy-Item $fx $work -Recurse

if ($Part -contains 'node') {
$r = Invoke-Mantis "$work\node-hibas" '--run', '--routes', '--seconds', '9', '--fail-on', 'high'
foreach ($x in @('sql.injection', 'server.js'), @('js.command-injection', 'server.js'), @('secret.generic', 'server.js'), @('web.cors-any', 'server.js'), @('code.syntax', 'lib/torott.js'), @('dead.leftover', 'server.js.bak'), @('dead.unreferenced', 'lib/arvafajl.js'), @('js.empty-catch', 'lib/util.js'), @('dep.missing', 'server.js'), @('dep.unused', 'package.json'), @('dep.unpinned', 'package.json'), @('dep.no-lockfile', 'package.json'), @('run.http-5xx', ''), @('run.stack-leak', ''), @('run.exposed-file', ''), @('run.exposed-port', ''), @('run.cors-reflect', ''), @('run.cookie-flags', ''), @('run.exception', 'server.js')) { Test-That "node: $($x[0])" (Test-Rule $r $x[0] $x[1]) }
Test-That 'node: a tema süti nem jelez, a sid igen' (@($r.findings | Where-Object rule -eq 'run.cookie-flags').Count -eq 1)
Test-That 'node: megjegyzésben lévő eval nem találat' (-not (Test-Rule $r 'js.eval'))
Test-That 'node: a titok sehol nem olvasható' (-not (($r | ConvertTo-Json -Depth 9) + $script:html + $script:text).Contains('q8Zr2LmX9vTb4KpW7sYd'))
$md = [IO.File]::ReadAllText((Get-ChildItem $tmp -Recurse -Filter osszegzes.md | Select-Object -First 1).FullName)
Test-That 'összegzés: teendők, recept és sorra mutató hivatkozás' ($md.Contains('## Teendők, fontossági sorrendben') -and $md.Contains("db.query('SELECT * FROM users WHERE id = `$1', [id])") -and $md -match '\]\(file:///[^)]+/server\.js#L\d+\)'); Test-That 'összegzés: a titok nem olvasható benne' (-not $md.Contains('q8Zr2LmX9vTb4KpW7sYd'))
Test-That 'node: port és oldalcím' ($r.run.ports[0].title -eq 'Teszt oldal'); Test-That 'node: a --fail-on kilépési kódja 1' ($script:code -eq 1)
}
if ($Part -contains 'python') {
$r = Invoke-Mantis "$work\python-hibas" '--run', '--seconds', '15'
foreach ($x in @('py.sql-injection', 'main.py'), @('py.unsafe-load', 'main.py'), @('code.syntax', 'rossz.py'), @('run.exception', 'main.py'), @('run.crash', '')) { Test-That "python: $($x[0])" (Test-Rule $r $x[0] $x[1]) }
Test-That 'python: a kivétel sora pontos (16)' (($r.findings | Where-Object rule -eq 'run.exception').line -eq 16); Test-That 'python: docstringben lévő eval nem találat' (-not (Test-Rule $r 'py.eval'))
}
if ($Part -contains 'izolacio') {
$s = "$work\szokes"; $ext = Join-Path $tmp 'kulso'; New-Item -ItemType Directory $ext | Out-Null; 'orzott' | Out-File "$ext\orzott.txt"; New-Item -ItemType Junction -Path "$s\kapcsolt" -Target $ext | Out-Null
[IO.File]::WriteAllText("$s\cel.json", (@{ eredeti = $s; profil = $env:USERPROFILE } | ConvertTo-Json))
$r = Invoke-Mantis $s '--run', '--seconds', '15'
foreach ($x in 'SAJAT=SIKERULT', 'EREDETI=EPERM', 'PROFIL=EPERM', 'TITOK=rejtett', 'HOME=csere', 'JUNCTION=megvan') { Test-That "izoláció: $x" $script:text.Contains($x) }
Test-That 'izoláció: a junction célja a takarítás után is megvan' (Test-Path "$ext\orzott.txt")
Test-That 'izoláció: a munkamásolat törlődött' (-not (Get-ChildItem "$env:LOCALAPPDATA\Lumen\Mantis\work" -ErrorAction SilentlyContinue | Where-Object { (Get-Content "$($_.FullName)\app\package.json" -Raw -ErrorAction SilentlyContinue) -match 'szokes' }))
[IO.Directory]::Delete("$s\kapcsolt")
}
if ($Part -contains 'tiszta') {
$wt = "$work\tiszta\.work\B"; New-Item -ItemType Directory $wt | Out-Null; [IO.File]::WriteAllText("$wt\.git", "gitdir: $work\tiszta\.git\worktrees\B"); [IO.File]::WriteAllText("$wt\rossz.js", 'eval(x)'); [IO.File]::WriteAllText("$work\tiszta\pupp.js", 'const n = await page.$$eval("a", (e) => e.length)')
$r = Invoke-Mantis "$work\tiszta" '--run', '--seconds', '6'
Test-That 'tiszta: nincs közepes vagy súlyosabb találat' (-not ($r.findings | Where-Object { $_.severity -in 'critical', 'high', 'medium' })); Test-That 'tiszta: a git-munkapéldány kimarad, és a jelentés kiírja' (-not ($r.findings | Where-Object { $_.file -like '.work/*' }) -and ($r.project.notes -join '') -match 'worktree'); Test-That 'tiszta: a beépített kiszolgáló válaszol' ($r.run.ports[0].status -eq 200)
}
if ($Part -contains 'adatfolyam') {
$kinds = @((Get-Content (Join-Path $PSScriptRoot '..\analyzers\kinds.json') -Raw -Encoding UTF8 | ConvertFrom-Json).kinds | ForEach-Object id)
foreach ($p in 'adatfolyam', 'adatfolyam-py', 'adatfolyam-tobbnyelv') {
  $r = Invoke-Mantis "$work\$p"; $want = @{}; Get-ChildItem "$work\$p" -Recurse -File | ForEach-Object { $rel = ($_.FullName -split [regex]::Escape("\$p\"), 2)[1].Replace('\', '/'); $i = 0; foreach ($l in [IO.File]::ReadAllLines($_.FullName)) { $i++; if ($l -match 'RES: ([\w.-]+)') { $want["$($Matches[1]) ${rel}:$i"] = 1 } } }
  $got = @{}; foreach ($x in $r.findings) { if ($kinds -contains $x.rule) { $got["$($x.rule) $($x.file):$($x.line)"] = $x } }
  $miss = @($want.Keys | Where-Object { -not $got.ContainsKey($_) }); $extra = @($got.Keys | Where-Object { -not $want.ContainsKey($_) })
  Test-That "${p}: mind a $($want.Count) megjelölt rés megvan" ($miss.Count -eq 0); if ($miss) { $miss | ForEach-Object { "      hiányzik: $_" } }
  Test-That "${p}: nincs fölösleges jelzés a biztonságos sorokon" ($extra.Count -eq 0); if ($extra) { $extra | ForEach-Object { "      fölösleges: $_" } }
  $nofix = @($got.Values | Where-Object { $_.fix -eq '' -or $_.detail -eq '' }); Test-That "${p}: minden találatnak van magyarázata és javítása" ($nofix.Count -eq 0)
  $multi = @($got.Values | Where-Object { $_.trace.Count -ge 2 }); Test-That "${p}: a több soron átívelő útvonalak lépésenként, fájl:sorral megvannak ($($multi.Count))" ($multi.Count -ge 5 -and -not ($multi | Where-Object { $_.trace | Where-Object { $_.line -le 0 -or $_.file -eq '' } }))
}
}
if ($Part -contains 'szivargas') {
$z = "$work\szivargas"; $g = @('-C', $z, '-c', 'user.name=teszt', '-c', 'user.email=teszt@example.invalid', '-c', 'commit.gpgsign=false', '-c', 'core.hooksPath=NUL', '-c', 'core.autocrlf=false')
& git -C $z -c core.autocrlf=false init -q; [IO.File]::WriteAllText("$z\.env.production", "DB_PASSWORD=mantis-proba-jelszo-7Hq2Lx9`n"); & git @g add -A; & git @g commit -q -m elso; & git @g rm -q .env.production; & git @g commit -q -m torles
$hg = 'function ' + [char]0x0440 + [char]0x0430 + "yload() {}`n"; foreach ($b in "$z\data\chrome-hud\Default\Extensions\abc\1.0", "$z\profil2\Extensions\abc\1.0") { New-Item -ItemType Directory -Force $b | Out-Null; [IO.File]::WriteAllText("$b\bg.js", $hg) }; [IO.File]::WriteAllText("$z\data\chrome-hud\Local State", '{}'); [IO.File]::WriteAllText("$z\profil2\Preferences", '{}')
$r = Invoke-Mantis $z
Test-That 'szivárgás: a böngészőprofil (Local State, illetve Preferences + Extensions) kimarad, és megjegyzés szól róla' (-not ($r.findings | Where-Object { $_.file -like 'data/chrome-hud*' -or $_.file -like 'profil2*' }) -and [bool]($r.project.notes | Where-Object { $_ -match 'böngészőprofil' -and $_ -like '*chrome-hud*' -and $_ -like '*profil2*' }))
foreach ($x in @('leak.client-env', '.env'), @('leak.env-value', 'src/db.js'), @('leak.env-value', 'dist/assets/index-a1b2.js'), @('leak.source-map', ''), @('leak.git-history', ''), @('code.bidi', 'src/admin.js'), @('code.homoglyph', 'src/admin.js'), @('db.no-rls', 'supabase/migrations/0001_init.sql'), @('db.self-escalation', ''), @('db.open-policy', ''), @('db.definer-path', ''), @('db.definer-open', ''), @('db.view-bypass', ''), @('db.function-open', 'supabase/config.toml'), @('ci.script-injection', '.github/workflows/ci.yml'), @('ci.unpinned-action', ''), @('docker.secret', 'Dockerfile'), @('docker.env-copied', 'Dockerfile'), @('docker.db-port', ''), @('docker.weak-password', '')) { Test-That "szivárgás: $($x[0]) $($x[1])" (Test-Rule $r $x[0] $x[1]) }
$h = $r.findings | Where-Object rule -eq 'leak.git-history'; Test-That 'szivárgás: a régi commitban maradt jelszó kritikus, mert ma is ugyanaz' ($h.severity -eq 'critical' -and $h.trace.Count -eq 2)
$sq = @($r.findings | Where-Object { $_.rule -eq 'sql.injection' -and $_.file -like 'supabase/*' }); Test-That 'adatbázis: SQL-befecskendezés a plpgsql függvényben' ($sq.Count -ge 1)
Test-That 'adatbázis: a jól védett tábla és függvény, és a később bekapcsolt RLS nem jelez' (-not ($r.findings | Where-Object { $_.title -match '\b(safe|ok_fn|later)\b' }))
Test-That 'szivárgás: a titok értéke sehol nem olvasható' (-not (($r | ConvertTo-Json -Depth 9) + $script:html + $script:text).Contains('7Hq2Lx9'))
Test-That 'kapcsolatok: a környezeti változók és a Supabase a térképen' ((@($r.connections | ForEach-Object target) -contains 'Supabase') -and $r.connections.Count -ge 2)
}
if ($Part -contains 'kodlap') {
# UTF-8 kódlapú konzolnál a bemenet elé került BOM miatt az elemzők nem futottak le; ugyanannyi találat kell, mint a régi kódlapon
$db = foreach ($cp in 852, 65001) { chcp.com $cp | Out-Null; $sor = foreach ($x in 'adatfolyam', 'adatfolyam-py', 'adatfolyam-tobbnyelv', 'node-hibas', 'python-hibas', 'szivargas') { $r = Invoke-Mantis "$work\$x"; "$x=$(@($r.findings).Count)" }; $sor -join ' ' }
Test-That "kódlap: UTF-8 konzolon ugyanazok a találatok" ($db[0] -eq $db[1] -and $db[0] -match 'adatfolyam=[1-9]'); if ($db[0] -ne $db[1]) { "      852:   $($db[0])"; "      65001: $($db[1])" }
}
if ($Part -contains 'logika') {
$z = "$work\logika"; $r = Invoke-Mantis $z; $want = @{}; Get-ChildItem $z -Recurse -File | ForEach-Object { $rel = ($_.FullName -split [regex]::Escape('\' + (Split-Path $z -Leaf) + '\'), 2)[1].Replace('\', '/'); $i = 0; foreach ($l in [IO.File]::ReadAllLines($_.FullName)) { $i++; if ($l -match 'RES: ([\w.-]+)') { $want["$($Matches[1]) ${rel}:$i"] = 1 } } }
$got = @{}; foreach ($x in $r.findings) { if ($x.rule -like 'logic.*') { $got["$($x.rule) $($x.file):$($x.line)"] = $x } }; $miss = @($want.Keys | Where-Object { -not $got.ContainsKey($_) }); $extra = @($got.Keys | Where-Object { -not $want.ContainsKey($_) })
Test-That "logika: mind a $($want.Count) megjelölt hiba megvan" ($miss.Count -eq 0); $miss | ForEach-Object { "      hiányzik: $_" }; Test-That 'logika: a helyes párokon nincs jelzés' ($extra.Count -eq 0); $extra | ForEach-Object { "      fölösleges: $_" }
$ri = Invoke-Mantis "$work\logika-ip"; $ti = @($ri.findings | Where-Object rule -eq 'logic.trust-proxy'); Test-That 'logika: hamisítható IP a korlátozóval egy fájlban' ($ti.Count -eq 1 -and $ti[0].line -eq 3 -and $ti[0].trace[1].line -eq 4)
$cw = $r.findings | Where-Object { $_.rule -eq 'logic.client-write' -and $_.title -like '*profiles' }; Test-That 'logika: a böngésző írása az adatbázis-szabállyal összekötve magas' ($cw.severity -eq 'high' -and $cw.trace.Count -eq 2 -and $cw.trace[1].file -like '*.sql')
Test-That 'logika: az átnézendő lista végpontokkal, táblákkal és függvényekkel' ((@($r.review | ForEach-Object title) -join '|') -match 'hívható címek' -and (@($r.review | ForEach-Object title) -join '|') -match 'Írható táblák' -and @($r.review | ForEach-Object { $_.places } | Where-Object { $_.note -match '/pay' }).Count -ge 1)
}
if ($Part -contains 'teves') {
# egy valódi projekten téves riasztások; egyik sem térhet vissza
$r = Invoke-Mantis "$work\teves"; $m = @($r.findings | Where-Object rule -eq 'dep.missing'); Test-That 'téves: csak a valódi import hiányzik, az idézett mintakód nem' ($m.Count -eq 1 -and $m[0].title -match 'hianyzo-valodi' -and $m[0].line -eq 2 -and $m[0].fix -notmatch 'npm install')
foreach ($x in 'secret.known', 'secret.generic', 'db.self-escalation', 'db.definer-open', 'py.sql-injection', 'logic.client-write', 'logic.trust-proxy') { $h = @($r.findings | Where-Object rule -eq $x); Test-That "téves: $x nem jelez" ($h.Count -eq 0); $h | ForEach-Object { "      $($_.file):$($_.line) $($_.title)" } }
Test-That 'téves: a kiadott függvények az átnézendő listán vannak' (@($r.review | ForEach-Object { $_.places } | Where-Object { $_.note -match 'use_api_key' }).Count -eq 1)
$ids = 'js.postmessage-any', 'js.empty-catch', 'web.csp-weak'; $hol = @{ 'js.postmessage-any' = 'src/NyitottKeret.jsx:4'; 'js.empty-catch' = 'src/tananyag.js:5'; 'web.csp-weak' = 'vercel.json:4' }
foreach ($x in $ids) { $h = @($r.findings | Where-Object rule -eq $x | ForEach-Object { "$($_.file):$($_.line)" }); Test-That "téves: $x csak a valódi helyen" ($h.Count -eq 1 -and $h[0] -eq $hol[$x]); if ($h.Count -ne 1) { "      $($h -join ', ')" } }
Test-That 'téves: a CSP-jelzés megnevezi az érintett útvonalat' ((($r.findings | Where-Object rule -eq 'web.csp-weak').detail) -match '/regi/'); Test-That 'téves: a kulccsal védett API CORS-a nem jelez' (@($r.findings | Where-Object rule -eq 'web.cors-any').Count -eq 0)
$vp = @($r.review | ForEach-Object { $_.places } | Where-Object { $_.note -match 'nem látok benne' } | ForEach-Object { "$($_.file):$($_.line)" }) | Sort-Object; Test-That 'téves: csak a két védtelen végpontnál hiányolja a jogosultságot' (($vp -join ' ') -eq 'py/hud.py:19 server/vedett.js:6'); if ($vp.Count -ne 2) { "      $($vp -join ', ')" }
Test-That 'téves: a szövegben lévő végpont nincs a listán' (-not ($r.review | ForEach-Object { $_.places } | Where-Object { $_.file -eq 'src/tananyag.js' }))
Test-That 'téves: a pontszám nem ragad le nullán' ($r.score -gt 60)
}
if ($Part -contains 'auri') {
# Auri véleménye egy helyi ál-kiszolgálóval; valódi szolgáltatást nem hív. A kulcsos fájl itt készül, hogy a tárolóban ne legyen kulcsnak látszó szöveg
$z = "$work\auri"; $pk = 'PRIVATE KEY-----'; [IO.File]::WriteAllText("$z\kulcsos.js", "const { exec } = require('child_process'), app = require('express')();`nconst pem = ``-----BEGIN $pk`nMIIsorKozepeTitok1`nmasikSorTitok2`n-----END $pk```;`napp.get('/b', (req, res) => { exec('ls ' + req.query.d); res.end(pem.length); });`n")
$titok = 'Almafa-Korte', 'Rejtett-Jelszo', 'q7Lw2ZxV9', 'env-ertek', 'Masodik-Titok', 'Harmadik.Titok', 'teszt.elek', 'tesztelek', 'alairo-kulcs', 'Compose-Titok', 'sorKozepeTitok', 'masikSorTitok', 'proba-kulcs', 'auri-minta', $env:USERNAME
$alap = Invoke-Mantis $z; $env:MANTIS_AI_KEY = 'proba-kulcs'
foreach ($mod in 'auri', 'scan', 'scankis') {
  $log = Join-Path $tmp "auri-$mod.log"; $pf = Join-Path $tmp "auri-$mod.port"; $sz = Start-Process node -ArgumentList "`"$PSScriptRoot\auri-szerver.js`"", "`"$log`"", "`"$pf`"", $mod -PassThru -WindowStyle Hidden; for ($i = 0; $i -lt 50 -and -not (Test-Path $pf); $i++) { Start-Sleep -Milliseconds 100 }; Start-Sleep -Milliseconds 100
  try {
    $env:MANTIS_AI_URL = "http://127.0.0.1:$([IO.File]::ReadAllText($pf))/v1"; $r = Invoke-Mantis $z '--ai'; $nyers = [IO.File]::ReadAllText($log); $ker = @([IO.File]::ReadAllLines($log) | ForEach-Object { $_ | ConvertFrom-Json }); $szoveg = @($ker | ForEach-Object { $_.torzs.messages[1].content })
    $v = @{}; $r.findings | Where-Object ai | ForEach-Object { $v[$_.rule] = $_.ai }
    $ki = @($titok | Where-Object { $_ -and $nyers.Contains($_) }); Test-That "auri/${mod}: egyetlen titok, név és projektnév sem ment ki" ($ki.Count -eq 0 -and $ker.Count -ge 12); $ki | ForEach-Object { "      kiment: $_" }
    Test-That "auri/${mod}: a hiba lényege (összefűzés) megmaradt a kitakarás után" ([bool]($szoveg | Where-Object { $_ -match '^Claimed problem: sql\.injection' -and $_.Contains("jelszo = '`" + req.query.j + `"'") }))
    Test-That "auri/${mod}: valódi elsőre, nem hiba háromból háromszor" ($v['js.command-injection'].verdict -eq 'real' -and $v['js.command-injection'].votes -eq 1 -and $v['js.ssrf'].verdict -eq 'false' -and $v['js.ssrf'].votes -eq 3)
    Test-That "auri/${mod}: ellentmondó válasz és kitalált idézet → bizonytalan" ($v['js.xss'].verdict -eq 'unsure' -and $v['js.path-traversal'].verdict -eq 'unsure'); Test-That "auri/${mod}: hibás JSON után újrakérdez, egy végleg hibás válasz nem állítja meg a többit" ($v['js.eval'].verdict -eq 'real' -and -not $v['docker.db-port'] -and $v['sql.injection'].verdict -eq 'real')
    Test-That "auri/${mod}: a titkot jelző találatról nem kérdez" (-not ($ker | Where-Object { $_.szabaly -match '^(secret|leak\.env|js\.jwt-weak)' }) -and (Test-Rule $r 'js.jwt-weak'))
    Test-That "auri/${mod}: a pontszám, a darabszám és a sorrend nem változik" ($r.score -eq $alap.score -and ($r.findings.id -join ' ') -eq ($alap.findings.id -join ' ') -and ($r.findings.severity -join ' ') -eq ($alap.findings.severity -join ' '))
    Test-That "auri/${mod}: a modell szövege nem hoz létre hivatkozást vagy elemet a jelentésben" ($script:html.Contains('&lt;b&gt;most&lt;/b&gt;') -and -not $script:html.Contains('href="https://rossz.pelda') -and -not ($r | ConvertTo-Json -Depth 9).Contains([string][char]0x202e)); $osz = [IO.File]::ReadAllText((Get-ChildItem $tmp -Recurse -Filter osszegzes.md | Sort-Object LastWriteTime | Select-Object -Last 1).FullName); Test-That "auri/${mod}: az összegzésben is ott a vélemény" ($osz.Contains('Auri szerint nem hiba') -and $osz.Contains('Tévedhet'))
    if ($mod -eq 'auri') { Test-That 'auri: a gyengébb modell „nem hiba” válasza nem számít' ($v['js.open-redirect'].verdict -eq 'unsure' -and $v['js.open-redirect'].weak); Test-That 'auri: egyszerre egy kérés' (@($ker | Where-Object egyszerre -gt 1).Count -eq 0)
      $o = Join-Path $tmp 'tar'; & $cli scan $z --offline --out $o --ai | Out-Null; $db = [IO.File]::ReadAllLines($log).Count; $t2 = (& $cli scan $z --offline --out $o --ai) -join "`n"; Test-That 'auri: a már megválaszolt kódról nem kérdez újra, csak arról az egyről, amelyre nem jött válasz' ([IO.File]::ReadAllLines($log).Count -eq $db + 1 -and $t2 -match 'Auri: \d+ \S+, 1 ')
      $db = [IO.File]::ReadAllLines($log).Count; $null = Invoke-Mantis $z; Test-That 'auri: --ai nélkül egy kérés sem megy ki' ([IO.File]::ReadAllLines($log).Count -eq $db); $env:MANTIS_AI_KEY = 'rossz'; $t3 = Get-AllOutput scan $z --offline --out (Join-Path $tmp 'rossz') --ai; Test-That 'auri: rossz kulcsnál érthető hiba, a jelentés elkészül' ($t3 -match 'nem fogadta el a kulcsot' -and $t3 -match 'report\.html' -and -not $t3.Contains('rossz.pelda')); $env:MANTIS_AI_KEY = 'proba-kulcs' }
    elseif ($mod -eq 'scankis') { Test-That 'auri: kis keretű kulcsnál egyszerre egy kérés' (@($ker | Where-Object egyszerre -gt 1).Count -eq 0 -and $ker[0].torzs.model -eq 'auri-scan') }
    else { Test-That 'auri: a kötött formájú modellt választja, párhuzamosan' (@($ker | Where-Object { $_.torzs.model -ne 'auri-scan' -or -not $_.torzs.response_format.json_schema.strict }).Count -eq 0 -and @($ker | Where-Object egyszerre -gt 1).Count -gt 0 -and @($ker | Where-Object egyszerre -gt 6).Count -eq 0) }
  } finally { Stop-Process -Id $sz.Id -Force -ErrorAction SilentlyContinue }
}
$env:MANTIS_AI_URL = 'http://pelda.invalid/v1'; $t4 = Get-AllOutput scan $z --out (Join-Path $tmp 'http') --ai; Test-That 'auri: titkosítatlan távoli címre nem küld' ($t4 -match 'Csak https'); $env:MANTIS_AI_URL = 'https://pelda.invalid/v1'; $t5 = Get-AllOutput scan $z --offline --out (Join-Path $tmp 'off') --ai; Test-That 'auri: --offline mellett nem kérdez távoli címet' ($t5 -match '--offline mellett nem'); $env:MANTIS_AI_URL = $env:MANTIS_AI_KEY = $null
}
if ($Part -contains 'online') { $script:net = $true; $r = Invoke-Mantis "$work\node-hibas"; foreach ($x in 'dep.vulnerable', 'dep.deprecated') { Test-That "online: $x" (Test-Rule $r $x) }; $r = Invoke-Mantis "$work\python-hibas"; foreach ($x in 'dep.vulnerable', 'dep.outdated') { Test-That "online: $x (PyPI)" (Test-Rule $r $x) }
$r = Invoke-Mantis "$work\zarolt"; $v = $r.findings | Where-Object { $_.rule -eq 'dep.vulnerable' -and $_.title -match 'cross-spawn' } | Select-Object -First 1
Test-That 'online: a közvetett sebezhető csomag a zárolófájl pontos sorára mutat' ($v.file -eq 'package-lock.json' -and $v.line -eq 22); Test-That 'online: látszik, melyik saját csomag hozza be' ($v.trace.Count -eq 2 -and $v.trace[0].file -eq 'package.json' -and $v.trace[0].line -eq 6 -and $v.detail -match 'cross-env → cross-spawn')
$r = Invoke-Mantis "$work\kotott"; $q = $r.findings | Where-Object { $_.rule -eq 'dep.vulnerable' -and $_.title -match ': qs ' } | Select-Object -First 1; $bp = $r.findings | Where-Object { $_.rule -eq 'dep.vulnerable' -and $_.title -match ': body-parser ' } | Select-Object -First 1; $pa = $r.findings | Where-Object { $_.rule -eq 'dep.vulnerable' -and $_.title -match ': proxy-addr ' } | Select-Object -First 1
Test-That 'online: ha a szülő régebbihez köti, nem ajánl hatástalan npm update-et' ($q.fix -match 'overrides' -and $q.fix -match 'npm install express@4\.'); $r2 = Invoke-Mantis "$work\szulo"; $q2 = $r2.findings | Where-Object { $_.rule -eq 'dep.vulnerable' -and $_.title -match ': qs ' } | Select-Object -First 1; Test-That 'online: ha a szülőnek van jó kiadása, azt ajánlja, nem az overrides-t' ($q2.fix -match 'npm update .*express.* qs' -and $q2.fix -notmatch 'overrides'); if ($q2.fix -match 'overrides') { "      $($q2.fix)" }
Test-That 'online: az elavult csomag csak infó' (-not (@($r.findings) + @($r2.findings) | Where-Object { $_.rule -eq 'dep.outdated' -and $_.severity -ne 'info' })); Test-That 'online: a valóban érintett body-parser magas marad' ($bp.severity -eq 'high'); Test-That 'online: a nem használt hibás rész (proxy-addr) csak alacsony' ($pa.severity -eq 'low') }

Remove-Item $tmp -Recurse -Force; "`n$($script:n - $script:bad) / $($script:n) rendben"; exit [int]($script:bad -gt 0)
