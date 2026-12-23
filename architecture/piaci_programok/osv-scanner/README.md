# OSV-Scanner (Google)

Ingyenes csomagvizsgáló ugyanarra az OSV.dev adatra, amelyet a MANTIS is használ. Ezért itt közvetlenül összevethető, ki talál többet.

**Átvehető belőle:** a kód (Apache-2.0), forrásmegjelöléssel.

## Amit tud, és a MANTIS még nem

| Ő tudja | A MANTIS ma | Feladat |
|---|---|---|
| 11+ csomagvilág, 19+ zárolófájl-fajta | npm (öt zárolófájl-fajta), PyPI, NuGet, crates.io, Go | C3 |
| Irányított javítás: megkeresi a legkisebb kockázatú frissítési tervet (npm, Maven) | Egyenként ajánl, a szülőcsomagot már nézi, tervet nem készít | C8 |
| Hívásvizsgálat: használja-e a kód a hibás függvényt | Nincs | C5 |
| Letöltött adatbázissal hálózat nélkül is működik | `--offline` módban nincs sebezhetőség-keresés | C8 |
| Licencek engedélylistával | Nincs | C4 |
| Bemásolt C/C++ könyvtárak felismerése | Nincs | nem cél |

## Akkor értük utol

Ugyanazokon a zárolófájlokon a két lista azonos, minden eltérésnek leírt oka van.

Forrás (2026-12-23): [README](https://github.com/google/osv-scanner) · [irányított javítás](https://google.github.io/osv-scanner/experimental/guided-remediation/)
