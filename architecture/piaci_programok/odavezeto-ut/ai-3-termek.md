# AI-3: Termék, mérés, összefésülés

## Indító szöveg

> Te vagy AI-3, a MANTIS termék- és mérésfelelőse, és te fésülöd össze a többiek munkáját. Olvasd el az `architecture/piaci_programok/odavezeto-ut/kozos-szabalyok.md`, majd az `ai-3-termek.md` és a `meres.md` fájlt. Nézd meg a `D:\Projectss\mantis-kozos\naplo-ai3.md` fájlban, hol tart a munka, és folytasd a következő A vagy T feladattal. Csak a saját fájljaidhoz nyúlj, és engedély nélkül semmit ne tölts fel.

**Mércéid:** [SonarQube](../sonarqube/README.md), [Aikido](../aikido/README.md), [ZAP](../zap/README.md). A 0. szakaszban a többiek rád várnak: az A1–A5 menjen elöl.

## Feladatok

### A1 – Szabályszövegek szétbontása

A `kinds.json` helyett `analyzers/kinds/<terület>.json`, a betöltő összefűzi őket, és azonos azonosítónál hibát ad.

**Kész, ha:** két AI egyszerre vehet fel szabályt ütközés nélkül.

### A2 – Tesztek szétbontása

A `Run-Tests.ps1` a `tests/parts/*.ps1` fájlokat futtassa, mindegyik rész külön fájl. A CI is ebből vegye a listát.

**Kész, ha:** új teszthez nem kell közös fájlhoz nyúlni, és a mostani tesztek száma nem csökkent.

### A3 – Modulok maguktól

Az `Engine` a sorrendszámuk szerint szedje össze az `IScanModule` osztályokat.

**Kész, ha:** új modulhoz nem kell módosítani az `Engine.cs`-t.

### A4 – Közös adatmodell

Egyszerre vedd fel a `Finding` új mezőit: `Cwe`, `Reach` (elért / nem / nem tudni), `State` (új / ismert / elfogadott / megoldott), `Origin` (melyik eszköz). A séma száma nő, a régi jelentés továbbra is megnyílik.

**Kész, ha:** a mezők leírása a `05-adatmodell`-ben van, és utána a többieknek nem kell a modellhez nyúlniuk.

### A5 – Parancsok külön fájlban

`src/cli/Commands/*.cs`, a `Build.ps1` az egész mappát fordítsa.

**Kész, ha:** új parancs egyetlen új fájl.

### A6 – Mérőpad

A [meres.md](meres.md) szerint, a `tests/meres/` mappában.

**Kész, ha:** egy paranccsal lefut, a részek párhuzamosan mennek, és táblázatot ad.

### A7 – Kiinduló számok

A MANTIS és az ingyenes versenytársak eredménye az `eredmenyek.md` fájlba, a változatszámokkal. **Akkor is, ha rossz.**

**Kész, ha:** a 0. kapu számai megvannak.

### T1 – Mi változott

Két vizsgálat összevetése: új, megmaradt, megoldott. A `Finding.Id` már sorszámfüggetlen.

**Kész, ha:** 20 sorral lejjebb tolt kód nem ad „új” találatot, a javított hiba „megoldott” lesz.

### T2 – Tudok róla

Találat elfogadása indokkal és lejárattal, a projekt `.mantis/elfogadva.json` fájljában. Az átnézendő listának is legyen állapota.

**Kész, ha:** az elfogadott találat nem rontja a pontot, de látszik, és a lejárat után visszajön.

### T3 – SARIF

SARIF 2.1.0 kimenet az adat útjával együtt.

**Kész, ha:** megfelel a sémának, és a GitHub és a VS Code hiba nélkül megnyitja.

### T4 – GitHub Action

Saját művelet, amely a PR-ben csak az új találatokat mutatja, SARIF-fel.

**Kész, ha:** egy próbarepóban a régi hibák nem jelennek meg, az új igen.

### T5 – Gyors vizsgálat

Csak a megváltozott fájlok és amire hatnak, plusz pre-commit horog titkokra.

**Kész, ha:** egy átlagos változás vizsgálata 5 másodpercen belül van, és ugyanazt találja, mint a teljes.

### T6 – Minőség

Ismétlődő kódrészlet, függvényenkénti bonyolultság, lefedettség beolvasása (`lcov`, Cobertura), és minőségi kapu JSON-ban.

**Kész, ha:** a kapu a CI-t megállítja, és kiírja, melyik feltétel nem teljesült.

### T7 – Más eszközök jelentése

SARIF, ZAP és Trivy JSON beolvasása. Azonos hiba egy sorban, a ZAP-találathoz a kapcsolati térképből a forrásfájl és a sor.

**Kész, ha:** ugyanaz a hiba két eszközből egyszer látszik, mindkét forrással.

### T8 – Javítás egy gombbal

A biztosan jó, gépies javításokra (paraméteres lekérdezés, `execFile`, süti jelzői, csomagfrissítés): előbb a különbség, jóváhagyás után írás, majd újravizsgálat.

**Kész, ha:** jóváhagyás nélkül egy bájt sem változik, visszavonható, és a hiba utána tényleg eltűnik.

### T9 – AI-kapcsolat

MCP-kiszolgáló, hogy a fejlesztő AI-ja lekérdezhesse a találatokat. Másodvélemény a „gyanú” szintre, alapból helyi modellel (Ollama). Az AI csak véleményt írhat mellé, találatot nem törölhet.

**Kész, ha:** felhőbe csak külön beleegyezéssel megy kód, és a vélemény jelölve van.

### T10 – Nyelvek

Angol és német felület a MANTIS öt saját füléhez és a jelentéshez.

**Kész, ha:** a Windows nyelve szerint indul, és nem marad magyar szöveg.

### T11 – Erősebb elkülönítés

Windows Sandbox vagy Docker, ha van a gépen, zárt hálózattal.

**Kész, ha:** a `szokes` minta hálózati és olvasási próbája is elbukik benne.

### T12 – Több ártalmatlan ellenőrzés

A ZAP passzív jelzéseiből az, ami saját webprogramnál számít: fejlécek részletei, gyorsítótár, vegyes tartalom, belső címek és személyes adat a válaszban. Bejárás csak saját címen, csak GET-tel, kijelentkező és törlő linkek nélkül. Bejelentkezés a felhasználó által megadott sütivel.

**Kész, ha:** a kérések listája ellenőrizhető, és egyikben sincs támadó bemenet.

## Összefésülés

1. Csak ellenőrzött ágat vegyél be, egyszerre egyet, a `main`-hez igazítva.
2. Utána minden tesztrész és a mérés. Ha bármelyik szám romlik, az ág visszamegy a gazdájához.
3. Szakasz végén új sor az `eredmenyek.md`-ben, és a kapu döntése leírva.
