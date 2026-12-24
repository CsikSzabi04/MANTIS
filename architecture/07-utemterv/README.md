# Ütemterv

## Kész (0.1 – MVP)

Feltérképezés, függőségek, titkok, 29 szabály, szintaxis, felesleges fájlok, izolált futtatás, portok és HTTP-próba, HTML/MD/JSON jelentés, összegzés javítási receptekkel, megnyitás szerkesztőben, ablakos és parancssoros változat, Hub, Terminál.

## Kész (0.2)

Adatfolyam-követés (JS/TS, Python), szivárgáskeresés a git-előzményekben és a kiadott fájlokban, adatbázisjogok és beállítások ellenőrzése, kapcsolati térkép, kattintható fájlok, lépések és sebezhetőség-kódok, a közvetett csomagok behozatali útja.

## Kész (0.3)

Adatfolyam C#, PHP, Java és Go kódhoz (könnyített), üzleti és játéklogika, „Amit embernek kell átnéznie” lista, több ártalmatlan ellenőrzés a futó programon (süti, CORS, hibakereső mód, API-leírás, forrástérkép), kevesebb téves riasztás egy valódi projekt visszajelzése alapján, új pontszám.

**0.3.1:** második pontossági kör ugyanazon a projekten: köztes jogosultság-ellenőrzések, elszigetelt iframe, útvonalhoz kötött CSP, szövegben lévő kód kihagyása, javított szülőcsomag keresése, az elavult csomag infó.

## Kész (0.4)

Auri véleménye: alapból kikapcsolt második vélemény a biztonsági találatokról egy nyelvi modelltől, kitakart titkokkal. Terv a piaci programok utolérésére.

## Következő lépések

A részletes terv a [piaci_programok/odavezeto-ut](../piaci_programok/odavezeto-ut/README.md) mappában van: szakaszok, kapuk, és három AI feladatai. A korábbi lista tételei ott ezek:

| Korábbi tétel | Feladat |
|---|---|
| Összevetés az előző vizsgálattal | T1 |
| Erősebb izoláció | T11 |
| Találat elfogadása | T2 |
| Mélyebb elemzés (C#-típusok, PHP `include`) | E5, E9 |
| Angol és német felület | T10 |
| LUMEN AI-eszközök | T9 |

**Változatlan döntés:** a MANTIS szándékosan nem küld támadó bemenetet a futó alkalmazásnak. Erre külön eszköz való (például OWASP ZAP), saját tesztkörnyezetben; a jelentését a T7 hozza be.
