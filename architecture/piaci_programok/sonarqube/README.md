# SonarQube

Kódminőség és biztonság egyben, csapatoknak. Az ingyenes Community Build nem követ adatot, ebben a MANTIS már ma többet tud.

**Átvehető belőle:** a gondolat (minőségi kapu, „csak az új kód számít”). A kód LGPL-3.0; ne másolj belőle.

## Amit tud, és a MANTIS még nem

| Ő tudja | A MANTIS ma | Feladat |
|---|---|---|
| Minőségi kapu: megadott feltételeknél megbuktatja a buildet | Csak `--fail-on <súlyosság>` | T6 |
| Az új kódot külön méri, a régi adósság nem zavar | Minden vizsgálat nulláról indul | T1 |
| Ismétlődő kódrészletek (alapkapu: új kódban legfeljebb 3%) | Csak teljesen azonos fájlok | T6 |
| Tesztlefedettség (alapkapu: új kódban legalább 80%) | Nincs | T6 |
| Bonyolultság függvényenként | Nincs | T6 |
| Átnézendő helyek állapota: átnézve, elfogadva, javítva | Lista van, állapot nincs | T2 |
| MCP-kiszolgáló és bővítmény az AI-eszközökhöz | Nincs | T9 |

## Akkor értük utol

Egy régi projekten a második vizsgálat csak az új és a megoldott találatokat emeli ki, és a kapu megmondja, átment-e.

Forrás (2026-12-23): [Community Build](https://www.sonarsource.com/products/sonarqube/why-upgrade/community-build/) · [minőségi kapu](https://docs.sonarsource.com/sonarqube-server/quality-standards-administration/managing-quality-gates/introduction-to-quality-gates) · [termékek](https://rules.sonarsource.com/)
