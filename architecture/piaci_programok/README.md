# Piaci programok és a MANTIS

Mit tudnak a versenytársak, amit a MANTIS még nem, és hogyan érjük utol őket. A terv legalább három, egyszerre dolgozó AI-ra készült: **[odavezeto-ut](odavezeto-ut/README.md)**.

Minden mappában egy hiánylista van. Az utolsó oszlop annak a feladatnak az azonosítója, amely a hiányt megszünteti (E = Elemző, C = Csomagok, T = Termék).

| Program | Miben a legerősebb | A MANTIS lemaradása |
|---|---|---|
| [CodeQL](codeql/README.md) | adatfolyam típusokkal, a mélység mércéje | nagy |
| [Semgrep](semgrep/README.md) | sok nyelv, sok szabály, könnyen bővíthető | nagy; az ingyenes változattal szemben kisebb |
| [Snyk](snyk/README.md) | elért és nem elért sebezhető csomagok | nagy |
| [Socket](socket/README.md) | kártékony csomagok viselkedés alapján | nagy |
| [Gitleaks](gitleaks/README.md) | titokformák | nagy, de olcsón behozható |
| [TruffleHog](trufflehog/README.md) | kipróbálja, él-e a kulcs | nagy |
| [Trivy](trivy/README.md) | infrastruktúra, konténer, SBOM | nagy |
| [OSV-Scanner](osv-scanner/README.md) | csomagvilágok, frissítési terv | közepes |
| [SonarQube](sonarqube/README.md) | minőségi kapu, változás követése | közepes; adatfolyamban az ingyenes változatánál a MANTIS többet tud |
| [Aikido](aikido/README.md) | minden egy helyen, kevés zaj | közepes |
| [ZAP](zap/README.md) | futó oldal vizsgálata | az aktív rész szándékosan kimarad |
| [Burp](burp/README.md) | kézi behatolásvizsgálat | más műfaj |

## Mit jelent az, hogy „jobb”

Mindenben mindenkit megelőzni nem reális cél: ezeket nagy csapatok fejlesztik évek óta. Ezért a cél mérhető, területenként:

1. **Utolérni** azt, ami saját fejlesztésű webprogramnál számít: JS/TS- és Python-kód, csomagok, titkok, beállítások. Mérce: azonos kódon legalább annyi valódi találat, és nem több téves.
2. **Megelőzni** őket ott, ahol gyengék: Supabase/PostgreSQL-jogok összekötve a kóddal, üzleti és játéklogika, minden helyben és egy ablakban, magyarul, a javítás módjával.
3. **Behozni a jelentésüket** ott, ahol nem versenyzünk (aktív támadópróba, konténerkép).

**Nem cél:** felhőfiókok vizsgálata, mobilappok, vállalati beléptetés, 35 nyelv, támadó kérések küldése.

## Mit szabad átvenni

| Szabad, a licenc szövegével és a `THIRD-PARTY.md` bővítésével | Csak ötletnek | Tilos |
|---|---|---|
| Gitleaks (MIT), trivy-checks (MIT), a CodeQL lekérdezései (MIT), OSV-Scanner, Trivy, ZAP, ossf/malicious-packages (Apache-2.0), web-tree-sitter (MIT), Roslyn (MIT) | TruffleHog (AGPL-3.0), SonarQube (LGPL-3.0), Semgrep motor (LGPL-2.1), Snyk, Socket, Aikido, Burp | A Semgrep szabályai (Semgrep Rules License) és a CodeQL parancssori programja a MANTIS-hoz csomagolva |

A számok a gyártók saját oldalairól valók, 2026-12-23-i állapot. Ahol a gyártó magát dicséri, ott ez jelölve van.
