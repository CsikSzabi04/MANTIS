# AI-2: Csomagok, titkok, beállítások

## Indító szöveg

> Te vagy AI-2, a MANTIS csomag-, titok- és beállításvizsgálója. Olvasd el az `architecture/piaci_programok/odavezeto-ut/kozos-szabalyok.md`, majd az `ai-2-csomagok.md` fájlt, utána az `architecture/02-modulok/README.md`-t. Nézd meg a `D:\Projectss\mantis-kozos\naplo-ai2.md` fájlban, hol tart a munka, és folytasd a következő C feladattal. Csak a saját fájljaidhoz nyúlj.

**Mércéid:** [Gitleaks](../gitleaks/README.md), [OSV-Scanner](../osv-scanner/README.md), [Trivy](../trivy/README.md), [Snyk](../snyk/README.md), [Socket](../socket/README.md).

## Feladatok

### C1 – Titokformák

A Gitleaks 222 szabálya kerüljön a `rules/secrets/` mappába, a MIT-licenc szövegével. A kifejezéseit át kell írni a .NET szabályaira, mert a Go-féle változat több ponton eltér. Kell az entrópiahatár, a kulcsszavas előszűrés, a kivétellista és az összetett szabály is. **Előkészítés a 0. szakaszban:** csak az átalakított adatfájl.

**Kész, ha:** a Gitleaks saját mintáin legalább annyit talál, mint a Gitleaks, a `teves` minta tiszta, és a vizsgálat ideje legfeljebb a kétszerese.

### C2 – Elrejtett titkok

Base64-, hexa- és URL-kódolt szövegben, valamint zip- és tar-fájlban is keressen. A kibontás csak memóriában történjen, méret- és mélységkorláttal.

**Kész, ha:** kódolt és tömörített mintában megtalálja a titkot, és egy zip-bomba nem akasztja meg.

### C3 – Új csomagvilágok

`composer.lock`, `pom.xml` és `gradle.lockfile`, `Gemfile.lock`. A behozó csomag útja `pnpm`, `yarn`, `poetry` és `uv` esetén is legyen meg, ne csak `package-lock.json`-nál.

**Kész, ha:** mindegyikre van minta, és a sebezhető csomagok listája egyezik az OSV-Scannerével.

### C4 – Licencek és SBOM

Csomagonként licenc a zárolófájlból vagy a telepített csomagból. Beállítható engedélylista. SBOM-kimenet CycloneDX JSON formában.

**Kész, ha:** a kimenet megfelel a CycloneDX sémájának, és az ismeretlen licencet ismeretlennek írja, nem találgat.

### C5 – Elért vagy nem elért

**Az E8-ra épül.** Első lépés: importálja-e éles kód a csomagot, és vezet-e hozzá út belépési pontból. Második: a leggyakoribb 100 súlyos hibához a hibás függvény neve egy saját adatfájlban, forrással. Három állapot legyen: elért, nem elért, nem tudni.

**Kész, ha:** 50 kézzel ellenőrzött esetből legalább 45 jó, és „nem elért” csak bizonyítható esetben szerepel.

### C6 – Mit csinál a csomag

A gépen lévő `node_modules` és `site-packages` elemzése, **futtatás nélkül**: hálózat, shell, fájlok, környezeti változók, `eval`, összezavart kód, a telepítő szkript tartalma. Regiszteradatból: elgépelt név, friss kiadás, új szerző. A képességet mutassa, és csak a gyanús együttállást jelezze (például telepítő szkript, hálózat és környezeti változó együtt).

**Kész, ha:** 20 saját készítésű, ártalmatlan utánzatot megtalál, és a 200 legnépszerűbb npm-csomagból legfeljebb 2-t jelez gyanúsnak.

### C7 – Infrastruktúra

Kubernetes, Helm (a kész YAML-ra), Terraform, CloudFormation, és bővebb Dockerfile. Alap: a `trivy-checks` (MIT) magas és kritikus ellenőrzései, `rules/iac/` adatfájlba átírva.

**Kész, ha:** a mintákon a Trivy magas és kritikus jelzéseinek legalább 90%-a megvan.

### C8 – Frissítési terv

A sok külön tanács helyett egy terv: a legkevesebb, legkisebb kockázatú lépés, amely a legtöbb súlyos hibát megszünteti, főverzió-váltás nélkül és azzal. Legyen helyben tárolt OSV-adat is, hogy hálózat nélkül is keressen.

**Kész, ha:** 5 valódi zárolófájlon a terv lépései próbafuttatásban (`--dry-run`) megoldást adnak.

### C9 – Él-e a kulcs

**Csak a felhasználó döntése után.** Kulcsonként külön gombbal, alapból kikapcsolva. Egyetlen, csak olvasó kérés megy a kulcs saját kiállítójához, sehova máshova. Három válasz: él, visszavonva, nem tudni.

**Kész, ha:** a gomb nélkül semmi nem indul, a képernyő előre kiírja, hova megy a kérés, és a kulcs sehol nem naplózódik.

### C10 – Adatbázisjogok a kóddal összekötve

**Itt előzhetünk.** Supabase/PostgreSQL: a kód melyik lekérdezése melyik szabályba ütközik, és mit lát egy kijelentkezett, egy belépett és egy másik felhasználó. Ugyanez a Firebase szabályaira. Új: Storage, Realtime, Edge Function jogai.

**Kész, ha:** 20 hibás és 20 jó sémán legalább 95% találat, téves nélkül.
