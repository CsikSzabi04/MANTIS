# Snyk

Fizetős felhőszolgáltatás: csomagok, kód, konténer, infrastruktúra. Az ingyenes csomag havi keretes (kód: 100 vizsgálat). Legerősebb a sebezhető csomagoknál.

**Átvehető belőle:** zárt termék, semmi. A sebezhetőségi adatot a MANTIS a nyílt OSV.dev-ből veszi.

## Amit tud, és a MANTIS még nem

| Ő tudja | A MANTIS ma | Feladat |
|---|---|---|
| Elérhetőség: meghívja-e a kód a hibás függvényt (Java, JS/TS, Python; C# korai változatban) | Csak annyit néz, használja-e szerveroldali kód a csomagot | C5, E8 |
| Kockázati pont találatonként, az elérhetőség is beleszámít | Súlyosság és bizonyosság, elérhetőség nélkül | C5 |
| Java, PHP és Ruby csomagjai is | npm, PyPI, NuGet, crates.io, Go | C3 |
| Licencek ellenőrzése | Nincs | C4 |
| Kész javító PR | Parancslista | C8, T8 |
| Konténerkép és infrastruktúra-leírók | Dockerfile, compose és egyetlen Terraform-szabály | C7, T7 |

## Akkor értük utol

Ugyanazon a projekten a MANTIS külön mutatja az elért és a nem elért sebezhető csomagokat, és a mintán kézzel ellenőrzött jelölések legalább 90%-a helyes.

Forrás (2026-12-23): [elérhetőség](https://docs.snyk.io/manage-risk/prioritize-issues-for-fixing/reachability-analysis) · [árak és keretek](https://snyk.io/plans/)
