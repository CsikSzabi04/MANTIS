# Socket

A kártékony csomagokat keresi: nem az ismert hibákat nézi, hanem azt, **mit csinál** a csomag.

**Átvehető belőle:** zárt termék. Nyílt pótlás: az `ossf/malicious-packages` adatbázis (Apache-2.0), amelynek jelzéseit az OSV.dev-en át már ma is látjuk.

## Amit tud, és a MANTIS még nem

| Ő tudja | A MANTIS ma | Feladat |
|---|---|---|
| Hálózatot, shellt, fájlrendszert vagy környezeti változót használ-e a csomag | Nem néz bele a csomagba | C6 |
| A telepítő szkript tartalmát is értékeli | Csak jelzi, hogy van ilyen | C6 |
| Elgépelt nevű csomag (typosquat) | Nincs | C6 |
| Összezavart kód, nagy entrópiájú szövegek | Csak a saját kódban figyel a rejtett karakterekre | C6 |
| Friss kiadás, új vagy eltűnt szerző | Nincs | C6 |
| Eltérés a regiszter leírója és a csomag tartalma között | Nincs | C6 |
| 70-féle ellátásilánc-jelzés, ebből npm-hez 27 | 7–8 ilyen szabály (elavult forrás, telepítő szkript, ismert kártevő…) | C6 |

## Akkor értük utol

A telepített `node_modules` vizsgálata futtatás nélkül megmondja, melyik csomag nyúl hálózathoz vagy shellhez, és mindegyik saját készítésű kártevőmintát jelzi.

Forrás (2026-12-23): [jelzések listája](https://docs.socket.dev/docs/issues-list)
