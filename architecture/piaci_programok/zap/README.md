# OWASP ZAP

Ingyenes vizsgáló futó weboldalakhoz. Passzív része csak figyel, aktív része támadó kéréseket küld.

**Átvehető belőle:** a passzív szabályok gondolatmenete és a kód (Apache-2.0), forrásmegjelöléssel.

## Amit tud, és a MANTIS még nem

| Ő tudja | A MANTIS ma | Feladat |
|---|---|---|
| Kb. 190 passzív jelzésfajta | Kb. 11 ártalmatlan ellenőrzés a futó programon | T12 |
| Bejárja az oldalt, a JavaScript által rajzoltat is | A felismert GET-végpontokat próbálja | T12 |
| Bejelentkezve is vizsgál | Nincs | T12 |
| Aktív próba, kb. 130 jelzésfajta | **Szándékosan nincs:** a MANTIS nem küld támadó bemenetet | T7: a ZAP jelentését hozzuk be |

## Akkor értük utol

A passzív jelzések közül minden, ami saját fejlesztésű webprogramnál számít, megvan. A behozott ZAP-találat mellett ott áll a forrásfájl és a sor.

Forrás (2026-12-23): [jelzések listája](https://www.zaproxy.org/docs/alerts/) · [alapvizsgálat](https://www.zaproxy.org/docs/docker/baseline-scan/)
