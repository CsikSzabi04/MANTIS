# Semgrep

Kódvizsgáló. Az ingyenes változat (Community Edition, CE) egy fájlon belül, függvényenként követi az adatot, a fizetős motor (Semgrep Code) fájlok között is. Tíz közreműködőig a fizetős motor is ingyenes.

**Átvehető belőle:** a motor nyílt (LGPL-2.1). **A szabályai nem:** a Semgrep Rules License csak saját belső használatra engedi őket, terjeszteni tilos. A MANTIS-ba egy sem másolható, átfogalmazva sem.

## Amit tud, és a MANTIS még nem

| Ő tudja | A MANTIS ma | Feladat |
|---|---|---|
| 35+ nyelv; fájlok közti követés C#, Go, Java, JS, TS, Kotlin, Python és C/C++ nyelven | 7 nyelv; fájlok között csak JS, TS és Python | E5, E6 |
| Sok szabály nyelvenként: Python 710+, JS 250+, TS 230+, Java 190+, C# 170+, Go 80+, PHP 50+ (Pro) | 62 adatfolyam-szabály és kb. 30 minta, összesen | E1, E3, E4 |
| Keretrendszerenként ismeri a vezérlés menetét (JS, TS, Python, Java) | A gyakori keretrendszerek alapjai (Express, Next.js, Flask, FastAPI, Django) | E3 |
| Saját szabály kódmintával írható, nem szövegkereséssel | Saját szabály csak reguláris kifejezéssel | E7 |
| Csak a változást vizsgálja CI-ben, PR-ben és pre-commitban | Mindig a teljes projektet | T4, T5 |
| Megnézi, hogy a sebezhető csomag hibás részét eléri-e a kód | Csak azt, hogy a csomag érintett-e | C5 |
| Élő próbával ellenőrzi a kiszivárgott kulcsot | Csak felismeri | C9 |
| Szerkesztőbővítmény (VS Code, IntelliJ) | Nincs; a SARIF-ot a szerkesztők megnyitják | T3 |

## Akkor értük utol

A közös mérőkészleten a MANTIS pontszáma JS/TS-ben és Pythonban legalább akkora, mint a Semgrep CE-é, és nincs több téves riasztása.

Forrás (2026-12-23): [nyelvek és szabályszámok](https://docs.semgrep.dev/supported-languages) · [CE és fizetős](https://docs.semgrep.dev/semgrep-pro-vs-oss) · [szabályok licence](https://semgrep.dev/legal/rules-license)
