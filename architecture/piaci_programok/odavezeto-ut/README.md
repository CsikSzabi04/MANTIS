# Odavezető út

Legalább három AI dolgozik egyszerre, mindegyik a saját területén, a saját fájljain. Határidő helyett **kapuk** vannak: a következő szakasz akkor indul, ha a mért szám megvan.

| Fájl | Kinek |
|---|---|
| [kozos-szabalyok.md](kozos-szabalyok.md) | mindenkinek, **ezt olvasd el először** |
| [ai-1-elemzo.md](ai-1-elemzo.md) | AI-1: kódelemzés (E feladatok) |
| [ai-2-csomagok.md](ai-2-csomagok.md) | AI-2: csomagok, titkok, beállítások (C feladatok) |
| [ai-3-termek.md](ai-3-termek.md) | AI-3: alapozás, mérés, felület, CI, összefésülés (A és T feladatok) |
| [meres.md](meres.md) | hogyan mérünk, mi a kapu |

## Szakaszok

| Szakasz | AI-1 Elemző | AI-2 Csomagok | AI-3 Termék |
|---|---|---|---|
| **0. Alap** | E1 | C1 előkészítése új fájlban | A1–A7 |
| **1. Gyors nyereség** | E2, E3, E4 | C1, C2, C3, C4 | T1, T2, T3, T4 |
| **2. Mélység** | E8 (elsőként), E5, E9 | C6, C7, majd C5 | T5, T6, T7, T12 |
| **3. Előzés** | E10, E7, E6 | C10, C8, C9 | T8, T9, T10, T11 |
| **4. Bizonyítás** | a hibák javítása | a hibák javítása | teljes mérés, kiadás |

A 0. szakaszban AI-1 és AI-2 csak új fájlt hoz létre, mert AI-3 közben a közös fájlokat bontja szét. A C5 az E8-ra vár, ezért az E8 az első a 2. szakaszban.

## Kapuk

| Kapu | Mi kell hozzá |
|---|---|
| **0 → 1** | Minden mostani teszt jó. A mintaprojektek jelentése a szétbontás előtt és után azonos. Az `eredmenyek.md` tartalmazza a MANTIS és az ingyenes versenytársak kiinduló számait. |
| **1 → 2** | JS/TS és Python: pontszám ≥ Semgrep CE. Titkok: ≥ Gitleaks. A `teves` minta tiszta. |
| **2 → 3** | JS/TS és Python: legfeljebb 10 ponttal a CodeQL alapkészlete mögött. Java: ≥ Semgrep CE. Csomagok: a lista egyezik az OSV-Scannerével, vagy minden eltérésnek van leírt oka. |
| **3 → 4** | JS/TS: ≥ a CodeQL alapkészlete. Supabase- és logikai mintákon a MANTIS több valódi hibát talál, mint bármelyik mért versenytárs. |
| **Kiadás** | A vak készleten is tartja a számokat. Három valódi projekten a „biztos” találatok legalább 95%-a kézzel ellenőrizve valódi. |

Ha egy kapu nem teljesül, nem lazítjuk a számot: megkeressük az okát, és ha a cél volt rossz, azt a felhasználó dönti el.

## Három AI, két szem elve

A saját munkáját senki nem fogadhatja el. A 0.3-as változatnál is egy másik AI bírálata találta meg azokat a téves riasztásokat, amelyeket a saját tesztek átengedtek.

| Aki készítette | Aki ellenőrzi |
|---|---|
| AI-1 | AI-2 |
| AI-2 | AI-3 |
| AI-3 | AI-1 |

Az ellenőrző olyan kódon próbál **öt téves riasztást és öt kihagyott hibát** találni, amelyet a készítő nem használt. Amit talál, mintaként bekerül a tesztekbe.

**Több AI esetén:** a negyedik csak ellenőriz és mér, kódot nem ír. Az ötödik átveszi AI-2-től a C7-et és a C10-et, vagyis a `Config.cs`, a `Database.cs` és az `Iac/` gazdája lesz.

## Indítás

1. Az `architecture` mappa legyen commitolva, különben a munkamásolatokból hiányzik a terv.
2. Minden AI saját munkamásolatot kap. A `dist` mappájuk is külön lesz, így a felhasználó programja és jelentései érintetlenek:

```powershell
git worktree add D:\Projectss\mantis-ai1 -b ai1/elemzo
git worktree add D:\Projectss\mantis-ai2 -b ai2/csomagok
git worktree add D:\Projectss\mantis-ai3 -b ai3/termek
mkdir D:\Projectss\mantis-kozos, D:\Projectss\mantis-kozos\keresek, D:\Projectss\mantis-kozos\ellenorzes
```

3. Nyiss mindegyik mappában egy AI-munkamenetet, és másold be a saját fájljának elején lévő indító szöveget.

## Amiről a felhasználó dönt

| Kérdés | Mikor kell | Miért |
|---|---|---|
| Letölthetők-e a mérőkészletek és a versenytársak (Semgrep, CodeQL, Gitleaks, Trivy, OSV-Scanner)? | 0. szakasz | külső programok kerülnek a gépre |
| Legyen-e élő kulcspróba (C9)? | 3. szakasz | a kulcs elmegy a saját kiállítójához |
| Milyen licencet kapjon a MANTIS? | 1. szakasz előtt | az átvett szabályok miatt is rendezni kell |
| Legyen-e aláírás a programon? | kiadás | pénzbe kerül, cserébe a SmartScreen-figyelmeztetés idővel eltűnik |
| Feltöltés és kiadás a GitHubra | minden alkalommal | AI magától nem tölt fel |
