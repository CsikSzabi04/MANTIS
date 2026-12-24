# MANTIS – felépítés

Helyben futó diagnosztikai program: megadsz egy projektmappát, a MANTIS feltérképezi, megkeresi a hibáit, jóváhagyás után elkülönítve elindítja, és rangsorolt jelentést ad.

| Mappa | Mire ad választ |
|---|---|
| [01-tech-stack](01-tech-stack/dontes.md) | Milyen technológiára épül, és miért |
| [02-modulok](02-modulok/README.md) | Melyik modul mit csinál, hogyan bővíthető |
| [03-izolacio](03-izolacio/README.md) | Mitől véd a futtatás, és mitől nem |
| [04-kinezet](04-kinezet/README.md) | Arculat, színek, képernyők |
| [05-adatmodell](05-adatmodell/README.md) | Találat, súlyosság, pontszám, jelentésformátum |
| [06-lumen](06-lumen/README.md) | Mi jött át a LUMEN-ből, mi változott |
| [07-utemterv](07-utemterv/README.md) | Mi kész, mi következik |
| [piaci_programok](piaci_programok/README.md) | Mit tudnak a versenytársak, és hogyan érjük utol őket (terv három AI-ra) |

## Az út a mappától a jelentésig

```
projektmappa
   │  csak olvasás
   ▼
Feltérképezés → Függőségek → Titkok → Szabályok → Szintaxis → Felesleges fájlok
   │                                                             │
   │  jóváhagyás után                                            ▼
   └─► munkamásolat → homokozó → kimenet, portok, HTTP ──► Jelentés (HTML, MD, JSON) + összegzés (MD)
```

## Forrásfa

```
src/core/      motor (Mantis.Core.dll) – felület nélkül; benne Ai/: Auri véleménye (alapból kikapcsolva)
src/cli/       mantis-cli.exe – parancssor, CI
src/app/       MANTIS.exe – ablak és az öt saját fül
src/lumen/     a LUMEN-ből áthozott Fejlesztői Hub és Terminál
rules/         biztonsági szabályok és javítási receptek (fixes/), szerkeszthető JSON
analyzers/     JS/TS-, Python- és könnyített C#/PHP/Java/Go-adatfolyam-elemző, a szabályok szövegei (kinds.json), a csomagolt TypeScript
tests/         mintaprojektek és végponttól végpontig tesztek
dist/          a lefordított program; dist/data a jelentések és beállítások
```

**Függési irány:** `app` és `cli` → `core`. A motor nem tud a felületről, ezért ugyanazt az eredményt adja ablakból és parancssorból.
