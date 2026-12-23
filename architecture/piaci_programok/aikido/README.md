# Aikido

Fizetős, mindent egyben felhőszolgáltatás. Felfogásban ez áll legközelebb a MANTIS-hoz: sok vizsgáló, egy lista.

**Átvehető belőle:** zárt termék; nyílt darabjai (Opengrep, Safe Chain, Zen Firewall) külön licencűek, átvétel előtt nézd meg őket.

## Amit tud, és a MANTIS még nem

| Ő tudja | A MANTIS ma | Feladat |
|---|---|---|
| Kiszűri a téves riasztásokat, a cég szerint 99%-kal kevesebb marad (reklámadat) | Bizonyossági szintek és átnézendő lista | T9 |
| AI-alapú kódvizsgálat és PR-átnézés | Nincs | T4, T9 |
| Automatikus javítás | Nincs | T8 |
| Ugyanaz a hiba több vizsgálóból egy sorban | Csak a saját moduljai között szűr | T7 |
| Csomag blokkolása telepítés előtt | Nincs | C6 |
| Felhőfiók, eszközök és futás közbeni védelem | Nincs | nem cél |

## Akkor értük utol

A MANTIS egy ablakban összefésüli a saját és a behozott (SARIF, ZAP, Trivy) találatokat, ismétlés nélkül.

Forrás (2026-12-23): [termékoldal](https://www.aikido.dev/)
