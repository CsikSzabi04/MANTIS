# Gitleaks

Ingyenes titokkereső kódhoz és git-előzményekhez. **Itt a legnagyobb a lemaradás, és itt a legolcsóbb behozni.**

**Átvehető belőle:** a teljes szabálykészlet (MIT), a licenc szövegével együtt.

## Amit tud, és a MANTIS még nem

| Ő tudja | A MANTIS ma | Feladat |
|---|---|---|
| 222 titokforma | 12 ismert forma, JWT és egy általános minta | C1 |
| Kódolt (például base64) szövegben is keres | Nincs | C2 |
| Tömörített fájlokban is keres | Nincs | C2 |
| Összetett szabály: csak akkor jelez, ha a kulcs párja is ott van | Nincs | C1 |
| Alapvonal: a régi találatok nem zavarnak | Nincs | T1 |
| pre-commit: a titok be sem kerül a gitbe | Nincs | T5 |
| SARIF, JUnit, CSV kimenet | HTML, MD, JSON | T3 |

## Akkor értük utol

A Gitleaks saját mintáiból a MANTIS legalább annyit megtalál, mint ő, és a `teves` mintaprojekten egyet sem jelez tévesen.

Forrás (2026-12-23): [README](https://github.com/gitleaks/gitleaks) · [szabályok](https://github.com/gitleaks/gitleaks/blob/master/config/gitleaks.toml)
