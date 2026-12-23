# AI-1: Elemző

## Indító szöveg

> Te vagy AI-1, a MANTIS kódelemzője. Olvasd el az `architecture/piaci_programok/odavezeto-ut/kozos-szabalyok.md`, majd az `ai-1-elemzo.md` fájlt, utána az `architecture/02-modulok/README.md`-t. Nézd meg a `D:\Projectss\mantis-kozos\naplo-ai1.md` fájlban, hol tart a munka, és folytasd a következő E feladattal. Csak a saját fájljaidhoz nyúlj.

**Mércéd:** [CodeQL](../codeql/README.md) és [Semgrep](../semgrep/README.md). A célod, hogy a kód valódi hibáit legalább olyan jól megtaláld, mint ők, kevesebb zajjal.

## Feladatok

### E1 – Lefedettségi lista

Vedd végig a CodeQL JS/TS- és Python-lekérdezéseit. Mindegyikhez egy sor a `lefedettseg-js.md` és a `lefedettseg-py.md` fájlban: CWE, megvan / részben / nincs / nem kell (indokkal), melyik MANTIS-szabály.

**Kész, ha:** mind a kb. 150 lekérdezésnek van sora, és a „nincs” sorok fontossági sorrendben állnak. Ez az E4 munkalistája.

### E2 – Források és veszélyes hívások adatfájlban

A három elemző kódjába írt listák kerüljenek ki az `analyzers/models/<nyelv>/<könyvtár>.json` fájlokba: mi hoz be külső adatot, mi veszélyes hívás, mi tisztít, mi adja tovább.

**Kész, ha:** egy új könyvtár kód nélkül felvehető, és a tesztek eredménye változatlan.

### E3 – Keretrendszerek

JS/TS: Express, Next.js (App Router, Server Action, middleware), Fastify, NestJS, Hono, tRPC. Python: Django és DRF, Flask, FastAPI, SQLAlchemy. Ismerd a köztes réteget is: mi fut le a kezelő előtt, és mit garantál (bejelentkezés, ellenőrzött séma, például zod vagy Pydantic).

**Kész, ha:** keretrendszerenként legalább 8 hibás és 8 biztonságos minta jó.

### E4 – Hiányzó hibafajták

Az E1 „nincs” sorai. Biztosan köztük van: gyenge véletlenszám és kivonat, valamint `Secure` nélküli süti Javában, C#-ban, PHP-ban és Góban; megbízhatatlan adat a munkamenetben (CWE-501). Kell egy **könyvtármód** is: ha a projekt csomag, az exportált függvények paramétere is külső adat, legfeljebb „valószínű” bizonyossággal.

**Kész, ha:** JS/TS-ben és Pythonban a pontszám ≥ Semgrep CE (1. kapu).

### E5 – Valódi értelmező minden nyelvhez

A `lite-flow.js` saját szövegbontóját váltsa fel a tree-sitter (`web-tree-sitter`, MIT), WASM-ként, a meglévő Node-folyamatban. Utána jöhet a fájlok közti követés C#, PHP (`include`), Java és Go nyelven.

**Kész, ha:** a `adatfolyam-tobbnyelv` minta változatlanul jó, a fájlokon átívelő új minták is, és Javában a pontszám ≥ Semgrep CE.

### E6 – Új nyelvek

Sorrend: Kotlin, Ruby, Rust. Csak az E5 után, ugyanarra az alapra.

**Kész, ha:** nyelvenként a tíz legfontosabb hibafajtára van jó és rossz minta.

### E7 – Szabály kódmintával

Saját szabály a kód szerkezetére, például `exec($X)`, ahol `$X` külső adat. Saját formátum legyen, ne a Semgrepé.

**Kész, ha:** egy szabály megírható JSON-ban, és szóköz, sortörés vagy átnevezett változó nem rontja el.

### E8 – Hívási gráf a többieknek

Az elemző adja ki a `graph.json`-t: fájlonként az importált csomag és függvény, a függvények, a köztük lévő hívások és a belépési pontok. **AI-2 erre vár a C5-höz**, ezért az alakját vele egyeztesd.

**Kész, ha:** leírt formátum, és a mintaprojekten kézzel ellenőrzött, helyes gráf.

### E9 – Típusok

JS/TS-ben a típusellenőrző teljes használata (melyik osztály metódusa hívódik). C#-hoz Roslyn (MIT), ha a gépen van .NET SDK; ha nincs, marad az E5.

**Kész, ha:** az interfészen és öröklésen átmenő minták jók, és egy 100 000 soros projekt vizsgálata belefér az időkorlátba.

### E10 – Üzleti és játéklogika adatfolyammal

**Itt előzhetünk.** A `Logic.cs` szabályai ne szövegmintára, hanem az adatútra épüljenek: a kliens adta ár, pontszám vagy szerepkör ellenőrzés nélkül jut-e az adatbázisba. Legyen benne a lejátszható pontküldés, a kétszer felhasználható kupon és jutalom, az ellenőrizetlen állapotváltás.

**Kész, ha:** 30 hibás és 30 jó mintán legalább 90% találat, legfeljebb 5% téves.
