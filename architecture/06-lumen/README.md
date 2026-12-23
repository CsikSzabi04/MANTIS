# Ami a LUMEN-ből jött

Forrás: [LUMEN](https://github.com/CsikSzabi04/LUMEN). **Másolat:** az eredeti LUMEN változatlan, mindkét program futhat egyszerre.

| Rész | Hová | Változás |
|---|---|---|
| Fejlesztői Hub (`DevHub*.cs`) | `src/lumen/devhub` | zöld színek; új **🔍 MANTIS vizsgálat** gomb a projekteknél |
| Terminál (`terminal/*.cs`, LUMEN AI-jal) | `src/lumen/terminal` | új „Mantis” színtéma; saját WebView2-mappa; átirányított kimenetű szülőnél is működik |
| Görgetősáv, menü | `src/lumen` | zöld kiemelés |
| Nyelvkezelés (`Loc.cs`, `lang.tsv`) | `src/core`, `lang` | alapból a Windows nyelve |
| Ablakkeret, logó, ikon | `src/app/App.cs`, `build` | újraírva a LUMEN mintájára |

A beállítások külön élnek (`dist/data`), a LUMEN projektlistája nem jött át. Közös maradt a `%LOCALAPPDATA%\Lumen` alatti AI-kulcs és hangmodell.

Nem jött át: memóriatisztító, feladatkezelő, analitika, iOS Glass UI, dokk.
