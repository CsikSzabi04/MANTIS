## Letöltés

1. Töltsd le lent a **MANTIS-win-x64.zip** fájlt, és csomagold ki egy írható mappába.
2. Indítsd el a **MANTIS.exe**-t. Telepíteni nem kell, rendszergazdai jog sem kell hozzá.

Windows 10/11, 64 bit. Ha a SmartScreen figyelmeztet (a program nincs aláírva): **További információ → Futtatás mindenképpen**.

A pontos elemzéshez Node.js (JavaScript/TypeScript, C#, PHP, Java, Go) és Python (Python-kód) kell a gépen. Nélkülük is fut, de ott csak szövegmintákat keres.

## Új a 0.4.0-ban: Auri véleménye

A Jelentés fülön a **✨ Auri** gombbal egy nyelvi modell második véleményt ad a biztonsági találatokról: szerinte valódi-e a hiba, miért, és hogyan javítható.

- **Alapból ki van kapcsolva.** Saját, ingyenes kulcs kell hozzá: [AuriGPT](https://aurigpt.vercel.app), ☰ → API. Egyszer kell beírni; csak a te gépeden tárolódik, titkosítva.
- **Kód csak akkor megy ki a gépedről, ha megkérdezed:** a találat környezete, kitakart titkokkal, az AuriGPT-hez és onnan a Groqhoz. A „Mit küld?” gomb pontosan megmutatja. A kitakarás nem tökéletes, bizalmas kódnál ne használd.
- **Tévedhet,** ezért a találatokat nem rejti el, és a súlyosságukon sem változtat.

## Mit tud

- Adatfolyam-követés hét nyelven: SQL-, parancs- és szkript-befecskendezés, útvonal-kitörés, SSRF, fájl- és sorpontosan
- Titok- és adatszivárgás, adatbázis-szabályok (RLS), kapcsolati térkép
- Üzleti és játéklogika, külön listával arról, amit embernek kell átnéznie
- Sebezhető és elavult csomagok (npm, PyPI, NuGet)
- Elkülönített futtatás, élő megfigyelés, összegzés `.md` fájlban a javítás módjával
- Fejlesztői Hub és terminál a LUMEN-ből

---

**English:** unzip anywhere and run `MANTIS.exe`. No install or admin rights needed. Windows 10/11 x64. The analysis tabs are in Hungarian. New in 0.4.0: an optional AI second opinion on security findings (off by default, needs your own free key; sends the code around a finding, with recognised secrets removed, only when you ask).
