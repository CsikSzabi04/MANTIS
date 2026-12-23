# Modulok

Minden vizsgáló modul az `IScanModule` felületet valósítja meg (`Id`, `Name`, `Run(ScanContext)`), és `Finding`-okat ad. A sorrendet az `Engine` konstruktora adja. Ha egy modul hibára fut, a többi megy tovább, és a jelentés kiírja, mi maradt ki.

| Modul | Fájl | Mit csinál | Ismert korlát |
|---|---|---|---|
| Feltérképezés | `Discovery/` | Nyelv, keretrendszer, belépési pont, indítóparancsok. Linket nem követ, a `node_modules`, `dist`, `.venv` és a repó saját git-munkapéldányai (worktree) kimaradnak | A Go, Rust, Java, PHP indítása felismert, de nem tesztelt |
| Függőségek | `Dependencies/` | Leírók és zárolófájlok; elavult, visszavont, sebezhető, rögzítetlen csomag | Elavultság: npm, PyPI, NuGet. Sebezhetőség: ezek + crates.io, Go. A behozó csomag útja (`LockGraph.cs`) csak `package-lock.json` alapján |
| Titkok | `Analysis/Rules.cs` | Ismert kulcsformátumok, JWT, `.env` a gitben. Az érték kitakarva kerül a jelentésbe | – |
| Szabályok | `Analysis/Rules.cs`, `rules/*.json` | Soronkénti minták; a megjegyzéseket kihagyja | Téves találat lehet; ahol az Adatfolyam modul végigkövette a kódot, ott a megfelelő minták kiesnek |
| Adatfolyam | `Analysis/Flow.cs`, `analyzers/` | JS/TS (a hivatalos TypeScript-fordítóval) és Python: a külső adat útja a belépéstől a veszélyes hívásig, fájlokon át, lépésenként; ismeri a védelmeket (paraméterezés, engedélylista, tisztítók). A szabályok szövegei: `analyzers/kinds.json` | Más nyelveket nem követ; 60 MB kód vagy 90 mp után megáll, és kiírja |
| Szivárgás | `Analysis/Leaks.cs` | `.env`-értékek a kódban és a kiadott fájlokban, titok a kliensnek szánt változóban, source map, titkok a git-előzményekben, láthatatlan és megtévesztő karakterek | A git-előzményt csak olvassa, a repó beállításai nélkül; reftable formátumot nem ismer |
| Beállítások és adatbázis | `Analysis/Config.cs`, `Analysis/Database.cs` | Supabase/PostgreSQL: a migrációk végállapota (RLS, szabályok, rendszerjogú függvények, nézetek); GitHub Actions, Docker, compose, Vercel, Firebase, nginx, npm, zárolófájl, Terraform | Más adatbázist nem ismer; az irányítópulton végzett módosítást nem látja |
| Kapcsolatok | `Analysis/Connections.cs` | Szolgáltatások, adatbázisok, címek, környezeti változók, mind fájl:sorral | A futás közben összerakott címeket nem látja |
| Szintaxis | `Analysis/Syntax.cs` | Python, JS, TS, JSON | C#-ot és TSX/JSX-et nem elemez |
| Felesleges fájlok | `Analysis/DeadFiles.cs` | Maradék, másolat, sehol sem hivatkozott fájl, nem használt és hiányzó csomag | Dinamikus betöltésnél tévedhet, ezért „gyanú” |
| Futtatás | `Runtime/` | Homokozó, kimenet, portok, kapcsolatok, HTTP-próba | Lásd [izoláció](../03-izolacio/README.md) |
| Jelentés | `Reporting/Reports.cs` | HTML, Markdown, JSON | – |
| Összegzés | `Reporting/Summary.cs`, `rules/fixes/fixes.json` | Egy `osszegzes.md`: teendők sorrendben, mivel javítható, rossz és jó kódminta, parancsok, helyek | A minták általánosak, nem a te kódodból készülnek |

## Új szabály

Vegyél fel egy elemet valamelyik `rules/*.json` fájlba; újrafordítás nem kell, elég a `Build.ps1` másolása vagy a `dist/rules` szerkesztése.

```json
{ "id": "js.pelda", "severity": "High", "ext": [".js"], "match": "veszelyes\\(", "unless": "biztonsagos",
  "title": "Rövid cím", "detail": "Miért baj.", "fix": "Mit tegyél." }
```

További mezők: `fileNeeds` / `fileUnless` (a teljes fájlra), `raw` (megjegyzésekben is keres), `confidence`, `category`, `ref`. Egy sort a `mantis-ignore` megjegyzés vesz ki a vizsgálatból.

**Javítási recept:** azonos `id`-vel a `rules/fixes/fixes.json` fájlban (`with`, `steps`, `lang`, `bad`, `good`). Recept nélkül a szabály `fix` szövege jelenik meg.

**Adatfolyam-szabály:** a felismerés az `analyzers/js-flow.js`, `py-flow.py` vagy `lite-flow.js` (C#, PHP, Java, Go) fájlban van, a szöveg, a súlyosság és a javítás a `kinds.json`-ban. Mintasor hozzá a `tests/fixtures/adatfolyam*` mappában, `RES: <azonosító>` jelöléssel; a teszt a hiányzó és a fölösleges jelzést is hibának veszi.

## Új modul

Új osztály `IScanModule`-lal → felvétel az `Engine` konstruktorába. A felület futószalagja magától megjeleníti.

**Üzleti és játéklogika** (`LogicModule`): a gyakori, felismerhető hibákat jelzi (a böngésző írja az egyenleget vagy a pontszámot, a vevő adja meg az árat, negatív mennyiség, elvesző frissítés, teljes kérés mentése, aláíratlan webhook, próbálkozási korlát hiánya, hamisítható kliens-IP). Amit gép nem tud eldönteni, az a `ScanReport.Review` listába kerül: hol és mit kérdezzen meg egy ember.

**Könnyített elemző** (`lite-flow.js`): függvényen belül, sorrendben követi az adatot, és egyedi nevű saját függvényeken át is. Nem ismeri a típusokat, az öröklést és a fájlok közti `include` változóit.

**Téves riasztás ellen:**

- „Biztos” csak rövid, végigkövetett út lehet. Két függvényhívástól „valószínű”, öttől „gyanú”.
- A hiányzó csomagot az értelmező importlistája adja, nem szövegminta: az idézett mintakód nem számít.
- A sebezhető csomag legfeljebb „valószínű”, mert a hibás rész használata nem igazolható. A fejlesztői és a böngészőbe nem kerülő csomag enyhébb.
- `npm update` csak akkor javasolt, ha a szülőcsomag tartománya engedi a javított változatot.
- A név szerint kiadott (`grant`) adatbázis-függvényre nem javasol visszavonást.
- Ha a szülőcsomagnak van olyan kiadása, amely már a javítottat hozza, azt ajánlja; `overrides` csak ennek híján.
- Az elavult csomag infó, a pontszámot nem rontja.
- A jogosultság-ellenőrzést a kezelőn kívül is keresi: köztes függvényben és más fájlból hívott segédben.
- Hosszú szövegben (tananyag, mintakód) lévő kódot JS/TS fájlban nem jelez.
- `postMessage(…, "*")` nem hiba, ha a fájl minden iframe-je `sandbox`-os és nincs `allow-same-origin`.
- A CSP-jelzés megnevezi, melyik útvonalra vonatkozik; a `sandbox` szabályú oldalt kihagyja.
- A nagyon hosszú (legalább öt hívásos) adatút nem találat, hanem az átnézendő listára kerül.
- Minden visszajelzett téves eset bekerül a `tests/fixtures/teves` mintaprojektbe.
