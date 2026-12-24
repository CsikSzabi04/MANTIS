# LUMEN MANTIS

Helyi projekt-diagnosztika: feltérképezés, hibakeresés, biztonsági rések adatfolyam-követéssel, titok- és adatszivárgás, üzleti és játéklogika, kapcsolati térkép, elkülönített futtatás, jelentés. Windows 10/11.

## Letöltés

**[⬇ MANTIS letöltése (Windows, 64 bit)](https://github.com/CsikSzabi04/MANTIS/releases/latest/download/MANTIS-win-x64.zip)** · [minden kiadás](https://github.com/CsikSzabi04/MANTIS/releases)

Csomagold ki egy írható mappába, és indítsd el a `MANTIS.exe`-t. Telepíteni nem kell. Ha a SmartScreen figyelmeztet, mert a program nincs aláírva: **További információ → Futtatás mindenképpen**.

![Jelentés](https://raw.githubusercontent.com/CsikSzabi04/MANTIS/main/architecture/04-kinezet/kepek/3-jelentes.png)

## Fordítás és parancssor

```powershell
.\Build.ps1                 # fordítás, telepíteni nem kell semmit
.\dist\MANTIS.exe           # ablakos program
.\dist\mantis-cli.exe scan C:\projekt --offline              # parancssor
.\dist\mantis-cli.exe scan C:\projekt --run --fail-on high   # futtatással; CI-ben 1-es kód magas találatnál
.\dist\mantis-cli.exe scan C:\projekt --ai 20               # Auri véleménye is (kulcs: MANTIS_AI_KEY)
.\tests\Run-Tests.ps1 -Part node,python,izolacio,tiszta,adatfolyam,szivargas,kodlap,logika,teves,auri,online
```

A pontos elemzéshez Node.js (JavaScript/TypeScript, C#, PHP, Java, Go) és Python (Python-kód) kell a gépen. Nélkülük is fut, de ott csak szövegmintákat keres, és ezt a jelentés kiírja.

Ha a PowerShell letiltja a szkriptet: `powershell -ExecutionPolicy Bypass -File Build.ps1`.

**Mielőtt futtatsz valamit:** az izoláció az írástól véd, az olvasástól és a hálózattól nem. Részletek: [architecture/03-izolacio](https://github.com/CsikSzabi04/MANTIS/blob/main/architecture/03-izolacio/README.md).

**Auri véleménye (alapból kikapcsolva):** a Jelentés fülön egy nyelvi modell második véleményt adhat a biztonsági találatokról. Csak ekkor megy ki kód a gépedről: a találat környezete, kitakart titkokkal, és csak ha rákattintasz. Részletek: [architecture/02-modulok](https://github.com/CsikSzabi04/MANTIS/blob/main/architecture/02-modulok/README.md#auri-véleménye).

Felépítés, döntések, ütemterv: [architecture](https://github.com/CsikSzabi04/MANTIS/blob/main/architecture/README.md).

Mások munkája és licencei: [THIRD-PARTY.md](THIRD-PARTY.md).

---

**English:** a local project auditor for Windows: data-flow analysis, secret and data leaks, dependency checks, isolated runs. [Download](https://github.com/CsikSzabi04/MANTIS/releases/latest/download/MANTIS-win-x64.zip), unzip, run `MANTIS.exe`. The analysis tabs are in Hungarian.
