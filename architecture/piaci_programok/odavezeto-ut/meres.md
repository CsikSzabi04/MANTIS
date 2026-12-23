# Mérés

A saját tesztjeink csak azt bizonyítják, hogy a MANTIS megtalálja, amire készült. Hogy jobb-e másnál, azt idegen, előre ismert hibákat tartalmazó kódon kell megmérni.

## Pontszám

**pont = (megtalált valódi hibák aránya − tévesen jelzett jó esetek aránya) × 100**

100 a tökéletes, 0 a találgatás szintje. Mindig írd mellé a két arányt is: aki mindent jelez, az is sokat „talál”.

## Készletek

| Terület | Készlet | Méret | Megjegyzés |
|---|---|---|---|
| Java | OWASP BenchmarkJava 1.2 (GPL-2.0) | 2740 eset, 1415 valódi | mesterséges kód |
| Python | OWASP BenchmarkPython 0.1 (GPL-3.0) | 1230 eset, 452 valódi | mesterséges kód, korai változat |
| JS/TS | páros próba a SecBench.js listájából (licenc nélkül) | 600 ismert hiba valódi npm-csomagokban | a hibás változatra jeleznie kell, a javítottra nem |
| Titkok | a Gitleaks szabályainak saját mintái (MIT) | 222 forma | kitalált értékek |
| Csomagok | 10 zárolófájl nyílt projektekből | – | összevetés az OSV-Scanner és a Trivy listájával |
| Infrastruktúra | a trivy-checks mintái (MIT) | – | a magas és kritikus szint számít |
| Supabase, üzleti logika | saját minták, egy másik AI írja őket | 40 + 60 | idegen készlet erre nincs, ezért nem írhatja a szabály készítője |
| Zaj | három valódi projekt, kézzel ellenőrizve | – | a „biztos” találatok hány százaléka valódi |

A mesterséges készleten elért pont önmagában kevés: a JS/TS páros próba és a valódi projektek zaja fontosabb.

## Szabályok

- A készletek a repón kívül, a `D:\Projectss\mantis-meres` mappában vannak, rögzített commitról, ellenőrző összeggel. **A repóba nem kerülnek**, a licencük miatt sem.
- Csak elemzés, futtatás soha. A SecBench.js támadómintáira nincs szükség: csak a csomag neve, a változat és a hiba fajtája kell belőle.
- **Vak készlet:** minden készlet 30%-a félre van téve, azonosító szerinti sorsolással. Csak kapunál fut, és csak az ellenőrző AI látja, mi van benne. Így nem a tesztre tanulunk rá.
- A versenytársak ugyanazon a gépen, ugyanarra a kódra futnak, rögzített változattal és leírt beállítással. Semgrep: `--metrics=off`. CodeQL: csak nyílt forrású kódon, ahogy a feltételei engedik.
- Felhős terméket (Snyk, Socket, Aikido) nem mérünk: a kód elmenne a gépről. Velük a hiánylista alapján hasonlítunk.
- Eredményt közzétenni csak a felhasználó engedélyével szabad, és előbb el kell olvasni a versenytárs feltételeit.
- A rossz eredmény is bekerül. A cél az igazság, nem a szép szám.

## `eredmenyek.md`

AI-3 vezeti, szakaszonként új sorral:

| Dátum | MANTIS | Terület | Találat % | Téves % | Pont | Semgrep CE | CodeQL | Más | Idő |
|---|---|---|---|---|---|---|---|---|---|
