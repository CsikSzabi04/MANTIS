# Trivy

Ingyenes, nyílt vizsgáló: konténerkép, fájlrendszer, Kubernetes, infrastruktúra, csomagok, titkok, licencek.

**Átvehető belőle:** a beállítás-ellenőrzések (`trivy-checks`, MIT) és a program (Apache-2.0). Az ellenőrzések Rego nyelvűek, ezért átírni kell őket, nem bemásolni.

## Amit tud, és a MANTIS még nem

| Ő tudja | A MANTIS ma | Feladat |
|---|---|---|
| Kubernetes, Helm, CloudFormation és Azure ARM beállításai | Nincs | C7 |
| Terraform teljes körűen | Egyetlen szabály: a világnak nyitott port | C7 |
| Konténerkép és virtuális gép tartalma | Csak a Dockerfile szövege | T7 |
| SBOM készítése (mi van a programban) | Nincs | C4 |
| Licencek | Nincs | C4 |
| composer.lock, Gemfile.lock, Java-csomagok | Nincs | C3 |
| VEX: leírható, hogy egy hiba miért nem érint | Nincs | T2 |

## Akkor értük utol

Egy Kubernetes- és Terraform-mintán a magas és kritikus Trivy-jelzések legalább 90%-a a MANTIS-ban is megvan.

Forrás (2026-12-23): [README](https://github.com/aquasecurity/trivy) · [infrastruktúra](https://trivy.dev/docs/latest/coverage/iac/) · [nyelvek](https://trivy.dev/docs/latest/coverage/language/)
