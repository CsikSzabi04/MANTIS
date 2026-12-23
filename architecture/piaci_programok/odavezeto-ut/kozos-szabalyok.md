# Közös szabályok

Minden AI-ra érvényes. Ha egy feladat ütközik velük, állj meg, és kérdezz.

## Biztonság

- **Idegen kódot soha ne futtass.** A mérőkészletek, a letöltött csomagok és a versenytársak mintái csak elemzésre valók: nincs `npm install` a mappájukban, nincs build, nincs teszt. Csomagot `npm pack` paranccsal, a projekteken kívüli üres mappába tölts.
- **Támadó bemenetet küldő modul nem készül**, semmilyen formában. A futó programon csak ártalmatlan GET-kérés mehet. Aki aktív próbát akar, ZAP-ot használ, és a jelentését behozza (T7).
- **Hálózatra csak csomagnév és változat mehet.** Forráskód, fájlnév, projektnév, titok nem. Egyetlen kivétel a C9, kulcsonkénti jóváhagyással.
- Titok értéke nem kerülhet jelentésbe, naplóba, tesztbe vagy commitba. Tesztbe csak kitalált érték való.
- A felhasználó projektjeit csak olvasd. A `dist\data` az ő jelentéseit tartalmazza: ne töröld, ne töltsd fel.
- Csak olyan folyamatot állíts le, amelyet te indítottál, azonosító (PID) szerint.

## Kinek melyik fájlja

| Gazda | Fájlok |
|---|---|
| **AI-1** | `analyzers/` (a `typescript` mappát nem módosítja), `Analysis/Flow.cs`, `Logic.cs`, `Syntax.cs`, `rules/web.json`, `rules/python-dotnet.json` |
| **AI-2** | `src/core/Dependencies/`, `Analysis/Rules.cs`, `Leaks.cs`, `Config.cs`, `Database.cs`, `DeadFiles.cs`, új: `Analysis/Iac/`, `rules/secrets/`, `rules/iac/` |
| **AI-3** | `src/app/`, `src/cli/`, `src/lumen/`, `lang/`, `src/core/Reporting/`, `Runtime/`, `Discovery/`, `Connections.cs`, `Engine.cs`, `Model.cs`, `Build.ps1`, `.github/`, `tests/Run-Tests.ps1`, `tests/meres/` |

A `src/core` többi közös fájlja AI-3-é. A `tests/parts` és a `tests/fixtures` mappában mindenki a saját fájljait írja, a `fixtures/teves` mintát mindenki bővítheti.

Más fájljába ne írj. Ha kell belőle valami, kérd: egy `keresek\<azonosító>.md` fájl a közös mappában, benne, mit, miért és milyen formában. A gazda ezt a saját feladatai elé veszi.

## Közös mappa

A munkamásolatok nem látják egymás el nem mentett fájljait, ezért az üzenetek a repón kívül, a `D:\Projectss\mantis-kozos` mappában vannak:

| Fájl | Mire való |
|---|---|
| `naplo-ai1.md`, `naplo-ai2.md`, `naplo-ai3.md` | ki hol tart; mindenki csak a sajátját írja, és ha még nincs, létrehozza |
| `keresek\` | kérés más gazdájú fájlhoz; a gazda a végére írja a választ |
| `ellenorzes\<feladat>.md` | az ellenőrző AI eredménye: elfogadva, vagy mi a baj |

Minden munkamenet elején olvasd át mind a hármat. Más ágát így nézed meg: `git switch --detach ai1/E4-hianyzo-hibafajtak`.

## Hogyan dolgozz

- Egy feladat = egy ág = egy lezárt változás. Ágnév: `ai1/E4-hianyzo-hibafajtak`.
- Új szabályhoz **előbb a minta, aztán a kód**: egy sor, ahol jeleznie kell (`RES: <szabály>`), és egy hasonló, biztonságos sor, ahol nem.
- Javításnál mutasd meg, hogy a teszt a régi kóddal bukik.
- **Bukó teszthez ne a tesztet igazítsd.** Ha tényleg a teszt a rossz, írd le, miért.
- A téves riasztás drágább, mint a kihagyott hiba. Ha nem bizonyítható, „gyanú” legyen, vagy átnézendő.
- Amit nem próbáltál ki, arról írd le, hogy nem próbáltad ki.
- A `main` ágba csak AI-3 fésül össze, helyben, ellenőrzés után. Feltölteni és kiadni csak a felhasználó engedélyével szabad.

## Műszaki tudnivalók

- C# 5 és .NET Framework 4.8, a Windowsban lévő `csc.exe`-vel. Nincs `?.`, `$""`, `nameof`, `out var`.
- Új kódban egy sor egy utasítás, legfeljebb 160 karakter. A mostani, több száz karakteres sorokon két ág összefésülése mindig ütközik; a régi sorokat csak a gazdájuk tördelje, külön commitban.
- Fordítás: `powershell -NoProfile -File Build.ps1`. Tesztek: `tests\Run-Tests.ps1 -Part <rész>`; a részek függetlenek, futtasd őket párhuzamosan.
- A felület és a jelentés szövege magyar, tegező és rövid. A szabály mondja meg: mi a baj, miért, mivel javítható.
- **Ismert csapdák:** UTF-8 konzolon a .NET BOM-ot ír a gyermekfolyamat bemenete elé (a `kodlap` teszt figyeli). A GitHub gépén a `TEMP` rövid, `RUNNER~1` alakú útvonal. A projektmappa nevében vessző és `&` van, mindig tedd idézőjelbe. Reguláris kifejezéshez mindig adj időkorlátot.

## Mikor kész egy feladat

1. A „kész, ha” feltétele teljesül, és ezt mérés vagy teszt mutatja.
2. Minden tesztrész jó, a `teves` minta tiszta.
3. A mérés pontszáma egyik területen sem romlott.
4. A másik AI ellenőrizte (öt téves, öt kihagyott).
5. A `02-modulok` leírása és a versenytárs hiánylistája frissült: a behozott sor kikerül a táblázatból.
6. A saját naplódban három sor: mi készült el, mi a mért hatása, mi maradt nyitva.
